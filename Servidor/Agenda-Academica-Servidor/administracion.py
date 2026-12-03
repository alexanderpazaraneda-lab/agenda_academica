"""Administración local de cuentas, invitaciones y auditoría."""
import hashlib
import hmac
import re
import secrets
import time
from domain import DomainError, password_hash
from storage import canonical

def digest(value):
    return hashlib.sha256(value.encode()).hexdigest()

def access_status(account,now):
    until=account['locked_until'] if not account['system_admin'] and account['locked_until']>now else 0
    status='Pendiente' if account['pending'] else 'Bloqueado' if account['blocked'] else 'Bloqueo temporal' if until else 'Activo'
    return dict(locked_until=until,status=status)

def register(c, b, *, production=False):
    rut=canonical(b.get('rut'))
    code=b.get('invite','')
    if not isinstance(code,str):
        raise DomainError('Ingresa un código de invitación válido.')
    code=code.strip()
    invite=c.execute('select * from invitations where rut=? and until>?',(rut,int(time.time()))).fetchone()
    if (code or production) and (not code or not invite or not hmac.compare_digest(invite['digest'],digest(code))):
        raise DomainError('La invitación es inválida o ha vencido.',403)
    # Conserva la revisión de Administración para RUT con invitación vigente.
    pending=invite is not None
    first,last,email,password=(b.get(k,'') for k in ('first','last','email','password'))
    if not all(isinstance(x,str) for x in (first,last,email,password)) or not all(1<=len(x.strip())<=80 for x in (first,last)) or not re.fullmatch(r'[^@\s]+@[^@\s]+\.[^@\s]+',email) or len(email)>254:
        raise DomainError('Revisa el nombre, los apellidos y el correo.')
    if not 12<=len(password)<=128 or password!=b.get('confirm'):
        raise DomainError('Las contraseñas deben coincidir y tener entre 12 y 128 caracteres.')
    uid=secrets.token_hex(12)
    c.execute('insert into users values(?,?,?,?,0)',(uid,first.strip()+' '+last.strip(),email.strip().lower(),password_hash(password)))
    c.execute("insert into profiles(user,rut,role,blocked,pending) values(?,?,'estudiante',?,?)",(uid,rut,int(pending),int(pending)))
    c.execute('delete from invitations where rut=?',(rut,))
    return {'ok':True,'pending':pending}

def admin(c, actor, method, b):
    now=int(time.time())
    if method=='GET':
        accounts=c.execute("""select u.id,u.name,
            case when p.role='estudiante' and p.jefe=0 and p.rut is not null then '•••'||substr(p.rut,-5) else p.rut end as rut,
            p.role,p.blocked,p.pending,p.system_admin,p.jefe,p.locked_until
            from users u join profiles p on p.user=u.id order by p.pending desc,u.name""")
        return dict(accounts=[dict(row,**access_status(row,now)) for row in accounts])

    action=b.get('action')
    if action=='invite':
        rut=canonical(b.get('rut'))
        if c.execute('select 1 from profiles where rut=?',(rut,)).fetchone():raise DomainError('Este RUT ya tiene una cuenta.',409)
        code=secrets.token_urlsafe(24)
        c.execute('insert or replace into invitations values(?,?,?)',(rut,digest(code),now+86400))
        return {'code':code}
    target=b.get('target')
    user=c.execute('select * from profiles where user=?',(target,)).fetchone()
    if not user or user['system_admin']:raise DomainError('Selecciona una cuenta administrable.',403)
    if action=='role' and b.get('role') in ('estudiante','consulta','catalogo','jefe'):
        jefe=b['role']=='jefe'
        role='estudiante' if jefe else b['role']
        c.execute('update profiles set role=?,jefe=? where user=?',(role,int(jefe),target))
        c.execute('update users set read_only=? where id=?',(int(role!='estudiante'),target))
    elif action in ('activate','block'):
        if user['role']=='estudiante' and not user['jefe']:
            return change_student_access(c,actor,b)
        c.execute('update profiles set blocked=?,pending=0,failed=0,locked_until=0 where user=?',(int(action=='block'),target))
    elif action!='revoke':raise DomainError('Acción no válida.')
    c.execute('delete from sessions where user_id=?',(target,))
    return {'ok':True}

def student_where():
    return "p.role='estudiante' and p.jefe=0 and p.system_admin=0"


def student_summary(c, target):
    row=c.execute("""select u.id,u.name,p.rut,p.pending,p.blocked,p.semester,p.verification,p.locked_until,p.system_admin,
            m.id plan_id,m.institution,m.name career,m.version,m.source
        from users u join profiles p on p.user=u.id left join plans m on m.id=p.plan
        where u.id=? and """+student_where(),(target,)).fetchone()
    if not row:
        raise DomainError('Alumno no disponible.',404)
    summary=dict(row)
    rut=summary.pop('rut')
    summary['identifier']='•••'+rut[-5:] if rut else 'Ref. '+target[-5:]
    summary.update(access_status(row,int(time.time())))
    return summary


def students(c, params):
    from storage import fold
    query=fold(params.get('q',''))[:100]
    career=params.get('career','')[:160]
    state=params.get('status','')
    page=max(1,min(params.get('page',1,type=int),10000))
    conditions=[student_where()]
    args=[]
    if query:
        conditions.append("instr(fold(u.name||' '||coalesce(p.rut,'')||' '||u.id),?)>0")
        args.append(query)
    if career:
        conditions.append('m.name=?')
        args.append(career)
    states={'active':'p.blocked=0 and p.locked_until<=?',
            'blocked':'(p.blocked=1 or p.locked_until>?) and p.pending=0','pending':'p.pending=1'}
    if state in states:
        conditions.append(states[state])
        if state!='pending':args.append(int(time.time()))
    base=' from users u join profiles p on p.user=u.id left join plans m on m.id=p.plan where '
    where=' and '.join(conditions)
    count=c.execute('select count(*)'+base+where,args).fetchone()[0]
    size=20
    page=min(page,max(1,(count+size-1)//size))
    ids=c.execute('select u.id'+base+where+' order by fold(u.name),u.id limit ? offset ?',(*args,size,(page-1)*size))
    careers=c.execute('select distinct m.name'+base+student_where()+' and m.name is not null order by m.name')
    return dict(items=[student_summary(c,row[0]) for row in ids], careers=[r[0] for r in careers],
                count=count, page=page, pages=max(1,(count+size-1)//size))


def student_detail(c, target):
    student=student_summary(c,target)
    courses=[dict(r) for r in c.execute("""select k.term,k.name,k.code, exists(
            select 1 from enrollment e join subjects s on s.id=e.subject where e.course=k.id and s.owner=?
        ) enrolled from courses k where k.plan=? order by k.term,k.rowid""",(target,student['plan_id']))]
    events=[dict(r) for r in c.execute("""select e.action,e.at,e.reason,u.name actor
            from student_access_events e join users u on e.actor=u.id
            where e.student=? order by e.id desc limit 20""",(target,))]
    return dict(student=student,courses=courses,history=events,
                enrollment_count=sum(row['enrolled'] for row in courses))


def change_student_access(c, actor, b):
    from domain import required
    target=required(b,'target','el alumno',64)
    student=student_summary(c,target)
    action=b.get('action')
    if action not in ('activate','block'):
        raise DomainError('Elige una acción de acceso.')
    reason=required(b,'reason','el motivo',250)
    blocked=int(action=='block')
    if student['blocked']==blocked and not student['pending'] and not student['locked_until']:
        return {'changed':False}
    c.execute('update profiles set blocked=?,pending=0,failed=0,locked_until=0 where user=?',(blocked,target))
    c.execute('delete from sessions where user_id=?',(target,))
    c.execute('insert into student_access_events(student,actor,action,reason) values(?,?,?,?)',(target,actor,action,reason))
    return {'changed':True}
