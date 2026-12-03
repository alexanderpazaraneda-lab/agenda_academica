import json,re,hashlib
from datetime import datetime,timezone
from zoneinfo import ZoneInfo
from flask import Response
import domain as d
import avisos

def extra(c,op,post,owner,u,b):
    if op=='slot' and post:
        d.known_record(c,'subjects',owner,b.get('subject'))
        day=b.get('day');start=b.get('start');finish=b.get('finish')
        if str(day) not in '1 2 3 4 5 6 7'.split() or not all(isinstance(x,str) and re.fullmatch('(?:[01][0-9]|2[0-3]):[0-5][0-9]',x) for x in (start,finish)):raise d.DomainError('Revisa el día y las horas.')
        if finish<=start:raise d.DomainError('La fecha de término debe ser posterior al inicio.')
        args=(b['subject'],int(day),start,finish,owner)
        if b.get('id'):
            if not c.execute('update slots set subject=?,day=?,start=?,finish=?,revision=revision+1 where owner=? and id=? and revision=?',args+(b['id'],b.get('revision'))).rowcount:raise d.DomainError('Este horario cambió desde que lo abriste.',409)
        else:c.execute('insert into slots(subject,day,start,finish,owner) values(?,?,?,?,?)',args)
        return {'ok':True}
    if op in ('backup','ics') and not post:
        items=[dict(x) for x in c.execute('select a.* from activities a left join trash t on t.id=a.id where a.owner=? and t.id is null order by a.due',(owner,))]
        if op=='backup':
            if owner!=u['id']:
                for item in items:item['reminder']=''
            payload={'format':'agenda-actividades-v2','owner':owner,'activities':items}
            return Response(json.dumps(payload,ensure_ascii=False),mimetype='application/json',headers={'Content-Disposition':'attachment; filename=actividades.json'})
        lines=['BEGIN:VCALENDAR','VERSION:2.0','PRODID:-//Agenda Academica Chile//ES']
        for item in items:
            date=datetime.fromisoformat(item['due']).replace(tzinfo=ZoneInfo('America/Santiago')).astimezone(timezone.utc).strftime('%Y%m%dT%H%M%SZ')
            title=item['title'].replace('\\','\\\\').replace('\r','').replace('\n','\\n').replace(',','\\,').replace(';','\\;')
            lines+=['BEGIN:VEVENT','UID:'+item['id']+'@agenda.invalid','DTSTAMP:'+datetime.now(timezone.utc).strftime('%Y%m%dT%H%M%SZ'),'DTSTART:'+date,'SUMMARY:'+title,'END:VEVENT']
        return Response('\r\n'.join(lines+['END:VCALENDAR','']),mimetype='text/calendar',headers={'Content-Disposition':'attachment; filename=agenda.ics'})
    if op=='import' and post:
        blob=b.get('backup')
        if not isinstance(blob,dict) or blob.get('format')!='agenda-actividades-v2' or blob.get('owner')!=owner:raise d.DomainError('Respaldo incompatible con esta agenda.')
        items=blob.get('activities')
        if not isinstance(items,list) or len(items)>1000:raise d.DomainError('El respaldo debe contener hasta 1.000 actividades.')
        ids=set();new=[]
        for row in items:
            if not isinstance(row,dict) or row.get('owner')!=owner or not isinstance(row.get('id'),str) or not re.fullmatch('[A-Za-z0-9_-]{1,64}',row['id']) or row['id'] in ids:raise d.DomainError('Identificador duplicado o incompatible.')
            ids.add(row['id']); d.activity_values(c,owner,row)
            if row.get('completed') not in (0,1):raise d.DomainError('Estado inválido.')
            old=c.execute('select owner from activities where id=?',(row['id'],)).fetchone()
            if old and old['owner']!=owner:raise d.DomainError('Respaldo incompatible.')
            if not old:new.append(row)
        if not b.get('preview'):
            for row in new:
                values=d.activity_values(c,owner,row)
                c.execute('insert into activities(id,owner,subject,title,type,priority,due,description,reminder,completed) values(?,?,?,?,?,?,?,?,?,?)',(row['id'],owner,*values,row['completed']))
                if row.get('reminder') and not row['completed']:
                    lead=(avisos.instant(row['due'])-avisos.instant(row['reminder']))//60
                    if lead>=0:avisos.sync(c,row['id'],owner,True,lead)
                c.execute("insert into events(activity,actor,action,reason) values(?,?,'import','Restauración confirmada')",(row['id'],u['id']))
        return {'count':len(new)}
    raise d.DomainError('Operación no disponible.',404)
