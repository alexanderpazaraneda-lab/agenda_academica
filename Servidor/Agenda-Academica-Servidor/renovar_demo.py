"""Renew only the known synthetic student accounts in an explicit demo database."""
import csv
import os
import secrets
import sqlite3
from contextlib import closing
from datetime import datetime, timedelta
from pathlib import Path
from zoneinfo import ZoneInfo

import avisos
import domain as d
from storage import SCHEMA_VERSION, dv

OLD=('demo-1','demo-2','demo-3','demo-4')
PERSONAS=(
    ('Camila Soto','uchile-derecho',1),
    ('Camila Soto','uchile-psicologia',2),
    ('Matías Rojas','uchile-enfermeria',3),
    ('Valentina Díaz','uchile-derecho',5),
    ('Isidora Fuentes','uchile-psicologia',4),
    ('Nicolás Vega','uchile-enfermeria',6),
)
TARGETS=OLD+tuple('demo-alumno-'+str(i) for i in range(1,7))
PARAMS=','.join('?' for _ in TARGETS)
CLASS_PERIODS=(('09:00','10:30'),('10:45','12:15'),('14:00','15:30'),('15:45','17:15'))
RUT_BODIES={
    'demo-1':'19538162','demo-2':'20846173','demo-3':'19965418','demo-4':'21472136',
    'demo-5':'16528473','demo-6':'14632587','demo-7':'16295834','demo-8':'17846215',
    'demo-alumno-1':'21458362','demo-alumno-2':'20743618','demo-alumno-3':'21854276',
    'demo-alumno-4':'20571483','demo-alumno-5':'21263845','demo-alumno-6':'21084367',
}


def sample_rut(user_id):
    body=RUT_BODIES[user_id]
    return body+'-'+dv(body)


def recognized(c):
    matches=c.execute(f"""select u.id,u.email,p.rut,p.role,p.jefe,p.system_admin from users u
        left join profiles p on p.user=u.id where u.id in ({PARAMS}) order by u.id""",TARGETS).fetchall()
    for row in matches:
        i=int(row['id'].rsplit('-',1)[1])
        body=str((99000000 if row['id'] in OLD else 99001100)+i)
        if row['rut'] not in (body+'-'+dv(body),sample_rut(row['id'])) or (
            row['email'],row['role'],row['jefe'],row['system_admin']) != (
            row['id']+'@example.invalid','estudiante',0,0):
            raise ValueError('La lista de alumnos sintéticos no coincide. Revisa una copia aislada.')
    return [row['id'] for row in matches]


def dependent_counts(c, targets):
    if not targets:return {}
    marks=','.join('?' for _ in targets)
    summary={}
    for table,key in (('profiles','user'),('subjects','owner'),('activities','owner'),('slots','owner'),
                      ('history','owner'),('alarms','recipient'),('sessions','user_id'),('writes','owner'),
                      ('student_access_events','student'),('reviews','actor')):
        summary[table]=c.execute(f'select count(*) from {table} where {key} in ({marks})',targets).fetchone()[0]
    for table,query in (
        ('enrollment',f'subject in (select id from subjects where owner in ({marks}))'),
        ('events',f'activity in (select id from activities where owner in ({marks}))'),
        ('trash',f'id in (select id from activities where owner in ({marks}))'),
        ('grants',f'owner in ({marks}) or viewer in ({marks})')):
        summary[table]=c.execute(f'select count(*) from {table} where {query}',targets*(2 if table=='grants' else 1)).fetchone()[0]
    return summary


def fill_schedules(c, owners):
    added=0
    for owner in owners:
        subjects=c.execute('''select s.id from profiles p
            join subjects s on s.owner=p.user join enrollment e on e.subject=s.id
            join courses k on k.id=e.course and k.plan=p.plan and k.term=p.semester
            where p.user=? order by k.rowid,s.id''',(owner,)).fetchall()
        slots=[tuple(row) for row in c.execute(
            'select subject,day,start,finish from slots where owner=?',(owner,))]
        scheduled={subject for subject,_,_,_ in slots}
        for (subject,) in subjects:
            if subject in scheduled:
                continue
            free=next(((day,start,finish) for start,finish in CLASS_PERIODS for day in range(1,6)
                       if not any(day==used_day and start<used_finish and used_start<finish
                                  for _,used_day,used_start,used_finish in slots)),None)
            if free is None:
                raise ValueError(f'No quedan bloques de ejemplo disponibles para {owner}.')
            c.execute('insert into slots(owner,subject,day,start,finish) values(?,?,?,?,?)',(owner,subject,*free))
            slots.append((subject,*free))
            scheduled.add(subject)
            added+=1
    return added


def fill_existing_schedules(database):
    if os.getenv('AGENDA_ENV') not in ('demo','development','test') or not os.getenv('AGENDA_DB'):
        raise SystemExit('Indica AGENDA_ENV de demo/desarrollo y una ruta AGENDA_DB explícita.')
    if not Path(database).is_file():
        raise SystemExit('La base demo debe existir antes de cargar horarios.')
    with closing(d.connect(database)) as c,c:
        c.execute('begin immediate')
        added=fill_schedules(c,recognized(c))
    return added


def replace_students(c,targets,create):
    if targets:
        marks=','.join('?' for _ in targets)
        for table,actor,owner in (('history','actor','owner'),('reviews','reviewer','actor'),
                                  ('student_access_events','actor','student')):
            if c.execute(f'select 1 from {table} where {actor} in ({marks}) and {owner} not in ({marks})',
                         targets*2).fetchone():raise ValueError('Hay historial ajeno vinculado a un alumno sintético.')
        if c.execute(f"""select 1 from events e join activities a on a.id=e.activity
                where e.actor in ({marks}) and a.owner not in ({marks})""",targets*2).fetchone():
            raise ValueError('Hay actividades ajenas vinculadas a un alumno sintético.')
        for table,clause in (
            ('alarms',f'recipient in ({marks})'),('student_access_events',f'student in ({marks})'),
            ('history',f'owner in ({marks})'),('events',f'activity in (select id from activities where owner in ({marks}))'),
            ('trash',f'id in (select id from activities where owner in ({marks}))'),('writes',f'owner in ({marks})'),
            ('slots',f'owner in ({marks})'),('activities',f'owner in ({marks})'),
            ('enrollment',f'subject in (select id from subjects where owner in ({marks}))'),
            ('subjects',f'owner in ({marks})'),('reviews',f'actor in ({marks})'),('profiles',f'user in ({marks})'),
            ('users',f'id in ({marks})')):
            c.execute(f'delete from {table} where {clause}',targets)
    credentials=[]
    local=datetime.now(ZoneInfo('America/Santiago')).replace(second=0,microsecond=0)+timedelta(minutes=2)
    for i,(name,plan,semester) in enumerate(PERSONAS,1):
        uid=f'demo-alumno-{i}'
        rut=sample_rut(uid)
        password=secrets.token_urlsafe(18)
        courses=c.execute('select * from courses where plan=? and term=? order by rowid',(plan,semester)).fetchall()
        if not courses:raise ValueError('Faltan ramos de una malla demo requerida.')
        create(c,uid,rut,name,'estudiante',plan,password)
        c.execute('update profiles set semester=? where user=?',(semester,uid))
        for n,course in enumerate(courses):
            sid=f'{uid}-ramo-{n}'
            c.execute('insert into subjects values(?,?,?,?,?)',(sid,uid,course['name'],course['id'],''))
            c.execute('insert into enrollment values(?,?)',(sid,course['id']))
        if i!=4:
            user=c.execute('select * from users where id=?',(uid,)).fetchone()
            due=local if i==1 else local+timedelta(days=i)
            kind='Prueba' if i==1 else 'Trabajo'
            title=('Evaluación de '+courses[0]['name'])[:120]
            rid=d.change(c,user,uid,'new-activity',dict(subject=uid+'-ramo-0',title=title,
                type=kind,priority='Media',due=due.strftime('%Y-%m-%dT%H:%M')))
            avisos.sync(c,rid,uid,True)
        curriculum=c.execute('select name,version,institution from plans where id=?',(plan,)).fetchone()
        credentials.append((rut,password,name,'Estudiante',f'{curriculum[2]} · {curriculum[0]} · {curriculum[1]} · semestre {semester}',
                            {1:'Aviso próximo',4:'Sin actividades'}.get(i,'Activo')))
    if c.execute("select 1 from profiles where user='demo-5' and role='consulta'").fetchone():
        c.execute("insert or ignore into grants values('demo-alumno-1','demo-5')")
    fill_schedules(c,recognized(c))
    return credentials


def renew(database, *, apply, backup, credentials, create):
    env=os.environ.get('AGENDA_ENV')
    path=Path(database)
    if env not in ('demo','development','test') or not os.getenv('AGENDA_DB'):
        raise SystemExit('Indica AGENDA_ENV de demo/desarrollo y una ruta AGENDA_DB explícita.')
    if not path.is_file():raise SystemExit('La base debe existir antes de renovar.')
    with closing(d.connect(path)) as c:
        if c.execute('pragma user_version').fetchone()[0]!=SCHEMA_VERSION:raise SystemExit('Aplica primero las migraciones.')
        targets=recognized(c)
        print('Entorno:',env,'Base:',path,'Alumnos afectados:',targets,'Dependencias:',dependent_counts(c,targets))
        if not apply:return
        if not backup or not credentials:raise SystemExit('Indica --respaldo y --credenciales.')
        backup,credentials=Path(backup).resolve(),Path(credentials).resolve()
        part=credentials.with_suffix(credentials.suffix+'.pendiente')
        if len({path.resolve(),backup,credentials})!=3 or backup.exists() or credentials.exists() or part.exists():
            raise SystemExit('El respaldo y el TXT deben ser archivos nuevos y distintos.')
        with closing(sqlite3.connect(backup)) as target:
            c.backup(target)
            if target.execute('pragma integrity_check').fetchone()[0]!='ok' or target.execute('pragma foreign_key_check').fetchone():
                raise RuntimeError('El respaldo no pasó la comprobación.')
        try:
            with c:
                c.execute('begin immediate')
                if recognized(c)!=targets:raise RuntimeError('La lista cambió después de la vista previa.')
                values=replace_students(c,targets,create)
                if c.execute('pragma foreign_key_check').fetchone():raise RuntimeError('Hay relaciones inválidas.')
                with part.open('x',encoding='utf8',newline='') as file:
                    file.write('ACADEMIA · ALUMNOS DEMO · uso privado\n')
                    writer=csv.writer(file,delimiter='\t')
                    writer.writerow(['Acceso','Contraseña','Nombre','Rol','Plan','Comprobación'])
                    writer.writerows(values)
        except BaseException:
            part.unlink(missing_ok=True)
            raise
        part.rename(credentials)
        print('Totales por carrera:',[(r[0],r[1]) for r in c.execute("""select m.name,count(*) from profiles p
            join plans m on m.id=p.plan where p.user like 'demo-alumno-%' group by m.name order by m.name""")])
        print('Dependencias resultantes:',dependent_counts(c,recognized(c)))
