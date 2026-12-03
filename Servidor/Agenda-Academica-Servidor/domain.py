"""Reglas de la agenda, autenticación y persistencia SQLite."""
import csv
import hashlib
import hmac
import io
import json
import re
import secrets
import sqlite3
import time
from datetime import date, datetime, timedelta, timezone
from pathlib import Path
from uuid import uuid4

TYPES = ('Prueba', 'Control', 'Trabajo', 'Presentación', 'Proyecto', 'Otra')
PRIORITIES = ('Alta', 'Media', 'Baja')
PUBLIC_SUBJECT = ('id','owner','name','code')
PUBLIC_ACTIVITY = ('id','owner','subject','title','type','priority','due','description','completed','reminder')
ROUNDS = 200_000


class DomainError(ValueError):
    def __init__(self, message, status=400):
        super().__init__(message)
        self.status = status


def connect(path):
    db = sqlite3.connect(path, timeout=5)
    db.row_factory = sqlite3.Row
    db.execute('PRAGMA foreign_keys = ON')
    return db


from argon2 import PasswordHasher
from argon2.exceptions import VerificationError, InvalidHashError
_hasher = PasswordHasher()
password_hash = _hasher.hash

def check_password(password, stored):
    if stored.startswith('$argon2id$'):
        try:
            return _hasher.verify(stored,password)
        except (VerificationError, InvalidHashError):
            return False
    try:
        algorithm, iterations, salt, expected = stored.split('$')
        if algorithm != 'pbkdf2_sha256':
            return False
        digest = hashlib.pbkdf2_hmac('sha256', password.encode(), bytes.fromhex(salt), int(iterations))
        return hmac.compare_digest(expected, digest.hex())
    except (ValueError, AttributeError):
        return False


def required(payload, key, label, limit):
    value = payload.get(key)
    if not isinstance(value,str) or not value.strip() or len(value.strip())>limit:
        raise DomainError(f'Ingresa {label} con un máximo de {limit} caracteres.')
    return value.strip()


def optional(payload, key, limit):
    value = payload.get(key,'')
    if not isinstance(value,str) or len(value.strip())>limit:
        raise DomainError(f'El campo {key} admite hasta {limit} caracteres.')
    return value.strip()


def normalize_email(email):
    if not isinstance(email,str) or len(email.strip())>254 or not re.fullmatch(r'[^@\s]+@[^@\s]+\.[^@\s]+', email.strip()):
        raise DomainError('Ingresa un correo válido.')
    return email.strip().casefold()


def register(db, payload):
    name = required(payload,'name','tu nombre',80)
    email = normalize_email(payload.get('email'))
    password = payload.get('password')
    if not isinstance(password,str) or not 10 <= len(password) <= 128:
        raise DomainError('La contraseña debe tener entre 10 y 128 caracteres.')
    try:
        db.execute('INSERT INTO users VALUES (?,?,?,?,0)', (uuid4().hex,name,email,password_hash(password)))
    except sqlite3.IntegrityError as exc:
        raise DomainError('Ya existe una cuenta con ese correo.',409) from exc


def user_by_email(db,email):
    return db.execute('SELECT * FROM users WHERE email=?',(email,)).fetchone()


def public_user(row):
    return {k:row[k] for k in ('id','name','email','read_only')}


def session_token(db, user_id):
    token = secrets.token_urlsafe(32)
    db.execute('DELETE FROM sessions WHERE expires_at<=?', (int(time.time()),))
    db.execute('INSERT INTO sessions VALUES (?,?,?)',
               (hashlib.sha256(token.encode()).hexdigest(), user_id, int(time.time())+43_200))
    return token


def session_user(db, raw):
    if not raw:
        return None
    return db.execute(
        'SELECT users.* FROM sessions JOIN users ON users.id=sessions.user_id WHERE token_hash=? AND expires_at>?',
        (hashlib.sha256(raw.encode()).hexdigest(),int(time.time()))
    ).fetchone()


def revoke_session(db, token):
    if token:
        db.execute('DELETE FROM sessions WHERE token_hash=?',(hashlib.sha256(token.encode()).hexdigest(),))


def access_list(db, user):
    own = [] if user['read_only'] else [{'id':user['id'],'name':'Mi agenda','write':True}]
    grants = db.execute('SELECT u.id,u.name FROM grants g JOIN users u ON u.id=g.owner WHERE g.viewer=? ORDER BY u.name',
                        (user['id'],))
    return own+[{'id':r['id'],'name':r['name'],'write':False} for r in grants]


def check_access(db, user, owner, write=False):
    if not isinstance(owner,str) or len(owner)>64:
        raise DomainError('Selecciona una agenda válida.')
    if not user['read_only'] and owner == user['id']:
        return True
    if not write and db.execute('SELECT 1 FROM grants WHERE owner=? AND viewer=?',(owner,user['id'])).fetchone():
        return False
    raise DomainError('Este perfil no tiene permiso para esa agenda u operación.',403)


def grant_read(db, user, payload):
    check_access(db,user,user['id'],write=True)
    viewer = user_by_email(db,normalize_email(payload.get('email')))
    if not viewer:
        raise DomainError('No existe una cuenta local con ese correo.',404)
    if viewer['id']==user['id']:
        raise DomainError('Tu cuenta ya tiene acceso a su agenda.')
    db.execute('INSERT OR IGNORE INTO grants VALUES (?,?)',(user['id'],viewer['id']))


def remove_grant(db,user,viewer):
    if not isinstance(viewer,str) or len(viewer)>64:
        raise DomainError('Selecciona una cuenta válida.')
    check_access(db,user,user['id'],write=True)
    db.execute('DELETE FROM grants WHERE owner=? AND viewer=?',(user['id'],viewer))


def grant_list(db,user):
    check_access(db,user,user['id'],write=True)
    return [dict(r) for r in db.execute(
        'SELECT u.id,u.name,u.email FROM grants g JOIN users u ON u.id=g.viewer WHERE g.owner=? ORDER BY u.name',
        (user['id'],)
    )]


def fields(row,names):
    return {key:row[key] for key in names}


def snapshot(db,user,owner):
    can_write = check_access(db,user,owner)
    subjects = [fields(row,PUBLIC_SUBJECT) for row in db.execute('SELECT * FROM subjects WHERE owner=? ORDER BY name_key',(owner,))]
    activities = [fields(row,PUBLIC_ACTIVITY) for row in db.execute('SELECT * FROM activities WHERE owner=? ORDER BY due,id',(owner,))]
    history = []
    query = ('SELECT h.*,u.name AS actor_name FROM history h JOIN users u ON u.id=h.actor '
             'WHERE h.owner=? ORDER BY h.id DESC LIMIT 200')
    for row in db.execute(query,(owner,)):
        history.append({'id':row['id'],'recordId':row['activity_id'] or row['subject_id'],
                        'byName':row['actor_name'],'action':row['action'],'at':row['at'],'reason':row['reason'],
                        'before':json.loads(row['before_json'] or 'null'),'after':json.loads(row['after_json'])})
    return {'subjects':subjects,'activities':activities,'history':history,'write':can_write}


def known_record(db, table, owner, record_id):
    query = {'subjects':'SELECT * FROM subjects WHERE id=? AND owner=?',
             'activities':'SELECT * FROM activities WHERE id=? AND owner=?'}[table]
    row = db.execute(query,(record_id,owner)).fetchone()
    if not row:
        raise DomainError('No se encontró el registro en esta agenda.',404)
    return row


def datetime_value(value, label):
    if not isinstance(value,str) or not re.fullmatch(r'\d{4}-\d\d-\d\dT\d\d:\d\d',value):
        raise DomainError(f'Indica la fecha y hora de {label}.')
    try:
        datetime.fromisoformat(value)
    except ValueError as exc:
        raise DomainError(f'La fecha y hora de {label} no son válidas.') from exc
    return value


def subject_values(payload):
    name = required(payload,'name','el nombre de la asignatura',100)
    return name, optional(payload,'code',25).upper()


def activity_values(db,owner,payload):
    title = required(payload,'title','el título',140)
    subject = required(payload,'subject','la asignatura',64)
    known_record(db,'subjects',owner,subject)
    due = datetime_value(payload.get('due'),'entrega')
    reminder = optional(payload,'reminder',16)
    if reminder and datetime_value(reminder,'aviso')>due:
        raise DomainError('El aviso debe ser anterior o igual a la entrega.')
    kind, priority = payload.get('type'),payload.get('priority')
    if kind not in TYPES or priority not in PRIORITIES:
        raise DomainError('Selecciona el tipo y la prioridad.')
    return (subject,title,kind,priority,due,optional(payload,'description',1200),reminder)


def change(db,user,owner,action,payload):
    check_access(db,user,owner,write=True)
    is_subject = action in ('new-subject','edit-subject')
    create = action in ('new-subject','new-activity')
    if action not in ('new-subject','edit-subject','new-activity','edit-activity','complete','reopen'):
        raise DomainError('Operación desconocida.')
    table = 'subjects' if is_subject else 'activities'
    keys = PUBLIC_SUBJECT if is_subject else PUBLIC_ACTIVITY
    rid = uuid4().hex if create else required(payload,'id','el identificador del registro',64)
    original = None if create else fields(known_record(db,table,owner,rid),keys)
    reason_label = {'complete':'una nota de cierre','reopen':'el motivo de reapertura'}.get(action,'el motivo del cambio')
    reason = '' if create else required(payload,'reason',reason_label,250)
    if is_subject:
        name, code = subject_values(payload)
        try:
            if create:
                db.execute('INSERT INTO subjects VALUES (?,?,?,?,?)',(rid,owner,name,name.casefold(),code))
            else:
                db.execute('UPDATE subjects SET name=?,name_key=?,code=? WHERE id=? AND owner=?',
                           (name,name.casefold(),code,rid,owner))
        except sqlite3.IntegrityError as exc:
            raise DomainError('Ya existe una asignatura con ese nombre o código.',409) from exc
    elif action in ('new-activity','edit-activity'):
        if original and original['completed']:
            raise DomainError('Reabre la actividad antes de editarla.',409)
        values = activity_values(db,owner,payload)
        if create:
            db.execute('INSERT INTO activities(id,owner,subject,title,type,priority,due,description,reminder) VALUES (?,?,?,?,?,?,?,?,?)',
                       (rid,owner,*values))
        else:
            db.execute('UPDATE activities SET subject=?,title=?,type=?,priority=?,due=?,description=?,reminder=? WHERE id=? AND owner=?',
                       (*values,rid,owner))
    else:
        completed = int(action=='complete')
        if original['completed']==completed:
            raise DomainError('La actividad ya está en ese estado.',409)
        db.execute('UPDATE activities SET completed=? WHERE id=? AND owner=?',(completed,rid,owner))
    updated = fields(known_record(db,table,owner,rid),keys)
    if original==updated:
        raise DomainError('No hay cambios para guardar.',409)
    db.execute('INSERT INTO history(owner,actor,subject_id,activity_id,action,reason,at,before_json,after_json) VALUES (?,?,?,?,?,?,?,?,?)',
               (owner,user['id'],rid if is_subject else None,None if is_subject else rid,action,reason,
                datetime.now(timezone.utc).isoformat(timespec='seconds'),
                None if original is None else json.dumps(original,ensure_ascii=False),
                json.dumps(updated,ensure_ascii=False)))
    return rid


def state(activity,now=None):
    if activity['completed']:
        return 'Completada'
    return 'Vencida' if datetime.fromisoformat(activity['due']) < (now or datetime.now()) else 'Pendiente'


def export_csv(db,user,owner):
    data = snapshot(db,user,owner)
    names = {row['id']:row['name'] for row in data['subjects']}
    output = io.StringIO(newline='')
    writer = csv.writer(output,delimiter=';')
    writer.writerow(('Título','Asignatura','Tipo','Prioridad','Entrega','Estado','Aviso'))
    def safe(value):
        return "'"+value if value.lstrip().startswith(('=','+','-','@')) else value
    for row in data['activities']:
        writer.writerow([safe(value) for value in (row['title'],names[row['subject']],row['type'],row['priority'],
                                                   row['due'],state(row),row['reminder'])])
    return output.getvalue().encode('utf-8-sig')

