"""API de EntreRamos. Un origen, sesiones revocables y datos persistentes."""
import hashlib,json,os,re,secrets,sqlite3,time
from contextlib import closing
from urllib.parse import urlsplit
from zoneinfo import ZoneInfo
from datetime import datetime, timezone
from flask import Flask,request,g,jsonify,render_template,send_from_directory,make_response
from werkzeug.exceptions import NotFound
import domain as d
import avisos
from administracion import admin, register, students, student_detail, change_student_access
from extensions import extra
from storage import BASE,SCHEMA_VERSION,db,canonical,fold
app=Flask(__name__,static_folder=None,template_folder=str(BASE/'static'))
PROD=os.environ.get('AGENDA_ENV')=='production'
PUBLIC=urlsplit(os.environ.get('PUBLIC_URL','http://127.0.0.1:8765').rstrip('/'))
URL=f'{PUBLIC.scheme}://{PUBLIC.netloc}'
BASE_PATH=PUBLIC.path
if (PUBLIC.scheme not in ('http','https') or not PUBLIC.hostname or PUBLIC.username is not None
    or PUBLIC.query or PUBLIC.fragment or not re.fullmatch(r'(?:/[A-Za-z0-9][A-Za-z0-9_-]*)*',BASE_PATH)
    or (PROD and PUBLIC.scheme!='https')):
    raise ValueError('Configura PUBLIC_URL con la dirección del sitio. En producción usa HTTPS.')
COOKIE_PATH=BASE_PATH or '/'
COOKIE_NAME='entreramos_session' if BASE_PATH else 'agenda_session'
app.config.update(MAX_CONTENT_LENGTH=1024*1024,TRUSTED_HOSTS=[PUBLIC.hostname])

if BASE_PATH:
    dispatch=app.wsgi_app

    def mounted_app(environ,start_response):
        path=environ.get('PATH_INFO','')
        script=environ.get('SCRIPT_NAME','').rstrip('/')
        if path==BASE_PATH or path.startswith(BASE_PATH+'/'):
            environ=dict(environ,SCRIPT_NAME=BASE_PATH,PATH_INFO=path[len(BASE_PATH):] or '/')
        elif script!=BASE_PATH:
            return NotFound()(environ,start_response)
        return dispatch(environ,start_response)

    app.wsgi_app=mounted_app
dummy=d.password_hash(secrets.token_urlsafe(24))
API_READ=set('session carreras ofertas reviews planes malla plan shares agenda export.csv backup ics admin alumnos alumno avisos aviso-hora'.split())
API_WRITE=set('login register logout review resolve perfil enroll subject change slot import admin alumno avisos/claim avisos/read'.split())
UI_PATHS={'','hoy','actividades','calendario','horario','plan','administracion','avisos','registro','catalogo','login'}
ASSETS={'app.js','panel.js','alertas.js','style.css','favicon.svg'}
ACCOUNT_ATTEMPTS=5
ACCOUNT_LOCK_SECONDS=15*60

@app.before_request
def check_request():
    if request.path.startswith('/api/'):
        op=request.path[5:]
        if op not in API_READ|API_WRITE:return jsonify(error='Ruta inexistente.'),404
        if request.method not in ('OPTIONS',) and op not in (API_WRITE if request.method=='POST' else API_READ):
            return jsonify(error='Método no permitido.'),405
    if request.method=='POST' and (not request.is_json or request.headers.get('X-Agenda-Request')!='agenda' or request.headers.get('Origin')!=URL):
        raise d.DomainError('Solicitud de origen no permitido.',403)
@app.after_request
def protect(r):
    r.headers.update({'Cache-Control':'no-store','X-Content-Type-Options':'nosniff','Referrer-Policy':'no-referrer','Content-Security-Policy':"default-src 'self'; style-src 'self' 'unsafe-inline'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'"})
    return r
@app.errorhandler(d.DomainError)
def invalid(e): return jsonify(error=str(e)),e.status
@app.errorhandler(sqlite3.IntegrityError)
def integrity(e): return jsonify(error='Registro duplicado o relación incompatible.'),409
@app.get('/health')
def health():
    with closing(db()) as c: ok=c.execute('pragma user_version').fetchone()[0]==SCHEMA_VERSION
    return {'estado':'disponible' if ok else 'migración pendiente'},200 if ok else 503
@app.get('/')
@app.get('/<path:page>')
def frontend(page=''):
    if page in UI_PATHS:return render_template('index.html',site_root=BASE_PATH+'/')
    if page not in ASSETS:return 'Página inexistente.',404
    return send_from_directory(BASE/'static',page)
def revision(c,id):
    return c.execute('select (select count(*) from history where activity_id=?)+(select count(*) from events where activity=?)',(id,id)).fetchone()[0]
def rows(c,q,args=()):return [dict(x) for x in c.execute(q,args)]
def curriculum(c,plan):
    return rows(c,'select id,term,code,name from courses where plan=? order by term,rowid',(plan,))

def enroll_course(c, owner, course):
    existing=c.execute('select s.id from subjects s join enrollment e on e.subject=s.id where s.owner=? and e.course=? limit 1',(owner,course['id'])).fetchone()
    if existing:
        return existing['id']
    sid=hashlib.sha256((owner+course['id']).encode()).hexdigest()
    c.execute('insert into subjects values(?,?,?,?,?)',(sid,owner,course['name'],course['id'],''))
    c.execute('insert into enrollment values(?,?)',(sid,course['id']))
    return sid

def activity_subjects(c, owner, profile):
    enrolled={row['course']:row['subject'] for row in c.execute(
        'select e.course,e.subject from enrollment e join subjects s on s.id=e.subject where s.owner=?',(owner,))}
    semester=profile['semester']
    options=[]
    for course in curriculum(c,profile['plan']):
        subject=enrolled.get(course['id'])
        if subject or semester is None or course['term']==semester:
            options.append({'name':course['name'],'term':course['term'],
                            'subject':subject,'course':None if subject else course['id']})
    for subject in c.execute('select id,name,name_key from subjects where owner=?',(owner,)):
        if profile['plan'] and subject['name_key']=='personal/'+profile['plan']+'/'+fold(subject['name']):
            options.append({'name':subject['name'],'term':None,'subject':subject['id'],'course':None})
    return options

def choose_curriculum(c,owner,profile,b):
    keys=[b.get(k) for k in ('plan','institution','career')]
    if not all(isinstance(key,str) for key in keys) or not c.execute('select 1 from plans where id=? and institution=? and name=?',keys).fetchone():
        raise d.DomainError('Selecciona institución, carrera y plan compatibles.')
    plan=keys[0]
    semester=b.get('semester',profile['semester'] if plan==profile['plan'] else None)
    choices=b.get('courses',[])
    courses=curriculum(c,plan)
    if b.get('load_all') is True:
        semester=None
        choices=[course['id'] for course in courses]
    else:
        if not isinstance(choices,list) or len(choices)>100 or not all(isinstance(x,str) for x in choices):
            raise d.DomainError('Revisa los ramos seleccionados.')
    if semester is not None and (type(semester) is not int or not 1<=semester<=24):
        raise d.DomainError('Selecciona un semestre válido.')
    available={x['id']:x for x in courses if semester is None or x['term']==semester}
    if (semester is not None and courses and not available) or set(choices)-available.keys():
        raise d.DomainError('Selecciona ramos del semestre y de la malla elegidos.')
    c.execute("update profiles set plan=?,semester=?,verification=case when plan=? then verification else 'Pendiente' end where user=?",(plan,semester,plan,owner))
    for course_id in dict.fromkeys(choices):
        enroll_course(c,owner,available[course_id])
    return {'ok':True}

def santiago_instant(local):
    zone=ZoneInfo('America/Santiago')
    instant=local.replace(tzinfo=zone,fold=1).astimezone(timezone.utc)
    return instant if instant.astimezone(zone).replace(tzinfo=None)==local else None

def validate_activity_time(values, previous):
    now=datetime.now(timezone.utc)
    for field,label in (('due','entrega'),('reminder','aviso')):
        value=values.get(field)
        if field=='reminder' and not value:
            continue
        local=datetime.fromisoformat(d.datetime_value(value,label))
        if previous is not None and value==previous[field]:
            continue
        instant=santiago_instant(local)
        if instant is None:
            raise d.DomainError('La hora elegida no existe en el horario de Santiago por el cambio de hora.')
        if instant<=now:
            raise d.DomainError(f'Programa la hora de {label} a partir del próximo minuto.')

def academic_role(p):
    return ('Administrador' if p['system_admin'] else 'Docente' if p['jefe'] else {'catalogo':'Coordinación académica','estudiante':'Estudiante','consulta':'Tutor académico'}[p['role']])

def login(c,b):
    now=int(time.time())
    identifier=str(b.get('rut',b.get('email',''))).strip().lower()
    rut='' if '@' in identifier else canonical(identifier)
    u=c.execute('''select u.*,p.system_admin,p.failed,p.locked_until from users u join profiles p on p.user=u.id
                   where p.blocked=0 and (p.rut=? or (p.rut is null and u.email=?))''',(rut,identifier)).fetchone()
    if u and PROD and u['id'].startswith('demo-'):
        u=None
    administrator=bool(u and u['system_admin'])
    bucket=(request.remote_addr or '')+(':admin' if administrator else '')
    key=hashlib.sha256(bucket.encode()).hexdigest()
    c.execute('delete from attempts where expires<=?',(now,))
    rec=c.execute('select n from attempts where bucket=?',(key,)).fetchone()
    if rec and rec[0]>=15:return {'error':'Espera unos minutos antes de intentar nuevamente.'},429
    password=b.get('password')
    valid=d.check_password(password if isinstance(password,str) and len(password)<=128 else '',u['password_hash'] if u else dummy)
    if not u or not valid:
        if u and not administrator and u['locked_until']<=now:
            failures=1 if u['locked_until'] else u['failed']+1
            locked_until=now+ACCOUNT_LOCK_SECONDS if failures>=ACCOUNT_ATTEMPTS else 0
            c.execute('update profiles set failed=?,locked_until=? where user=?',(failures,locked_until,u['id']))
            if locked_until:c.execute('delete from sessions where user_id=?',(u['id'],))
        c.execute('insert into attempts values(?,1,?) on conflict(bucket) do update set n=n+1',(key,now+600))
        return {'error':'Identificador o contraseña incorrectos.'},401
    if not administrator and u['locked_until']>now:
        until=datetime.fromtimestamp(u['locked_until'],ZoneInfo('America/Santiago')).strftime('%d/%m/%Y a las %H:%M')
        return {'error':f'Acceso bloqueado hasta el {until} (Santiago). Puedes solicitar el desbloqueo a Administración.'},423
    c.execute('update profiles set failed=0,locked_until=0 where user=?',(u['id'],))
    c.execute('delete from attempts where bucket=?',(key,))
    d.revoke_session(c,request.cookies.get(COOKIE_NAME))
    r=make_response(jsonify(d.public_user(u)))
    r.set_cookie(COOKIE_NAME,d.session_token(c,u['id']),httponly=True,secure=PROD,samesite='Strict',max_age=43200,path=COOKIE_PATH)
    return r
@app.route('/api/<path:op>',methods=['GET','POST'])
def api(op):
    post=request.method=='POST'
    b=request.get_json() if post else {}
    if not isinstance(b,dict):raise d.DomainError('Se esperaba un objeto.')
    with closing(db()) as c,c:
        c.execute('BEGIN IMMEDIATE' if post else 'BEGIN')
        c.create_function('fold',1,fold)
        if op=='login' and post:return login(c,b)
        if op=='register' and post:return register(c,b,production=PROD)
        u=d.session_user(c,request.cookies.get(COOKIE_NAME))
        p=c.execute('select * from profiles where user=?',(u['id'],)).fetchone() if u else None
        if not p or p['blocked'] or (not p['system_admin'] and p['locked_until']>int(time.time())) or (PROD and u['id'].startswith('demo-')):
            raise d.DomainError('Inicia sesión para continuar.',401)
        u=dict(u);u['read_only']=int(p['role']!='estudiante')
        owner=b.get('owner',u['id']) if post else request.args.get('owner',u['id'])
        if op=='logout' and post:
            d.revoke_session(c,request.cookies.get(COOKIE_NAME));r=make_response({'ok':True});r.delete_cookie(COOKIE_NAME,path=COOKIE_PATH);return r
        if op=='aviso-hora':
            due=avisos.instant(request.args.get('due'))
            lead=request.args.get('lead',0,type=int)
            if lead not in avisos.LEADS:raise d.DomainError('Elige una antelación válida.')
            return {'local_time':avisos.local_time(due-lead*60)}
        if op in ('avisos','avisos/claim','avisos/read'):
            if p['role']!='estudiante' or owner!=u['id']:
                raise d.DomainError('Acceso a avisos denegado.',403)
            if not post:return {'items':avisos.inbox(c,owner)}
            return avisos.acknowledge(c,owner,op.split('/')[1],b)
        if op in ('alumnos','alumno'):
            if not p['system_admin']:raise d.DomainError('Permiso de administración requerido.',403)
            if op=='alumnos':return students(c,request.args)
            if post:return change_student_access(c,u['id'],b)
            return student_detail(c,request.args.get('id',''))
        if op=='admin':
            if not p['system_admin']:raise d.DomainError('Permiso de administración requerido.',403)
            return admin(c,u['id'],request.method,b)
        if op=='session':return {'user':dict(d.public_user(u),role=p['role'],system_admin=bool(p['system_admin']),perfil=academic_role(p)),'agendas':d.access_list(c,u)}
        if op=='carreras' and not post:
            items=json.loads((BASE/'catalogo/carreras-inacap.json').read_text(encoding='utf8'))
            needle=fold(request.args.get('q',''))
            for plan in rows(c,"select name,institution,source from plans where id like 'sies2026/%' order by institution,name"):
                items.append(dict(name=plan['name'],labels=[plan['institution']],url=plan['source'],mallas=[]))
            return [item for item in items if needle in fold(item['name']+' '+' '.join(item['labels']))]
        if op=='ofertas' and not post:
            term='%'+fold(request.args.get('q',''))+'%'
            return rows(c,'select * from offers where fold(career||char(32)||campus) like ? order by institution,career,id limit 50 offset ?', (term,max(0,request.args.get('offset',0,type=int))))
        if op=='review' and post:
            if p['role']!='estudiante':raise d.DomainError('Requiere cuenta de estudiante.',403)
            c.execute('insert or ignore into reviews(actor,offer) values(?,?)',(u['id'],b.get('offer')));return {'ok':True}
        if op in ('reviews','resolve') and p['system_admin']:raise d.DomainError('Se requiere el perfil Coordinación académica.',403)
        if op=='reviews' and p['role']=='catalogo':return rows(c,'select r.id,o.institution,o.career,r.at,r.resolution from reviews r join offers o on o.id=r.offer order by r.id desc limit 100')
        if op=='resolve' and post:
            if p['role']!='catalogo':raise d.DomainError('Permiso de catálogo requerido.',403)
            decision=d.required(b,'decision','la decisión',250)
            if not c.execute('update reviews set resolution=?,reviewer=? where id=? and resolution is null',(decision,u['id'],b.get('id'))).rowcount:raise d.DomainError('Solicitud ya resuelta o inexistente.',409)
            return {'ok':True}
        if op=='planes' and not post:
            return rows(c,'select p.id,p.institution,p.name,p.version,exists(select 1 from courses k where k.plan=p.id) has_courses from plans p order by p.institution,p.name,has_courses desc,p.version')
        if op=='malla' and not post:
            plan_id=request.args.get('plan','')
            if not c.execute('select 1 from plans where id=?',(plan_id,)).fetchone():
                raise d.DomainError('Plan inexistente.',404)
            return {'courses':curriculum(c,plan_id)}
        if op=='perfil' and post:
            if p['role']!='estudiante' or owner!=u['id']:raise d.DomainError('Permiso denegado.',403)
            return choose_curriculum(c,owner,p,b)
        if op=='register':raise d.DomainError('Solicita tu cuenta al encargado.',403)
        if post and p['role']!='estudiante':raise d.DomainError('Este rol tiene acceso de lectura.',403)
        d.check_access(c,u,owner,write=post)
        profile=c.execute('select * from profiles where user=?',(owner,)).fetchone()
        if op=='plan' and not post:
            return {'plan':rows(c,'select * from plans where id=?',(profile['plan'],)),
                    'courses':curriculum(c,profile['plan']), 'semester':profile['semester'],
                    'enrolled':rows(c,'select e.course,e.subject from enrollment e join subjects s on s.id=e.subject where s.owner=?',(owner,)),
                    'verification':profile['verification'],
                    'activity_subjects':activity_subjects(c,owner,profile)}
        if op=='subject' and post:
            if not profile['plan']:raise d.DomainError('Elige tu carrera primero.')
            name=d.required(b,'name','el ramo',100)
            key='personal/'+profile['plan']+'/'+fold(name)
            sid=hashlib.sha256((owner+key).encode()).hexdigest()
            c.execute('insert or ignore into subjects values(?,?,?,?,?)',(sid,owner,name,key,''))
            return {'id':sid}
        if op=='enroll' and post:
            course=c.execute('select * from courses where id=? and plan=?',(b.get('course'),profile['plan'])).fetchone()
            if not course:raise d.DomainError('Selecciona una asignatura de tu plan.')
            return {'id':enroll_course(c,owner,course)}
        if op=='shares' and not post:return d.grant_list(c,u)
        if op=='agenda' and not post:
            a=d.snapshot(c,u,owner)
            deleted={x[0] for x in c.execute('select t.id from trash t join activities a on a.id=t.id where a.owner=?',(owner,))}
            for activity in a['activities']:
                activity.update(revision=revision(c,activity['id']),deleted=activity['id'] in deleted)
            if owner==u['id'] and p['role']=='estudiante':
                alarms={r['activity']:r for r in c.execute('select * from alarms where recipient=?',(owner,))}
                for activity in a['activities']:
                    alarm=alarms.get(activity['id'])
                    activity['alarm_enabled']=bool(alarm and alarm['status'] not in ('cancelled','disabled'))
                    activity['lead_minutes']=alarm['lead_minutes'] if alarm else 0
                    activity['alert_at']=datetime.fromtimestamp(alarm['scheduled_at'],timezone.utc).isoformat() if activity['alarm_enabled'] else None
                    activity['reminder_local']=avisos.local_time(alarm['scheduled_at']) if activity['alarm_enabled'] else ''
            if owner!=u['id']:
                for activity in a['activities']:
                    activity['reminder']=''
            a['trash']=[x for x in a['activities'] if x['deleted']]
            a['activities']=[x for x in a['activities'] if not x['deleted']]
            a['slots']=rows(c,'select s.*,b.name from slots s join subjects b on b.id=s.subject where s.owner=? order by day,start',(owner,))
            a['history'] += [dict(recordId=r['activity'],byName=r['name'],action=r['action'],at=r['at'],reason=r['reason'],before=None,after={}) for r in c.execute('select e.*,u.name from events e join activities a on a.id=e.activity join users u on u.id=e.actor where a.owner=?',(owner,))]
            return a
        if op=='export.csv' and not post:return app.response_class(d.export_csv(c,u,owner),mimetype='text/csv')
        if op=='change' and post:
            action=b.get('action'); rid=b.get('id');token=b.get('token')
            if not isinstance(token,str) or not 8<=len(token)<=100:raise d.DomainError('Falta el identificador del envío.')
            digest=hashlib.sha256(json.dumps(b,sort_keys=True).encode()).hexdigest()
            old=c.execute('select * from writes where owner=? and token=?',(owner,token)).fetchone()
            if old:
                if old['digest']!=digest:raise d.DomainError('El envío cambió.',409)
                return {'id':old['result']}
            if action not in ('new-activity','edit-activity','complete','reopen','trash','restore'):raise d.DomainError('Operación no disponible.')
            if action!='new-activity':
                current=d.known_record(c,'activities',owner,rid)
                if revision(c,rid)!=b.get('revision'):return {'error':'Esta actividad cambió desde que la abriste','current':dict(current),'revision':revision(c,rid)},409
                deleted=c.execute('select 1 from trash where id=?',(rid,)).fetchone()
                if bool(deleted)!=(action=='restore'):raise d.DomainError('Revisa el estado en la papelera.',409)
            if action in ('trash','restore'):
                reason=d.required(b,'reason','el motivo',250)
                if action=='trash':c.execute('insert into trash values(?)',(rid,))
                else:c.execute('delete from trash where id=?',(rid,))
                c.execute('insert into events(activity,actor,action,reason) values(?,?,?,?)',(rid,u['id'],action,reason))
            else:
                if action in ('new-activity','edit-activity'):
                    previous=None if action=='new-activity' else current
                    enabled,lead=avisos.activity_options(c,rid,b)
                    if 'alarm_enabled' in b:
                        # Retain the previous value on an unrelated edit of a past activity.
                        scheduled=avisos.instant(b.get('due'),'entrega')-lead*60 if enabled else None
                        reminder=avisos.local_time(scheduled) if enabled else ''
                        if enabled and scheduled<=avisos.now() and (
                                previous is None or b['due']!=previous['due'] or reminder!=previous['reminder']):
                            raise d.DomainError('Elige una fecha y hora de aviso futura.')
                        b=dict(b,reminder=reminder if reminder<=b['due'] else '')
                    validate_activity_time(b,previous)
                    if b.get('course'):
                        course_id=b['course']
                        if not isinstance(course_id,str):
                            raise d.DomainError('Selecciona un ramo válido.')
                        course=c.execute('select * from courses where id=? and plan=?',(course_id,profile['plan'])).fetchone()
                        if not course or (profile['semester'] is not None and course['term']!=profile['semester']):
                            raise d.DomainError('Selecciona un ramo de la malla de tu semestre.')
                        b=dict(b,subject=enroll_course(c,owner,course))
                    personal=c.execute('select name_key,name from subjects where owner=? and id=?',(owner,b.get('subject'))).fetchone()
                    personal_matches=personal and profile['plan'] and personal['name_key']=='personal/'+profile['plan']+'/'+fold(personal['name'])
                    if action=='new-activity' and not personal_matches and not c.execute('select 1 from enrollment e join courses k on k.id=e.course join subjects s on s.id=e.subject where s.owner=? and s.id=? and k.plan=?',(owner,b.get('subject'),profile['plan'])).fetchone():raise d.DomainError('Selecciona una asignatura de tu plan.')
                    title=d.required(b,'title','el título',140)
                    if not any(x.isalnum() for x in title) or any(ord(x)<32 for x in title):raise d.DomainError('Escribe un título legible.')
                rid=d.change(c,u,owner,action,b)
            if action in ('new-activity','edit-activity'):
                avisos.sync(c,rid,owner,enabled,lead,disable=not enabled)
            elif action in ('complete','trash'):
                avisos.sync(c,rid,owner,False)
            elif action in ('restore','reopen'):
                existing=c.execute("select scheduled_at from alarms where activity=? and status<>'disabled'",(rid,)).fetchone()
                activity=c.execute('select completed,due from activities where id=?',(rid,)).fetchone()
                if existing and not activity['completed'] and existing['scheduled_at']>avisos.now():
                    lead=(avisos.instant(activity['due'])-existing['scheduled_at'])//60
                    if lead>=0:avisos.sync(c,rid,owner,True,lead)
            c.execute('insert into writes values(?,?,?,?)',(owner,token,digest,rid))
            return {'id':rid}
        return extra(c,op,post,owner,u,b)
