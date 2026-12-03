"""Ensayo local sobre una base temporal independiente de los datos del operador."""
import csv,os,tempfile,unittest
from contextlib import closing
from pathlib import Path
from concurrent.futures import ThreadPoolExecutor
from threading import Barrier
sandbox=tempfile.TemporaryDirectory()
os.environ.update(AGENDA_ENV='test',AGENDA_DB=str(Path(sandbox.name)/'agenda.sqlite3'),PUBLIC_URL='http://127.0.0.1:8765')
from storage import canonical,db,dv,migrate,load_catalog,DB
from domain import DomainError
from gestionar import demo
from app import app
def client():return app.test_client()
BASE='http://127.0.0.1:8765'
def post(c,route,b):return c.post('/api/'+route,json=b,headers={'X-Agenda-Request':'agenda','Origin':BASE},base_url=BASE)
def get(c,route):return c.get('/api/'+route,base_url=BASE)
class Agenda(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        migrate();load_catalog();demo()
        with (DB.parent/'USUARIOS_DEMO.txt').open(encoding='utf8') as f:
            next(f);cls.accounts=list(csv.DictReader(f,delimiter='\t'))
    def auth(self,i):
        c=client();a=self.accounts[i];self.assertEqual(post(c,'login',{'rut':a['Acceso'],'password':a['Contraseña']}).status_code,200);return c
    def test_rut(self):
        for body in ('99000001','1000005','1000001','1000000'):
            rut=body+'-'+dv(body);self.assertEqual(canonical(rut.lower().replace('-','')),rut)
        for bad in ('','0000000-0','1?2345678-5','12.34.567-8','99000001-0','000000-0'):
            with self.assertRaises(DomainError):canonical(bad)
    def test_access(self):
        for i in range(6):self.auth(i)
        a,b,v,adm=[self.auth(i) for i in (0,1,4,5)]
        for path in ('agenda','ics','backup','plan'):
            self.assertEqual(get(b,path+'?owner=demo-1').status_code,403)
            self.assertEqual(get(v,path+'?owner=demo-1').status_code,200)
        self.assertEqual(post(v,'change',{'owner':'demo-1'}).status_code,403)
        self.assertEqual(get(adm,'reviews').status_code,403)
        mayor,jefe=self.auth(6),self.auth(7)
        self.assertEqual(get(mayor,'reviews').status_code,200)
        for client,perfil in [(adm,'Administrador'),(mayor,'Coordinación académica'),(jefe,'Docente')]:
            self.assertEqual(get(client,'session').json['user']['perfil'],perfil)
        self.assertEqual(get(jefe,'agenda').status_code,200)
        self.assertEqual(get(jefe,'admin').status_code,403)
        self.assertEqual(get(mayor,'admin').status_code,403)
        self.assertEqual(get(a,'reviews').status_code,404)
        with closing(db()) as c,c:c.execute("update profiles set blocked=1 where user='demo-2'")
        self.assertEqual(get(b,'session').status_code,401)
        with closing(db()) as c,c:c.execute("update profiles set blocked=0 where user='demo-2'")
    def test_concurrency(self):
        clients=[self.auth(0),self.auth(0)]
        a=get(clients[0],'agenda').json['activities'][0]
        a=next(x for x in get(clients[0],'agenda').json['activities'] if not x['completed'])
        barrier=Barrier(2)
        def edit(i):
            values=dict(a,owner='demo-1',title='Prueba '+str(i),action='edit-activity',reason='Ensayo concurrente',token='concurrente-'+str(i))
            barrier.wait()
            return post(clients[i],'change',values).status_code,values
        with ThreadPoolExecutor(2) as pool:r=list(pool.map(edit,range(2)))
        self.assertEqual(sorted(x[0] for x in r),[200,409])
        winner=next(x[1] for x in r if x[0]==200)
        self.assertEqual(post(clients[0],'change',winner).status_code,200)
        final=get(clients[0],'agenda').json
        row=next(x for x in final['activities'] if x['id']==a['id'])
        self.assertEqual((row['revision'],row['title']),(a['revision']+1,winner['title']))
    def test_catalog(self):
        load_catalog()
        with closing(db()) as c,c:
            self.assertEqual(c.execute('select count(*) from offers').fetchone()[0],1454)
            self.assertEqual(c.execute("select count(*) from plans where institution not in ('CFT INACAP','IP INACAP')").fetchone()[0],34)
        a=self.auth(0);self.assertEqual(post(a,'enroll',{'course':'otro-plan'}).status_code,400)
    def test_lifecycle(self):
        a=self.auth(2)
        activity=next(x for x in get(a,'agenda').json['activities'] if not x['completed'])
        for action in ('complete','reopen','trash','restore'):
            reason='Comprobación '+action
            result=post(a,'change',dict(action=action,id=activity['id'],revision=activity['revision'],reason=reason,token='ciclo-demo-'+action))
            self.assertEqual(result.status_code,200,result.json)
            snap=get(a,'agenda').json
            activity=next(x for x in snap['activities']+snap['trash'] if x['id']==activity['id'])
            self.assertTrue(any(x['reason']==reason for x in snap['history']))
    def test_selection(self):
        a=self.auth(0)
        plans=get(a,'planes').json
        self.assertEqual(len([p for p in plans if p['id'].startswith('ficha/')]),68)
        pending=next(p for p in plans if p['id'].startswith('ficha/'))
        self.assertEqual(post(a,'perfil',dict(plan=pending['id'],career=pending['name'],institution=pending['institution'])).status_code,200)
        self.assertEqual(get(a,'plan').json['courses'],[])
        b=self.auth(2)
        foreign=get(b,'plan').json['courses'][0]['id']
        self.assertEqual(post(a,'enroll',{'course':foreign}).status_code,400)
        original=next(p for p in plans if p['id']=='ip-fb5-2027')
        self.assertEqual(post(a,'perfil',dict(plan=original['id'],career=original['name'],institution=original['institution'])).status_code,200)
    def test_administration(self):
        manager=self.auth(5)
        student=self.auth(0)
        self.assertEqual(get(student,'admin').status_code,403)
        rut='99000009-'+dv('99000009')
        issued=post(manager,'admin',dict(action='invite',rut=rut))
        self.assertEqual(issued.status_code,200)
        from secrets import token_urlsafe
        password=token_urlsafe(16)
        b=dict(rut=rut,first='Ensayo',last='Registro',email='ensayo@example.invalid',password=password,confirm=password,invite=issued.json['code'])
        guest=client()
        self.assertEqual(post(guest,'register',b).status_code,200)
        self.assertEqual(post(guest,'register',b).status_code,403)
        self.assertEqual(post(guest,'login',dict(rut=rut,password=password)).status_code,401)
        row=next(x for x in get(manager,'alumnos?q='+rut).json['items'])
        self.assertTrue(row['pending'])
        def change(action,**kwargs):
            self.assertEqual(post(manager,'admin',dict(target=row['id'],action=action,reason='Ensayo de acceso',**kwargs)).status_code,200)
        change('activate')
        self.assertEqual(post(guest,'login',dict(rut=rut,password=password)).status_code,200)
        change('revoke')
        self.assertEqual(get(guest,'session').status_code,401)
        change('role',role='consulta')
        self.assertEqual(post(guest,'login',dict(rut=rut,password=password)).status_code,200)
        self.assertEqual(get(guest,'session').json['user']['role'],'consulta')
        change('block')
        self.assertEqual(post(guest,'login',dict(rut=rut,password=password)).status_code,401)
        self.assertEqual(set(get(manager,'admin').json),{'accounts'})
    def test_optional_invitation_with_pending_approval(self):
        from secrets import token_urlsafe
        guest,manager=client(),self.auth(5)
        for index,blank in enumerate(({}, {'invite':''}, {'invite':'  '})):
            body=str(98123010+index)
            rut=body+'-'+dv(body)
            password=token_urlsafe(16)
            registration=dict(rut=rut,first='Estudiante',last='Invitado',email=f'invitado{index}@example.invalid',
                              password=password,confirm=password)
            self.assertEqual(post(manager,'admin',dict(action='invite',rut=rut)).status_code,200)
            self.assertEqual(post(guest,'register',dict(registration,invite='codigo-incorrecto')).status_code,403)
            result=post(guest,'register',dict(registration,**blank))
            self.assertEqual(result.status_code,200)
            self.assertTrue(result.json['pending'])
            self.assertEqual(post(guest,'login',dict(rut=rut,password=password)).status_code,401)
            account=next(row for row in get(manager,'alumnos?q='+rut).json['items'])
            self.assertTrue(account['pending'])
            self.assertEqual(post(manager,'admin',dict(action='activate',target=account['id'],reason='Ensayo de activación')).status_code,200)
            self.assertEqual(post(guest,'login',dict(rut=rut,password=password)).status_code,200)
            post(guest,'logout',{})
    def test_login_profile(self):
        a=self.accounts[0]
        guest=client()
        creds=dict(rut=a['Acceso'],password=a['Contraseña'])
        self.assertEqual(post(guest,'login',creds).status_code,200)
        self.assertEqual(get(guest,'session').json['user']['perfil'],'Estudiante')
        self.assertEqual(post(guest,'login',dict(creds,perfil='Administrador')).status_code,200)
        self.assertFalse(get(guest,'session').json['user']['system_admin'])
        self.assertEqual(get(guest,'admin').status_code,403)

    def test_lock_after_five_and_administrator_reactivation(self):
        active,guest,manager,bystander=self.auth(1),client(),self.auth(5),self.auth(2)
        self.assertTrue(get(manager,'session').json['user']['system_admin'])
        account=self.accounts[1]
        credentials=dict(rut=account['Acceso'],password=account['Contraseña'])
        wrong=dict(credentials,password='contraseña incorrecta')
        for _ in range(4):self.assertEqual(post(guest,'login',wrong).status_code,401)
        self.assertEqual(post(guest,'login',credentials).status_code,200)
        for _ in range(5):self.assertEqual(post(guest,'login',wrong).status_code,401)
        self.assertEqual(get(active,'session').status_code,401)
        self.assertEqual(post(guest,'login',credentials).status_code,423)
        locked=get(manager,'alumno?id=demo-2').json['student']
        self.assertEqual(locked['status'],'Bloqueo temporal')
        self.assertTrue(any(s['id']=='demo-2' for s in get(manager,'alumnos?status=blocked').json['items']))
        self.assertFalse(any(s['id']=='demo-2' for s in get(manager,'alumnos?status=active').json['items']))
        self.assertEqual(post(guest,'login',wrong).status_code,401)
        self.assertEqual(get(manager,'alumno?id=demo-2').json['student']['locked_until'],locked['locked_until'])
        release=dict(target='demo-2',action='activate',reason='Identidad comprobada')
        self.assertEqual(post(bystander,'alumno',release).status_code,403)
        self.assertTrue(post(manager,'alumno',release).json['changed'])
        self.assertEqual(post(guest,'login',credentials).status_code,200)

    def test_lock_expires_for_staff_and_administrator_is_exempt(self):
        import time
        from unittest.mock import patch
        guest=client()
        administrator=self.accounts[5]
        docent=self.accounts[7]
        for _ in range(5):self.assertEqual(post(guest,'login',dict(rut=administrator['Acceso'],password='incorrecta')).status_code,401)
        self.assertEqual(post(guest,'login',dict(rut=administrator['Acceso'],password=administrator['Contraseña'])).status_code,200)
        self.assertEqual(post(guest,'admin',dict(target='demo-6',action='block')).status_code,403)
        manager=guest
        guest=client()
        credentials=dict(rut=docent['Acceso'],password=docent['Contraseña'])
        now=int(time.time())
        with patch('app.time.time',return_value=now):
            for _ in range(5):self.assertEqual(post(guest,'login',dict(credentials,password='incorrecta')).status_code,401)
            account=next(r for r in get(manager,'admin').json['accounts'] if r['id']=='demo-8')
            self.assertEqual(account['locked_until'],now+15*60)
        with patch('app.time.time',return_value=now+15*60-1):
            self.assertEqual(post(guest,'login',credentials).status_code,423)
        with patch('app.time.time',return_value=now+15*60):
            self.assertEqual(post(guest,'login',credentials).status_code,200)
        with closing(db()) as c:
            self.assertEqual(tuple(c.execute("select failed,locked_until from profiles where user='demo-8'").fetchone()),(0,0))
    def test_route_contract(self):
        from app import API_READ,API_WRITE,UI_PATHS,ASSETS
        guest=client()
        for page in UI_PATHS|ASSETS|{'health'}:
            with guest.get('/'+page,base_url=BASE) as response:self.assertEqual(response.status_code,200,page)
        for path in ('/inventada','/hoy/otra','/api/inventada','/index.html'):
            self.assertEqual(guest.get(path,base_url=BASE).status_code,404,path)
        for op in API_READ|API_WRITE:
            if op in API_READ:self.assertEqual(get(guest,op).status_code,401,op)
            else:self.assertEqual(get(guest,op).status_code,405,op)
            result=post(guest,op,{})
            if op not in API_WRITE:self.assertEqual(result.status_code,405,op)
            else:self.assertIn(result.status_code,(400,401),op)
    def test_open_account(self):
        from secrets import token_urlsafe
        guest=client()
        body='98222001';rut=body+'-'+dv(body);password=token_urlsafe(16)
        registration=dict(first='Prueba',last='Académica',email='nueva@example.invalid',rut=rut,password=password,confirm=password,role='administrador')
        self.assertEqual(post(guest,'register',dict(registration,rut=body+'-!')).status_code,400)
        self.assertFalse(post(guest,'register',registration).json['pending'])
        self.assertEqual(post(guest,'login',dict(rut=rut,password=password,perfil='Estudiante')).status_code,200)
        self.assertEqual(get(guest,'admin').status_code,403)
        plan=next(p for p in get(guest,'planes').json if p['name']=='DERECHO')
        self.assertEqual(post(guest,'perfil',dict(plan=plan['id'],career=plan['name'],institution=plan['institution'])).status_code,200)
        sid=post(guest,'subject',dict(name='Ramo de prueba')).json['id']
        self.assertEqual(post(guest,'change',dict(action='new-activity',token='ensayo-estudiante',subject=sid,type='Prueba',priority='Alta',title='Control',due='2027-05-14T10:00')).status_code,200)
    def test_load_curriculum_by_semester(self):
        student=self.auth(3)
        plan_id='uchile-derecho'
        malla=get(student,'malla?plan='+plan_id).json['courses']
        first=[row['id'] for row in malla if row['term']==1]
        second=[row['id'] for row in malla if row['term']==2]
        self.assertGreater(len(first),1)
        selection=dict(plan=plan_id,institution='UNIVERSIDAD DE CHILE',career='DERECHO',semester=1,courses=first)
        self.assertEqual(post(student,'perfil',dict(selection,courses=first+second)).status_code,400)
        self.assertEqual(get(student,'plan').json['plan'][0]['id'],'cft-b5-2023')
        previous=get(student,'agenda').json
        for _ in range(2):
            self.assertEqual(post(student,'perfil',selection).status_code,200)
        result=get(student,'plan').json
        self.assertEqual(result['semester'],1)
        self.assertEqual(sum(row['course'] in first for row in result['enrolled']),len(first))
        self.assertEqual(post(student,'perfil',dict(selection,semester=2,courses=second[:1])).status_code,200)
        result=get(student,'plan').json
        self.assertEqual(result['semester'],2)
        self.assertEqual(sum(row['course'] in second for row in result['enrolled']),1)
        agenda=get(student,'agenda').json
        self.assertEqual(agenda['slots'],previous['slots'])
        self.assertTrue({s['id'] for s in previous['subjects']} <= {s['id'] for s in agenda['subjects']})
    def test_activity_from_curriculum(self):
        student=self.auth(1)
        plan=get(student,'plan').json
        self.assertEqual(len(get(student,'agenda').json['subjects']),1)
        self.assertGreater(len(plan['activity_subjects']),1)
        first=next(row for row in plan['activity_subjects'] if row['term']==1 and row['course'])
        second=next(row for row in plan['activity_subjects'] if row['term']==2 and row['course'])
        plan_id=plan['plan'][0]['id']
        profile=dict(plan=plan_id,institution='IP INACAP',career='Analista Programador',semester=1,courses=[])
        self.assertEqual(post(student,'perfil',profile).status_code,200)
        entry=dict(action='new-activity',course=first['course'],title='Prueba en ramo nuevo',
                   type='Prueba',priority='Media',due='2027-03-18T09:00',token='actividad-ramo-nuevo')
        self.assertEqual(post(student,'change',dict(entry,course=second['course'])).status_code,400)
        self.assertEqual(post(student,'change',dict(entry,title='')).status_code,400)
        self.assertEqual(len(get(student,'agenda').json['subjects']),1)
        saved=post(student,'change',entry)
        self.assertEqual(saved.status_code,200)
        self.assertEqual(post(student,'change',entry).json,saved.json)
        updated=get(student,'agenda').json
        self.assertEqual(len(updated['subjects']),2)
        self.assertTrue(any(a['id']==saved.json['id'] for a in updated['activities']))
    def test_whole_curriculum_and_future_activity(self):
        from datetime import datetime,timedelta
        from zoneinfo import ZoneInfo
        student=self.auth(1)
        plan=get(student,'plan').json['plan'][0]
        request=dict(plan=plan['id'],institution=plan['institution'],career=plan['name'],load_all=True)
        for _ in range(2):
            self.assertEqual(post(student,'perfil',request).status_code,200)
        state=get(student,'plan').json
        self.assertIsNone(state['semester'])
        self.assertEqual(len(state['enrolled']),len(state['courses']))
        self.assertGreater(len({course['term'] for course in state['courses']}),1)
        now=datetime.now(ZoneInfo('America/Santiago')).replace(second=0,microsecond=0)
        values=dict(action='new-activity',subject=state['enrolled'][0]['subject'],title='Prueba con horario',
                    type='Prueba',priority='Media',token='horario-prueba')
        for due in (now-timedelta(minutes=1),now):
            response=post(student,'change',dict(values,due=due.strftime('%Y-%m-%dT%H:%M')))
            self.assertEqual(response.status_code,400)
        future=(now+timedelta(minutes=2)).strftime('%Y-%m-%dT%H:%M')
        self.assertEqual(post(student,'change',dict(values,due=future,reminder=now.strftime('%Y-%m-%dT%H:%M'))).status_code,400)
        response=post(student,'change',dict(values,due=future))
        self.assertEqual(response.status_code,200)
        activity=next(row for row in get(student,'agenda').json['activities'] if row['id']==response.json['id'])
        self.assertEqual(activity['due'],future)
        self.assertEqual(datetime.fromisoformat(activity['alert_at']),now+timedelta(minutes=2))
    def test_student_access_card_and_revocation(self):
        admin,student=self.auth(5),self.auth(0)
        self.assertEqual(get(student,'alumnos').status_code,403)
        results=get(admin,'alumnos?q=Antonia&status=active').json['items']
        self.assertEqual(len(results),1)
        self.assertNotIn('rut',results[0])
        self.assertEqual(get(admin,'alumno?id=demo-8').status_code,404)
        self.assertEqual(get(admin,'alumno?id=demo-1').json['student']['career'],'Analista Programador')
        before=get(student,'agenda').json['activities']
        body=dict(target='demo-1',action='block',reason='Ensayo de bloqueo')
        self.assertTrue(post(admin,'alumno',body).json['changed'])
        self.assertFalse(post(admin,'alumno',body).json['changed'])
        self.assertEqual(get(student,'avisos').status_code,401)
        a=self.accounts[0];cred=dict(rut=a['Acceso'],password=a['Contraseña'])
        self.assertEqual(post(client(),'login',cred).status_code,401)
        self.assertTrue(post(admin,'alumno',dict(body,action='activate')).json['changed'])
        self.assertEqual(get(student,'agenda').status_code,401)
        self.assertEqual(post(student,'login',cred).status_code,200)
        self.assertEqual(get(student,'agenda').json['activities'],before)
        self.assertEqual(len(get(admin,'alumno?id=demo-1').json['history']),2)

    def test_persisted_alarm_claim_read_and_cancel(self):
        import avisos
        from datetime import datetime,timedelta,timezone
        from unittest.mock import patch
        a,b,other=self.auth(0),self.auth(0),self.auth(1)
        due=(datetime.now(avisos.ZONE)+timedelta(hours=1)).replace(second=0,microsecond=0)
        fmt='%Y-%m-%dT%H:%M'
        settings=dict(action='new-activity',subject=get(a,'agenda').json['subjects'][0]['id'],
                      title='BD II · Prueba 1 de C++',type='Prueba',priority='Alta',due=due.strftime(fmt),
                      alarm_enabled=True,lead_minutes=5,token='avisos-ensayo-1')
        self.assertEqual(post(a,'change',dict(settings,title='...  !!!')).status_code,400)
        rid=post(a,'change',settings).json['id']
        def alert(client):
            return next((x for x in get(client,'avisos').json['items'] if x['activity']==rid),None)
        first=alert(a)
        self.assertEqual(first['state'],'scheduled')
        self.assertEqual(get(other,'avisos?owner=demo-1').status_code,403)
        self.assertFalse(post(other,'avisos/read',dict(generation=first['generation'])).json['read'])
        self.assertFalse(post(a,'avisos/claim',dict(generation=first['generation'])).json['claimed'])
        editing=dict(settings,id=rid,action='edit-activity',token='avisos-ensayo-2',reason='Cambia la fecha',
                     due=(due+timedelta(minutes=15)).strftime(fmt),revision=1)
        self.assertEqual(post(a,'change',editing).status_code,200)
        current=alert(b)
        self.assertNotEqual(first['generation'],current['generation'])
        item=dict(generation=current['generation'])
        with patch.object(avisos,'now',return_value=current['scheduled_at']):
            self.assertEqual(alert(b)['state'],'due')
            self.assertTrue(post(a,'avisos/claim',item).json['claimed'])
            self.assertFalse(post(b,'avisos/claim',item).json['claimed'])
            self.assertTrue(post(b,'avisos/read',item).json['read'])
            self.assertEqual(alert(a)['state'],'read')
        self.assertEqual(post(a,'change',dict(action='complete',id=rid,revision=2,
                                      reason='Entregada',token='avisos-ensayo-3')).status_code,200)
        self.assertIsNone(alert(a))

    def test_custom_reminder_date_survives_edit_and_reopen(self):
        import avisos
        from datetime import datetime,timedelta
        a=self.auth(0)
        now=datetime.now(avisos.ZONE).replace(second=0,microsecond=0)
        due=(now+timedelta(days=3,hours=4)).isoformat(timespec='minutes')[:16]
        notice=(now+timedelta(days=1,minutes=37)).isoformat(timespec='minutes')[:16]
        settings=dict(action='new-activity',subject=get(a,'agenda').json['subjects'][0]['id'],
                      title='Entrega con fecha de aviso elegida',type='Trabajo',priority='Media',due=due,
                      alarm_enabled=True,reminder=notice,token='personalizado-crear')
        future=(now+timedelta(days=5)).isoformat(timespec='minutes')[:16]
        past=(now-timedelta(minutes=5)).isoformat(timespec='minutes')[:16]
        for bad in (future,past,''):
            self.assertEqual(post(a,'change',dict(settings,reminder=bad)).status_code,400)
        result=post(a,'change',settings)
        self.assertEqual(result.status_code,200,result.json)
        rid=result.json['id']
        def activity():return next(x for x in get(a,'agenda').json['activities'] if x['id']==rid)
        def alert():return next((x for x in get(a,'avisos').json['items'] if x['activity']==rid),None)
        self.assertEqual(activity()['reminder_local'],notice)
        self.assertEqual(alert()['scheduled_at'],avisos.instant(notice))
        generation=alert()['generation']
        edit=dict(settings,id=rid,action='edit-activity',revision=activity()['revision'],reason='Cambio de entrega',
                  token='personalizado-editar',due=future)
        self.assertEqual(post(a,'change',edit).status_code,200)
        self.assertEqual(activity()['reminder_local'],notice)
        self.assertEqual(alert()['generation'],generation)
        for action in ('complete','reopen'):
            response=post(a,'change',dict(action=action,id=rid,revision=activity()['revision'],
                                         reason='Comprobación de fecha',token='personalizado-'+action))
            self.assertEqual(response.status_code,200,response.json)
            if action=='complete':self.assertIsNone(alert())
        self.assertEqual(alert()['scheduled_at'],avisos.instant(notice))
        disabled=dict(edit,revision=activity()['revision'],token='personalizado-desactivar',alarm_enabled=False,reminder='')
        self.assertEqual(post(a,'change',disabled).status_code,200)
        self.assertIsNone(alert())

    def test_demo_rollback_and_production_guard(self):
        import renovar_demo
        import sqlite3
        from gestionar import create
        from unittest.mock import patch
        from tempfile import TemporaryDirectory
        with TemporaryDirectory() as temp:
            base=Path(temp)
            clone=base/'demo.sqlite3'
            with closing(db()) as source,closing(sqlite3.connect(clone)) as copy:
                source.backup(copy)
            with patch.dict(os.environ,{'AGENDA_ENV':'production','AGENDA_DB':str(clone)}):
                with self.assertRaises(SystemExit):renovar_demo.renew(clone,apply=True,backup=base/'copia',credentials=base/'txt',create=create)
                self.assertFalse((base/'copia').exists())
            def fail(*args):raise RuntimeError('Fallo simulado')
            with patch.dict(os.environ,{'AGENDA_ENV':'demo','AGENDA_DB':str(clone)}):
                with self.assertRaises(RuntimeError):
                    renovar_demo.renew(clone,apply=True,backup=base/'copia',credentials=base/'txt',create=fail)
            self.assertFalse((base/'txt').exists())
            with closing(sqlite3.connect(clone)) as c:
                self.assertEqual(c.execute("select count(*) from users where id in ('demo-1','demo-2','demo-3','demo-4')").fetchone()[0],4)
                self.assertFalse(c.execute('pragma foreign_key_check').fetchone())

    def test_demo_schedules_fill_missing_without_overwriting(self):
        from domain import connect
        from gestionar import create
        from renovar_demo import fill_existing_schedules, recognized, replace_students
        from unittest.mock import patch

        with tempfile.TemporaryDirectory() as temp:
            clone=Path(temp)/'demo.sqlite3'
            with closing(db()) as source,closing(connect(clone)) as copy:
                source.backup(copy)
                with copy:
                    replace_students(copy,recognized(copy),create)
                    owners=recognized(copy)
                    counts=dict(copy.execute('select owner,count(*) from slots group by owner'))
                    enrolled=dict(copy.execute('''select owner,count(*) from subjects
                        where owner like 'demo-alumno-%' group by owner'''))
                    self.assertEqual(len(owners),6)
                    self.assertEqual({owner:counts[owner] for owner in owners},enrolled)
                    first,second=copy.execute('select id from slots where owner=? order by id limit 2',(owners[0],)).fetchall()
                    copy.execute("update slots set day=2,start='08:45',finish='10:45' where id=?",first)
                    copy.execute('delete from slots where id=?',second)
            with patch.dict(os.environ,{'AGENDA_ENV':'demo','AGENDA_DB':str(clone)}):
                self.assertEqual(fill_existing_schedules(clone),1)
                self.assertEqual(fill_existing_schedules(clone),0)
            with closing(connect(clone)) as copy:
                self.assertEqual(tuple(copy.execute('select day,start,finish from slots where id=?',first).fetchone()),(2,'08:45','10:45'))
                self.assertFalse(copy.execute('''select 1 from slots a join slots b
                    on a.owner=b.owner and a.day=b.day and a.id<b.id
                    where a.start<b.finish and b.start<a.finish''').fetchone())
                self.assertFalse(copy.execute('pragma foreign_key_check').fetchone())

    def test_import(self):
        c=self.auth(0);blob=get(c,'backup').json
        self.assertEqual(post(c,'import',{'backup':blob,'preview':True}).json['count'],0)
        row=dict(blob['activities'][0],id='nuevo-ensayo');blob['activities']=[row,dict(row,id='invalido',subject='ausente')]
        self.assertGreaterEqual(post(c,'import',{'backup':blob}).status_code,400)
        self.assertFalse(any(a['id']=='nuevo-ensayo' for a in get(c,'agenda').json['activities']))
if __name__=='__main__':unittest.main()
