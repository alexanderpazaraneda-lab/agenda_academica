"""Persist and deliver a single notice per activity schedule."""
from datetime import datetime, timezone
from uuid import uuid4
from zoneinfo import ZoneInfo
import domain as d

ZONE = ZoneInfo('America/Santiago')
LEADS = (0, 1, 5, 10, 15, 30, 60, 1440)


def now():
    return int(datetime.now(timezone.utc).timestamp())


def instant(value, label='la actividad'):
    local = datetime.fromisoformat(d.datetime_value(value, label))
    utc = local.replace(tzinfo=ZONE, fold=1).astimezone(timezone.utc)
    if utc.astimezone(ZONE).replace(tzinfo=None) != local:
        raise d.DomainError('La hora no existe en Santiago por el cambio de hora.')
    return int(utc.timestamp())


def local_time(utc):
    return datetime.fromtimestamp(utc, ZONE).strftime('%Y-%m-%dT%H:%M')


def activity_options(c, rid, b):
    old = c.execute('select * from alarms where activity=?',(rid,)).fetchone()
    if 'alarm_enabled' not in b:
        if old and old['status'] not in ('cancelled','disabled'):
            return bool(old), old['lead_minutes']
        if b.get('reminder'):
            lead = (instant(b['due']) - instant(b['reminder'])) // 60
            if lead < 0:
                raise d.DomainError('El aviso debe ser anterior o igual a la entrega.')
            return True, lead
        return rid is None, 0
    enabled, lead = b['alarm_enabled'], b.get('lead_minutes',0)
    if type(enabled) is not bool:
        raise d.DomainError('Indica si quieres activar el aviso.')
    if enabled and 'reminder' in b:
        due=instant(b.get('due'),'entrega')
        scheduled=instant(b['reminder'],'aviso')
        if scheduled>due:
            raise d.DomainError('El aviso debe ser anterior o igual a la entrega.')
        return True,(due-scheduled)//60
    if type(lead) is not int or lead not in LEADS:
        raise d.DomainError('Elige una antelación de aviso disponible.')
    return enabled, lead


def sync(c, activity, recipient, enabled, lead=0, disable=False):
    if not enabled:
        c.execute("update alarms set status=? where activity=? and status<>'disabled'",('disabled' if disable else 'cancelled',activity))
        return
    due = c.execute('select due from activities where id=? and owner=?',(activity,recipient)).fetchone()['due']
    scheduled = instant(due)-lead*60
    change=c.execute("""insert into alarms values(?,?,?,?,'pending',?,null,null)
        on conflict(activity) do update set scheduled_at=excluded.scheduled_at,
        lead_minutes=excluded.lead_minutes,status='pending',generation=excluded.generation,notified_at=null,read_at=null
        where alarms.scheduled_at<>excluded.scheduled_at or alarms.status in ('cancelled','disabled')""",
        (activity,recipient,scheduled,lead,uuid4().hex))
    if not change.rowcount:
        c.execute('update alarms set lead_minutes=? where activity=? and lead_minutes<>?',(lead,activity,lead))


def migrate_existing(c):
    for row in c.execute("""select a.* from activities a left join trash t on t.id=a.id
                            where completed=0 and t.id is null""").fetchall():
        try:
            due=instant(row['due'])
            scheduled=instant(row['reminder']) if row['reminder'] else due
        except d.DomainError:
            continue
        if scheduled>=now() or row['reminder']:
            sync(c,row['id'],row['owner'],True,(due-scheduled)//60)


def inbox(c, recipient):
    epoch=now()
    return [dict(row, local_time=local_time(row['scheduled_at'])) for row in c.execute("""
        select n.activity,n.generation,n.scheduled_at,n.lead_minutes,n.notified_at,
               case when n.status='read' then 'read' when n.scheduled_at<=? then 'due' else 'scheduled' end state,
               a.title,a.type
        from alarms n join activities a on a.id=n.activity and a.owner=n.recipient
        where n.recipient=? and n.status not in ('cancelled','disabled')
        order by (n.status='read'),n.scheduled_at,n.activity limit 100""",(epoch,recipient))]


def acknowledge(c, recipient, operation, data):
    generation=data.get('generation')
    if not isinstance(generation,str) or len(generation)!=32:
        raise d.DomainError('Selecciona un aviso válido.')
    epoch=now()
    if operation=='claim':
        changed=c.execute("""update alarms set notified_at=? where generation=? and recipient=?
            and status='pending' and notified_at is null and scheduled_at<=?""",(epoch,generation,recipient,epoch)).rowcount
        return {'claimed':bool(changed)}
    changed=c.execute("""update alarms set status='read',read_at=? where generation=? and recipient=?
        and status='pending' and scheduled_at<=?""",(epoch,generation,recipient,epoch)).rowcount
    return {'read':bool(changed)}
