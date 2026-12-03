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

def register(c, b):
    rut=canonical(b.get('rut'))
    code=b.get('invite','')
    invite=c.execute('select * from invitations where rut=? and until>?',(rut,int(time.time()))).fetchone()
    if (code or invite) and (not invite or not isinstance(code,str) or not hmac.compare_digest(invite['digest'],digest(code.strip()))):
        raise DomainError('La invitación es inválida o ha vencido.',403)
    first,last,email,password=(b.get(k,'') for k in ('first','last','email','password'))
    if not all(isinstance(x,str) for x in (first,last,email,password)) or not all(1<=len(x.strip())<=80 for x in (first,last)) or not re.fullmatch(r'[^@\s]+@[^@\s]+\.[^@\s]+',email) or len(email)>254:
        raise DomainError('Revisa el nombre, los apellidos y el correo.')
    if not 12<=len(password)<=128 or password!=b.get('confirm'):
        raise DomainError('Las contraseñas deben coincidir y tener entre 12 y 128 caracteres.')
    uid=secrets.token_hex(12)
    c.execute('insert into users values(?,?,?,?,0)',(uid,first.strip()+' '+last.strip(),email.strip().lower(),password_hash(password)))
    c.execute("insert into profiles(user,rut,role,blocked,pending) values(?,?,'estudiante',?,?)",(uid,rut,int(bool(invite)),int(bool(invite))))
    c.execute('delete from invitations where rut=?',(rut,))
    return {'ok':True,'pending':bool(invite)}

def admin(c, actor, method, b):
    now=int(time.time())
    if method=='GET':
        def rows(q,*args):return [dict(r) for r in c.execute(q,args)]
        return dict(accounts=rows('select u.id,u.name,p.rut,p.role,p.blocked,p.pending,p.system_admin,p.jefe from users u join profiles p on p.user=u.id order by p.pending desc,u.name'))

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
        c.execute('update profiles set blocked=?,pending=0,failed=0 where user=?',(int(action=='block'),target))
    elif action!='revoke':raise DomainError('Acción no válida.')
    c.execute('delete from sessions where user_id=?',(target,))
    return {'ok':True}

