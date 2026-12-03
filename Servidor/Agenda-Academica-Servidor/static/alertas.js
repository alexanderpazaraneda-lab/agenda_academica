const reminders={sessionId:null,since:0,items:[],delivered:new Set(),nextPoll:0,polling:false};
let alertAudio;
document.addEventListener('click',()=>{
 try{
   if(!alertAudio)alertAudio=new AudioContext();
   if(alertAudio.state==='suspended')alertAudio.resume().catch(()=>{});
 }catch{}
},{once:true});
function syncReminders(snapshot){
 const user=session?.user;
 if(user?.role!=='estudiante'||user.id!==owner)return;
 reminders.items=snapshot.activities.filter(activity=>!activity.completed);
 reminders.nextPoll=Date.now()+15000;
}
function presentReminder(activity){
 const card=document.createElement('aside');
 card.className='activity-notice';
 card.setAttribute('role','alert');
 const label=document.createElement('span');
 const time=(activity.reminder||activity.due).slice(11);
 label.textContent=activity.type+' · '+activity.title+' · '+time;
 const dismiss=document.createElement('button');
 dismiss.type='button';dismiss.textContent='Cerrar';dismiss.onclick=()=>card.remove();
 card.append(label,dismiss);document.body.append(card);
 setTimeout(()=>card.remove(),9000);
 if(alertAudio?.state==='running'){
   const tone=alertAudio.createOscillator(), volume=alertAudio.createGain(), now=alertAudio.currentTime;
   tone.frequency.value=660;volume.gain.setValueAtTime(.13,now);volume.gain.exponentialRampToValueAtTime(.001,now+.28);
   tone.connect(volume).connect(alertAudio.destination);tone.start();tone.stop(now+.3);
 }
}
function beginReminders(){
 const identity=session?.user;
 if(identity?.role!=='estudiante'||identity.id!==owner)return;
 if(reminders.sessionId===identity.id)return;
 reminders.sessionId=identity.id;reminders.since=Date.now();
 reminders.items=[];reminders.delivered.clear();
}
function endReminders(){
 reminders.sessionId=null;reminders.items=[];reminders.delivered.clear();
 document.querySelectorAll('.activity-notice').forEach(item=>item.remove());
}
setInterval(async ()=>{
 const identity=session?.user;
 if(!identity||identity.id!==reminders.sessionId||identity.id!==owner)return;
 const now=Date.now();
 for(const activity of reminders.items){
   const time=Date.parse(activity.alert_at), key=activity.id+'/'+time;
   if(!Number.isFinite(time)||time<reminders.since||time>now||reminders.delivered.has(key))continue;
   reminders.delivered.add(key);
   if(now-time<=300000)presentReminder(activity);
 }
 if(reminders.polling||now<reminders.nextPoll)return;
 reminders.polling=true;reminders.nextPoll=now+15000;
 try{
   const snapshot=await api('agenda?owner='+encodeURIComponent(identity.id));
   if(session?.user===identity)syncReminders(snapshot);
 }catch{}finally{reminders.polling=false;}
},1000);
