const alarmState={identity:null,items:[],busy:false};
let alertAudio;
function ringEnabled(){return localStorage.getItem('agendaSound')==='on'}
async function toggleAlarmSound(){
  if(ringEnabled()){
    localStorage.removeItem('agendaSound');
  }else{
    try{
      alertAudio ||= new AudioContext();
      await alertAudio.resume();
      localStorage.setItem('agendaSound','on');
    }catch{localStorage.removeItem('agendaSound')}
  }
  if(page==='avisos')render();
}
async function unlockAlarmSound(){
  if(!ringEnabled())return;
  try{alertAudio ||= new AudioContext();await alertAudio.resume()}catch{}
}
function beginReminders(){alarmState.identity=session?.user}
function endReminders(){
  alarmState.identity=null;alarmState.items=[];
  document.querySelectorAll('.activity-notice').forEach(n=>n.remove());
}
function alertTone(){
  if(!ringEnabled()||alertAudio?.state!=='running')return;
  const tone=alertAudio.createOscillator(), level=alertAudio.createGain(), time=alertAudio.currentTime;
  tone.frequency.value=660;level.gain.setValueAtTime(.09,time);level.gain.exponentialRampToValueAtTime(.001,time+.24);
  tone.connect(level).connect(alertAudio.destination);tone.start();tone.stop(time+.25);
}
function alarmLabel(item){return ({scheduled:'Programado',due:'Vencido · pendiente de lectura',read:'Leído'})[item.state]}
function formatAlarm(time){return time.replace('T',' · ')}
function alarmRow(item){
  return `<div class="row"><div><b>${esc(item.title)}</b><br><small>${formatAlarm(item.local_time)} · ${alarmLabel(item)}</small></div><div class="bar">${btn('Abrir actividad','item:'+item.activity)}${item.state==='due'?btn('Marcar como leído','readalarm:'+item.generation):''}</div></div>`;
}
function updateAlarmPanel(host,items,empty){
  if(!host)return;
  const signature=JSON.stringify(items.map(item=>[item.activity,item.generation,item.local_time,item.state,item.title]));
  if(host.dataset.snapshot===signature)return;
  const active=document.activeElement?.dataset?.act;
  host.innerHTML=items.length?items.map(alarmRow).join(''):empty;
  host.dataset.snapshot=signature;
  if(active && !document.activeElement?.dataset?.act){
    [...host.querySelectorAll('[data-act]')].find(element=>element.dataset.act===active)?.focus({preventScroll:true});
  }
}
function renderAlarmInbox(){
  updateAlarmPanel(app.querySelector('#alarmItems'),alarmState.items,'<p>Sin avisos.</p>');
  const next=alarmState.items.find(item=>item.state==='due'||item.state==='scheduled');
  updateAlarmPanel(app.querySelector('#nextAlarm'),next?[next]:[],'<p>Sin avisos pendientes.</p>');
}
function showAlarm(item){
  const toast=document.createElement('section');
  toast.className='activity-notice';toast.setAttribute('role','alert');
  toast.innerHTML=`<div><strong>${esc(item.title)}</strong><br><small>${formatAlarm(item.local_time)}</small></div><div>${btn('Abrir actividad','item:'+item.activity)} ${btn('Marcar como leído','readalarm:'+item.generation)}</div>`;
  const dismiss=document.createElement('button');dismiss.type='button';dismiss.textContent='Cerrar aviso';dismiss.onclick=()=>toast.remove();
  toast.append(dismiss);document.body.append(toast);alertTone();
}
async function refreshAlarms(){
  const identity=alarmState.identity;
  if(!identity||identity.id!==owner||identity.role!=='estudiante'||alarmState.busy)return;
  alarmState.busy=true;
  try{
    const result=await api('avisos');
    if(alarmState.identity!==identity)return;
    alarmState.items=result.items;renderAlarmInbox();
    const due=result.items.find(item=>item.state==='due'&&!item.notified_at);
    if(due){
      const result=await api('avisos/claim',{generation:due.generation});
      if(alarmState.identity===identity&&result.claimed)showAlarm(due);
    }
  }catch(error){
    if(alarmState.identity===identity){
      const target=app.querySelector('#alarmItems,#nextAlarm');
      if(target&&!target.dataset.snapshot)target.textContent='No se pudieron consultar los avisos. Se reintentará automáticamente.';
    }
  }finally{alarmState.busy=false;}
}
setInterval(refreshAlarms,2500);
