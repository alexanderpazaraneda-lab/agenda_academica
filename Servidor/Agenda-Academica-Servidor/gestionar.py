import argparse, getpass, os, secrets, sqlite3, csv
from contextlib import closing
from datetime import datetime,timedelta
from pathlib import Path
from zoneinfo import ZoneInfo
import domain as d
from storage import db, DB, SCHEMA_VERSION, migrate,load_catalog,canonical

def create(c,uid,rut,name,role,plan,secret):
    c.execute('insert into users values(?,?,?,?,?)',(uid,name,uid+'@example.invalid',d.password_hash(secret),int(role!='estudiante')))
    c.execute('insert into profiles(user,rut,role,plan,verification) values(?,?,?,?,?)',(uid,canonical(rut),role,plan,'Simulada' if uid.startswith('demo-') else 'Revisión local'))

def demo():
    from renovar_demo import sample_rut
    if os.getenv('AGENDA_ENV','development') not in ('development','test','demo'):raise SystemExit('Demo permitida solo en desarrollo o pruebas.')
    dest=DB.parent/'USUARIOS_DEMO.txt'
    plans=['ip-fb5-2027','ip-fb5-2027','ip-iei-2027','cft-b5-2023',None,None,None,'ip-fb5-2027']
    names=['Antonia Mella','Bruno Rojas','Carla Reyes','Diego Salas','Gabriel Contreras','Daniel Herrera','Paula Riquelme','Andrés Muñoz']
    credentials=[]
    with closing(db()) as c,c:
        c.execute('begin immediate')
        if c.execute("select 1 from users where id like 'demo-%'").fetchone():
            if not dest.exists():raise SystemExit('Restaura el TXT privado correspondiente o genera una nueva base demo.')
            print('Demo existente conservada.');return
        if dest.exists():raise SystemExit('Ya existe un TXT privado. Usa otro directorio.')
        for i,name in enumerate(names):
            uid=f'demo-{i+1}';rut=sample_rut(uid);pw=secrets.token_urlsafe(16)
            role='estudiante' if i<4 or i==7 else ('consulta' if i==4 else 'catalogo');plan=plans[i]
            create(c,uid,rut,name,role,plan,pw)
            if plan:
                row=c.execute('select * from courses where plan=? order by term,name limit 1',(plan,)).fetchone()
                if not row:raise ValueError('Carga el catálogo antes de la demo.')
                sid=uid+'-ramo'
                c.execute('insert into subjects values(?,?,?,?,?)',(sid,uid,row['name'],row['id'],''))
                c.execute('insert into enrollment values(?,?)',(sid,row['id']))
                today=datetime.now(ZoneInfo('America/Santiago'))
                c.execute('insert into slots(owner,subject,day,start,finish) values(?,?,?,?,?)',(uid,sid,today.isoweekday(),'09:00','10:30'))
                if i<3:
                    user=c.execute('select * from users where id=?',(uid,)).fetchone()
                    for offset,title in [(2,'Entrega de '+name.split()[0]),(-1,'Control pendiente'),(5,'Informe de laboratorio'),(6,'Taller de práctica'),(7,'Material archivado')]:
                        rid=d.change(c,user,uid,'new-activity',dict(subject=sid,title=title,type='Trabajo',priority='Alta',due=(today+timedelta(days=offset)).strftime('%Y-%m-%dT18:00')))
                        if offset in (5,6):d.change(c,user,uid,'complete',{'id':rid,'reason':'Entrega de ensayo'})
                        if offset==6:d.change(c,user,uid,'reopen',{'id':rid,'reason':'Corrección solicitada'})
                        if offset==7:
                            c.execute('insert into trash values(?)',(rid,))
                            c.execute("insert into events(activity,actor,action,reason) values(?,?,'trash','Archivo de ensayo')",(rid,uid))
            label=c.execute('select institution,name,version from plans where id=?',(plan,)).fetchone() if plan else None
            display_role={4:'Tutor académico',5:'Administrador',6:'Coordinación académica',7:'Docente'}.get(i,role.capitalize())
            credentials.append((rut,pw,name,display_role,' · '.join(label) if label else 'Sin plan',['Ver su propia entrega','Ver una entrega distinta a Antonia','Consultar su próxima entrega','Ver agenda sin actividades','Leer agenda de Antonia','Administrar seguridad y accesos','Revisar solicitudes de malla','Gestionar actividades de su agenda'][i]))
        c.execute("update profiles set jefe=1 where user='demo-8'")
        c.execute("update profiles set system_admin=1 where user='demo-6'")
        c.execute("insert into grants values('demo-1','demo-5')")
        with dest.open('x',encoding='utf8') as f:
            f.write('DEMO PRIVADA · http://127.0.0.1:8765 · python gestionar.py demo · desarrollo\n')
            writer=csv.writer(f,delimiter='\t');writer.writerow(['Acceso','Contraseña','Nombre','Rol','Plan','Comprobación']);writer.writerows(credentials)

def main():
    parser=argparse.ArgumentParser()
    parser.add_argument('accion',choices=['migrar','catalogo','demo','servir','respaldo','restaurar','auditar','administrador','matricular','renovar-demo','horarios-demo'])
    parser.add_argument('archivo',nargs='?')
    parser.add_argument('--aplicar',action='store_true')
    parser.add_argument('--respaldo')
    parser.add_argument('--credenciales')
    a=parser.parse_args()
    if a.accion=='renovar-demo':
        from renovar_demo import renew
        renew(DB,apply=a.aplicar,backup=a.respaldo,credentials=a.credenciales,create=create)
        return
    if a.accion=='horarios-demo':
        from renovar_demo import fill_existing_schedules
        print('Clases agregadas:',fill_existing_schedules(DB))
        return
    if a.accion=='restaurar':
        if DB.exists():raise SystemExit('Se requiere un destino nuevo.')
        src=Path(a.archivo).resolve(strict=True)
        if os.getenv('AGENDA_ENV')=='production':
            with sqlite3.connect(src.as_uri()+'?mode=ro',uri=True) as c:
                if c.execute("select 1 from users where id like 'demo-%'").fetchone():raise SystemExit('Respaldo demo no permitido en producción.')
        DB.parent.mkdir(parents=True,exist_ok=True)
        with closing(sqlite3.connect(src.as_uri()+'?mode=ro',uri=True)) as c:
            if c.execute('pragma integrity_check').fetchone()[0]!='ok' or c.execute('pragma foreign_key_check').fetchone() or c.execute('pragma user_version').fetchone()[0] not in range(1,SCHEMA_VERSION+1):raise SystemExit('Respaldo incompatible.')
            if not {'users','subjects','activities','sessions','history','grants'} <= {r[0] for r in c.execute("select name from sqlite_master where type='table'")}: raise SystemExit('Faltan tablas.')
            temp=DB.with_suffix('.restaurando')
            if temp.exists():raise SystemExit('Existe una restauración pendiente.')
            with closing(sqlite3.connect(temp)) as target:c.backup(target)
            temp.rename(DB)
        migrate();return
    if a.accion=='migrar':migrate();return
    if a.accion=='catalogo':load_catalog();return
    if a.accion=='demo':demo();return
    if a.accion=='servir':
        from waitress import serve
        from app import app
        serve(app,host=os.getenv('BIND','127.0.0.1'),port=int(os.getenv('PORT','8765')));return
    with closing(db()) as c,c:
        if a.accion in ('administrador','matricular'):
            rut=canonical(input('RUT: '));name=input('Nombre: ').strip();pw=getpass.getpass('Contraseña (mínimo 12 caracteres): ')
            if len(pw)<12 or not name:raise SystemExit('Revisa nombre y contraseña.')
            if a.accion=='administrador':
                uid=secrets.token_hex(12)
                create(c,uid,rut,name,'catalogo',None,pw)
                c.execute('update profiles set system_admin=1 where user=?',(uid,))
            else:
                for p in c.execute('select id,institution,name from plans'):print(*tuple(p))
                plan=input('ID de plan autorizado: ').strip()
                if not c.execute('select 1 from plans where id=?',(plan,)).fetchone():raise SystemExit('Plan inválido.')
                reason=input('Referencia de autorización institucional: ').strip()
                if not reason:raise SystemExit('Se requiere referencia de matrícula.')
                uid=secrets.token_hex(12)
                create(c,uid,rut,name,'estudiante',plan,pw)
                c.execute('update profiles set verification=? where user=?',('Revisión institucional: '+reason,uid))
        elif a.accion=='respaldo':
            dest=Path(a.archivo)
            if dest.exists():raise SystemExit('Elige un destino nuevo.')
            with closing(sqlite3.connect(dest)) as target:c.backup(target)
        else:print('Integridad:',c.execute('pragma integrity_check').fetchone()[0], 'Errores de relación:',len(list(c.execute('pragma foreign_key_check'))))
if __name__=='__main__':main()
