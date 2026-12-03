import csv, json, os, re, unicodedata
from contextlib import closing
from pathlib import Path
import domain as d

BASE=Path(__file__).resolve().parent
DB=Path(os.environ.get('AGENDA_DB',str(BASE/'privado'/'agenda.sqlite3'))).resolve()
SCHEMA_VERSION=7
def db(): return d.connect(DB)
def migrate():
    DB.parent.mkdir(parents=True,exist_ok=True)
    with closing(db()) as con:
        version=con.execute('pragma user_version').fetchone()[0]
        if version>SCHEMA_VERSION: raise ValueError('Versión de esquema posterior')
        if version==0: con.executescript((BASE/'schema.sql').read_text(encoding='utf-8-sig'))
        if version<2:
            con.executescript('BEGIN IMMEDIATE;'+(BASE/'migracion2.sql').read_text(encoding='utf-8-sig')+
                "INSERT OR IGNORE INTO profiles(user,role) SELECT id, CASE WHEN read_only THEN 'consulta' ELSE 'estudiante' END FROM users;PRAGMA user_version=2;COMMIT;")

        if version<3:
            con.executescript('BEGIN IMMEDIATE;'+(BASE/'migracion3.sql').read_text(encoding='utf8')+'PRAGMA user_version=3;COMMIT;')

        if version<4:
            con.executescript('BEGIN IMMEDIATE;'+(BASE/'migracion4.sql').read_text(encoding='utf8')+'PRAGMA user_version=4;COMMIT;')

        if version<5:
            migration=(BASE/'migracion5.sql').read_text(encoding='utf8')
            con.executescript('BEGIN IMMEDIATE;'+migration+'PRAGMA user_version=5;COMMIT;')

        if version<6:
            from avisos import migrate_existing
            migration=(BASE/'migracion6.sql').read_text(encoding='utf8')
            con.executescript('BEGIN IMMEDIATE;'+migration)
            with con:
                migrate_existing(con)
                con.execute('PRAGMA user_version=6')
        if version<7:
            con.executescript('BEGIN IMMEDIATE;'+(BASE/'migracion7.sql').read_text(encoding='utf8')+'PRAGMA user_version=7;COMMIT;')

def load_catalog():
    with (BASE/'catalogo/oferta2026.csv').open(encoding='utf8') as f:
        rows=[tuple(row.values()) for row in csv.DictReader(f)]
    if len(rows)!=1164 or any(r[2]!='IP INACAP' or r[7]!='Vigente con estudiantes nuevos' for r in rows) or len({r[0] for r in rows})!=len(rows): raise ValueError('Copia de oferta incompleta')
    with closing(db()) as con, con:
        con.execute('begin immediate')
        con.executemany('INSERT INTO offers VALUES(?,?,?,?,?,?,?,?) ON CONFLICT(id) DO UPDATE SET career=excluded.career,campus=excluded.campus,validity=excluded.validity',rows)
        for p in json.loads((BASE/'catalogo/planes.json').read_text(encoding='utf8')):
            con.execute('INSERT OR IGNORE INTO plans VALUES(?,?,?,?,?)',(p['id'],p['name'],p['institution'],p['version'],p['source']))
            for i,(term,code,name) in enumerate(p['courses']):
                cid=f"{p['id']}/{term}/{code or name}/{name}"
                con.execute('INSERT OR IGNORE INTO courses VALUES(?,?,?,?,?)',(cid,p['id'],term,code,name))

        with (BASE/'catalogo/seleccion2026.csv').open(encoding='utf8') as file:
            selected=list(csv.DictReader(file))
        con.executemany('insert or ignore into offers values(?,?,?,?,?,?,?,?)',[tuple(row.values()) for row in selected])
        source='https://www.mifuturo.cl/wp-content/uploads/2026/06/Oferta_Academica_2026_SIES_05_06_2026_WEB_E.xlsx'
        for institution,career in sorted({(row['institucion'],row['carrera']) for row in selected}):
            key='sies2026/'+institution+'/'+career
            con.execute('insert or ignore into plans values(?,?,?,?,?)',(key,career,institution,'Oferta 2026 · SIES',source))

        directory=json.loads((BASE/'catalogo/carreras-inacap.json').read_text(encoding='utf8'))
        for item in directory:
            variant=item['url'].rstrip('/').split('/')[-1]
            con.execute('INSERT OR IGNORE INTO plans VALUES(?,?,?,?,?)',
                        ('ficha/'+variant,item['name'],'IP INACAP','Ficha de admisión · '+variant,item['url']))

def canonical(value):
    s=value.strip().upper() if isinstance(value,str) else ''
    if not re.fullmatch(r'(?:[1-9][0-9]{5,7}-?[0-9K]|[1-9][0-9]{0,2}(?:\.[0-9]{3}){2}-[0-9K])',s):
        raise d.DomainError('Revisa el formato de tu RUT.')
    clean=s.replace('.','').replace('-','')
    body=clean[:-1]
    if not 6<=len(body)<=8: raise d.DomainError('Revisa el largo de tu RUT.')
    if dv(body)!=clean[-1]: raise d.DomainError('Revisa el dígito verificador de tu RUT.')
    return body+'-'+clean[-1]
def dv(body):
    return '0123456789K0'[(11-sum(int(x)*(2+i%6) for i,x in enumerate(reversed(body)))%11)%11]
def fold(s): return ' '.join(''.join(c for c in unicodedata.normalize('NFD',str(s).casefold()) if not unicodedata.combining(c)).split())
