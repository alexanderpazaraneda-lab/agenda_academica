const app=document.querySelector('main'), nav=document.querySelector('nav'), dialog=document.querySelector('dialog'), form=document.querySelector('#editor');
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const btn=(t,id,cls='')=>`<button type="button" class="${cls}" data-act="${esc(id)}">${esc(t)}</button>`;
const navButton=(label,id,active=false)=>btn(label,id).replace('<button',
 `<button aria-label="${esc(label)}"${active?' aria-current="page"':''}`);
const pages={hoy:'Hoy',calendario:'Calendario',actividades:'Actividades',horario:'Horario',plan:'Mi malla',avisos:'Avisos'};
const siteRoot=document.querySelector('meta[name=entre-root]').content;
const siteLink=path=>siteRoot+path;
const routePage=()=>location.pathname.slice(siteRoot.length)||'hoy';
let page=routePage(),session,owner,data,plan,term='',filter='',month=0,calendarDay='',editing,requestKey;
const current=()=>new Intl.DateTimeFormat('sv-SE',{timeZone:'America/Santiago',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).format(new Date()).replace(' ','T');
const today=()=>current().slice(0,10), weekday=()=>new Date(today()+'T12:00:00').getDay()||7;
const names=['','Lunes','Martes','Miércoles','Jueves','Viernes','Sábado','Domingo'];
const institutionLabel=value=>value||'';
const sub=id=>data.subjects.find(s=>s.id===id)?.name||'Pendiente de vinculación';
async function api(path,body){
 const identity=session;
 let response;
 try{
   response=await fetch(siteLink('api/'+path),body===undefined?{}:{method:'POST',headers:{'Content-Type':'application/json','X-Agenda-Request':'agenda'},body:JSON.stringify(body)});
 }catch{
   throw new Error('No se pudo conectar con el servidor. Inténtalo de nuevo.');
 }
 const result=await response.json().catch(()=>({}));
 if(!response.ok){
   if(response.status===401&&path!=='login'&&identity&&session===identity){
     session=null;dialog.close();history.replaceState(null,'',siteLink('login'));
     login('Tu sesión terminó. Ingresa nuevamente.');
   }
   throw Object.assign(new Error(result.error||'El servidor no pudo completar la solicitud.'),{info:result,status:response.status});
 }
 return result;
}
const act=(b)=>api('change',{owner,...b});
function login(message='',focus=false){
 endReminders();owner=null;data=null;plan=null;editing=null;
 Object.assign(studentFilters,{q:'',career:'',status:'',page:1});
 entry(location.pathname===siteLink('registro'),message,focus);
}
async function boot(signingIn=false){
 session=await api('session');
 owner=session.agendas[0]?.id;
 if(signingIn){page='hoy';term='';filter='';month=0;calendarDay=''}
 beginReminders();
 await refresh(signingIn);
}
async function refresh(signingIn=false){
 if(owner){
   data=await api('agenda?owner='+encodeURIComponent(owner));
   plan=await api('plan?owner='+encodeURIComponent(owner));

 }
 if(signingIn && session.user.perfil==='Estudiante' && !plan?.plan?.length)page='plan';
 render();
 refreshAlarms();
}
function rows(list){return list.map(a=>`<div class="row"><div><b>${esc(a.title)}</b><br><small>${esc(sub(a.subject))} · ${esc(a.due.replace('T',' '))} · ${esc(a.priority)}${a.completed?' · Cerrada':''}</small></div>${btn('Ver detalle','item:'+a.id)}</div>`).join('')||'<p class="muted">Sin actividades.</p>'}
function classes(slots){return slots.map(s=>`<p>${names[s.day]} · <b>${esc(s.start)}–${esc(s.finish)}</b> · ${esc(s.name)} ${data.write?btn('Editar','slot:'+s.id):''}</p>`).join('')||'<p>Sin clases registradas.</p>'}
function calendar(){
 const now=new Date(today()+'T12:00:00');
 const d=new Date(now.getFullYear(),now.getMonth()+month,1,12);
 const year=d.getFullYear(),m=d.getMonth();
 const prefix=year+'-'+String(m+1).padStart(2,'0')+'-';
 const selected=calendarDay.startsWith(prefix)?calendarDay:month===0?today():prefix+'01';
 let cells='<span></span>'.repeat((d.getDay()+6)%7),details='';
 const daysInMonth=new Date(year,m+1,0).getDate();
 for(let i=1;i<=daysInMonth;i++){
   const key=prefix+String(i).padStart(2,'0');
   const date=new Date(year,m,i,12);
   const lessons=data.slots.filter(s=>s.day===(date.getDay()||7)).sort((a,b)=>a.start.localeCompare(b.start));
   const events=data.activities.filter(a=>a.due.startsWith(key)).sort((a,b)=>a.due.localeCompare(b.due));
   const label=date.toLocaleDateString('es-CL',{dateStyle:'long'});
   const classLabel=lessons.length?lessons.length+(lessons.length===1?' clase':' clases'):'';
   cells+=`<button type="button" class="calendar-day${lessons.length?' with-classes':''}" data-act="day:${key}"
     aria-pressed="${key===selected}" aria-label="${esc(label)} · ${lessons.length} clases · ${events.length} actividades">
     <span class="calendar-date"><b>${i}</b>${events.length?'<span class="calendar-flag" aria-hidden="true">⚑</span>':''}</span>
     ${classLabel?`<small>${classLabel}</small>`:''}</button>`;
   if(key===selected){
     details=`<h3>${esc(date.toLocaleDateString('es-CL',{weekday:'long',day:'numeric',month:'long'}))}</h3>
       ${lessons.length?'<h4>Clases</h4><ul class="calendar-lessons">'+lessons.map(s=>`<li><b>${esc(s.start)}–${esc(s.finish)}</b> · ${esc(s.name)}</li>`).join('')+'</ul>':''}
       ${events.length?'<h4>Actividades</h4>'+rows(events):''}
       ${lessons.length||events.length?'':'<p>Sin clases ni actividades.</p>'}`;
   }
 }
 return `<div class="bar">${btn('Anterior','prev')}<h2>${d.toLocaleDateString('es-CL',{month:'long',year:'numeric'})}</h2>${btn('Hoy','calendarToday')}${btn('Siguiente','next')}</div>
   <div class="month">${['Lu','Ma','Mi','Ju','Vi','Sá','Do'].map(t=>'<b>'+t+'</b>').join('')}${cells}</div>
   <section class="calendar-details" aria-live="polite">${details}</section>`;
}
function render(){
 document.body.classList.remove('guest');
 const admin=session.user.role==='catalogo';
 if(session.user.system_admin)page='administracion';
 else if(admin)page='catalogo';
 else if(!Object.hasOwn(pages,page)||(page==='avisos'&&session.user.role!=='estudiante'))page='hoy';
 if(location.pathname!==siteLink(page))history.replaceState(null,'',siteLink(page));
 document.querySelector('#section').textContent=page==='administracion'?'Administración':page==='catalogo'?'Catálogo':pages[page];
 nav.innerHTML=(admin?(session.user.system_admin?navButton('Alumnos','nav:administracion',true):navButton('Revisiones','nav:catalogo',true)):
   Object.entries(pages).filter(([k])=>k!=='avisos'||session.user.role==='estudiante').map(([k,v])=>navButton(v,'nav:'+k,k===page)).join(''))+navButton('Salir','salir');
 document.querySelector('#nombre').textContent=session.user.name;document.querySelector('#perfil').textContent=session.user.perfil;
 if(session.user.system_admin && page==='administracion'){app.innerHTML='<h1>Alumnos</h1><p id="error" role="alert"></p>';adminStudents().catch(showError);return}
 if(admin){app.innerHTML='<h1>Solicitudes de malla</h1><section id="sol" class="card"></section>';api('reviews').then(rs=>{const el=document.querySelector('#sol');if(el)el.innerHTML=rs.length?rs.map(r=>'<div class="row"><span>'+esc(institutionLabel(r.institution))+' · '+esc(r.career)+'</span>'+(r.resolution?esc(r.resolution):btn('Registrar revisión','resolve:'+r.id))+'</div>').join(''):'Sin solicitudes de revisión.'}).catch(showError);return}
 if(!owner){app.textContent='Sin agendas asignadas.';return}
 let body='';
 if(page==='hoy'){
   const pending=data.activities.filter(a=>!a.completed).sort((a,b)=>a.due.localeCompare(b.due));
   const late=pending.filter(a=>a.due<current());
   body='<section class="card"><h2>Clases de hoy</h2>'+classes(data.slots.filter(s=>s.day===weekday()))+'</section><section class="card"><h2>'+(session.user.perfil==='Docente'?'Próximas actividades':'Próximas entregas')+'</h2>'+rows(pending.filter(a=>a.due>=current()).slice(0,6))+'</section>';
   if(late.length)body+='<section class="card"><h2>Pendientes de días anteriores</h2>'+rows(late)+'</section>';
 }
 if(page==='actividades'){body=`<div class="bar"><label>Buscar<input id="q" value="${esc(term)}"></label><label>Estado<select id="filter"><option value="">Todas</option><option value="pending">Pendientes</option><option value="closed">Cerradas</option><option value="trash">Papelera</option></select></label></div><div id="list"></div><div class="bar"><a href="${siteLink('api/ics')}?owner=${encodeURIComponent(owner)}">Exportar ICS</a><a href="${siteLink('api/backup')}?owner=${encodeURIComponent(owner)}">Respaldo JSON</a>${data.write?btn('Importar respaldo','import'):''}</div>`}
 if(page==='horario')body=classes(data.slots)+(data.write?(data.subjects.length?btn('Agregar clase','slot:0'):btn('Elegir mis ramos','nav:plan')):'');
 if(page==='calendario')body=calendar();
 if(page==='avisos')body=`<div class="bar">${btn(ringEnabled()?'Desactivar sonido':'Activar sonido','alarmSound')}</div>
     <p>Con el navegador cerrado, los avisos quedan pendientes y aparecen al volver. En Windows puedes dejar EntreRamos en el área de notificaciones.</p>
     <div id="alarmItems" aria-live="polite">Cargando avisos…</div>`;
 if(page==='plan'){
   const selected=plan.plan[0];
   const enrolled=new Set(plan.enrolled.map(item=>item.course));
   const semesters=[...new Set(plan.courses.map(c=>c.term))];
   const curriculum=semesters.map(term=>{
     const courses=plan.courses.filter(c=>c.term===term);
     return `<details><summary>Semestre ${term} · ${courses.length} ramos</summary><ul>${courses.map(c=>
       '<li>'+esc(c.name)+(enrolled.has(c.id)?' <small>· En mi agenda</small>':'')+'</li>').join('')}</ul></details>`;
   }).join('');

   body=`<h2>${esc(selected?.name||'Elige tu carrera')}</h2>
     ${selected?`<p>${esc(selected.institution)} · ${esc(selected.version)}${plan.semester?' · Semestre '+plan.semester:''}</p><p><a href="${esc(selected.source)}" target="_blank" rel="noopener">Fuente oficial</a></p>`:''}
     ${data.write?btn(selected?'Cambiar carrera o cargar malla':'Elegir carrera','chooseplan','primary'):''}
     ${curriculum}
     ${selected&&!plan.courses.length?'<p>Los ramos de esta malla están pendientes de carga.</p>':''}
     ${data.subjects.length?`<details><summary>Todos mis ramos (${data.subjects.length})</summary><ul>${data.subjects.map(x=>'<li>'+esc(x.name)+'</li>').join('')}</ul></details>`:''}
     <details><summary>Explorar carreras y sedes</summary><label>Buscar en el directorio de admisión<input id="catalogq"></label>${btn('Ver todas las carreras','catalog')}<section id="directory"></section><h2>Ofertas por sede · SIES 2026</h2><label>Buscar carrera o sede<input id="offerq"></label>${btn('Buscar ofertas','offers')}<div id="offers"></div></details>`;
 }

 if(page==='hoy'&&session.user.role==='estudiante')body+='<section class="card"><h2>Próximo aviso</h2><div id="nextAlarm">Cargando avisos…</div></section>';
 const context=session.user.role==='consulta'?'<label>Agenda del estudiante'+options('assigned',session.agendas.map(a=>[a.id,a.name]),owner)+'</label>':'';
 app.innerHTML=`<div class="pagehead"><div>${page==='hoy'?'<p class="dateline">'+new Intl.DateTimeFormat('es-CL',{timeZone:'America/Santiago',weekday:'long',day:'numeric',month:'long'}).format(new Date())+'</p>':''}<h1>${pages[page]}</h1></div>${data.write&&['actividades','hoy'].includes(page)?(plan.activity_subjects.length?btn('Nueva actividad','new','primary'):btn('Elegir mis ramos','nav:plan','primary')):''}</div>${context}<section class="${page==='hoy'?'daygrid':'card'}">${body}</section><p role="alert" id="error"></p>`;
 renderAlarmInbox();
 const assigned=app.querySelector('[name=assigned]');if(assigned)assigned.onchange=async()=>{owner=assigned.value;try{await refresh()}catch(x){showError(x)}};
 if(page==='actividades'){const q=document.querySelector('#q'),f=document.querySelector('#filter');f.value=filter;const update=()=>{term=q.value;filter=f.value;document.querySelector('#list').innerHTML=rows((filter==='trash'?data.trash:data.activities).filter(a=>a.title.toLocaleLowerCase().includes(term.toLocaleLowerCase())&&(filter==='closed'?a.completed:filter==='pending'?!a.completed:true)))};q.oninput=f.onchange=update;update()}
}
async function choosePlan(){
 const plans=await api('planes'), currentPlan=plan.plan[0];
 popup(`<h2>Elegir carrera</h2><label>Institución<select name="institution"></select></label>
   <label>Carrera<select name="career"></select></label>
   <label id="versionLabel" hidden>Malla<select name="plan"></select></label>
   <p id="curriculumStatus" role="status"></p><button class="primary">Guardar carrera y ramos</button>`);
 form.dataset.op='perfil';
 const {institution,career,plan:version}=form.elements;
 const status=form.querySelector('#curriculumStatus'), submit=form.querySelector('.primary');
 const fill=(select,entries)=>select.replaceChildren(...entries.map(([value,label])=>new Option(label,value)));
 const unique=values=>[...new Set(values)].map(value=>[value,value]);
 let request=0;
 async function preview(){
   const sequence=++request;
   submit.disabled=true;
   status.textContent='Cargando malla…';
   try{
     const result=await api('malla?plan='+encodeURIComponent(version.value));
     if(sequence!==request||!status.isConnected)return;
     status.textContent=result.courses.length
       ?'Se agregarán los '+result.courses.length+' ramos disponibles de esta malla.'
       :'Malla pendiente. Puedes guardar la carrera.';
     submit.disabled=false;
   }catch(error){if(sequence===request&&status.isConnected)showError(error)}
 }
 function loadVersions(){
   const entries=plans.filter(p=>p.institution===institution.value&&p.name===career.value);
   const published=entries.filter(p=>p.has_courses);
   const choices=published.length?published:entries.slice(0,1);
   fill(version,choices.map(p=>[p.id,p.version]));
   form.querySelector('#versionLabel').hidden=choices.length<2;
   if(choices.some(p=>p.id===currentPlan?.id))version.value=currentPlan.id;
   return preview();
 }
 function loadCareers(preselect=false){
   fill(career,unique(plans.filter(p=>p.institution===institution.value).map(p=>p.name)));
   if(preselect&&currentPlan)career.value=currentPlan.name;
   return loadVersions();
 }
 fill(institution,unique(plans.map(p=>p.institution)));
 if(currentPlan)institution.value=currentPlan.institution;
 institution.onchange=()=>loadCareers();
 career.onchange=loadVersions;
 version.onchange=preview;
 await loadCareers(true);
}
let returnFocus;
function popup(html){if(!dialog.open)returnFocus=document.activeElement;form.innerHTML=html+'<p role="alert"></p>'+btn('Volver','back');if(!dialog.open)dialog.showModal()}
dialog.addEventListener('close',()=>{if(returnFocus?.isConnected)returnFocus.focus()});
function field(label,key,value='',type='text'){return `<label>${label}<input name="${key}" type="${type}" value="${esc(value)}" required></label>`}
function options(key,entries,selected){return `<select name="${key}" required>${entries.map(([v,t])=>`<option value="${esc(v)}" ${v===selected?'selected':''}>${esc(t)}</option>`).join('')}</select>`}
function detail(a){editing={...a};const h=data.history.filter(e=>e.recordId===a.id);popup(`<h2>${esc(a.title)}</h2><p>${esc(sub(a.subject))} · ${esc(a.due)} · ${esc(a.priority)}</p><p>${esc(a.description)}</p>${data.write?(a.deleted?btn('Restaurar','transition:restore'):(a.completed?'':btn('Editar','edit'))+btn(a.completed?'Reabrir':'Cerrar','transition:'+(a.completed?'reopen':'complete'))+btn('A la papelera','transition:trash')):''}<h3>Historial</h3>${h.map(e=>`<p>${esc(e.at)} · ${esc(e.byName)} · ${esc(e.action)}<br>${esc(e.reason)}</p>`).join('')}`)}
function editor(a={}){
 const choices=plan.activity_subjects.map(option=>[
   option.subject?'subject:'+option.subject:'course:'+option.course,
   option.name+(option.term?' · Semestre '+option.term:'')
 ]);
 const chosen='subject:'+a.subject;
 if(a.subject&&!choices.some(([value])=>value===chosen))choices.unshift([chosen,sub(a.subject)]);
 if(!choices.length){page='plan';render();return}
 if(!a.id)choices.unshift(['','Selecciona un ramo']);
 const savedReminder=a.reminder_local||a.reminder;
 editing={...a};requestKey=crypto.randomUUID();
 popup(`<h2>${a.id?'Editar actividad':'Nueva actividad'}</h2>
   ${field('Título','title',a.title)}<label>Asignatura${options('activitySubject',choices,chosen)}</label>
   <label>Tipo${options('type',['Prueba','Control','Trabajo','Presentación','Proyecto','Otra'].map(x=>[x,x]),a.type)}</label>
   <label>Prioridad${options('priority',['Media','Alta','Baja'].map(x=>[x,x]),a.priority)}</label>
   ${field('Fecha y hora de entrega (Santiago)','due',a.due,'datetime-local')}
   <label>Descripción<textarea name="description">${esc(a.description)}</textarea></label>
   <div class="alarm-fields">
     <label class="coursecheck"><input type="checkbox" name="alarmEnabled" ${!a.id||a.alarm_enabled?'checked':''}> Activar aviso</label>
     <div id="reminderField">${field('Fecha y hora del aviso (Santiago)','reminder',a.alarm_enabled?savedReminder||a.due:a.due,'datetime-local')}</div>
   </div>${a.id?field('Motivo','reason'):''}<button class="primary">Guardar</button>`);
 form.dataset.op='edit';
 const {due,reminder,alarmEnabled}=form.elements;
 let followDue=!a.alarm_enabled||!savedReminder;
 const update=()=>{
   reminder.disabled=!alarmEnabled.checked;
   form.querySelector('#reminderField').hidden=reminder.disabled;
   reminder.max=due.value;
   reminder.setCustomValidity(!reminder.disabled&&due.value&&reminder.value>due.value?
     'El aviso debe ser anterior o igual a la entrega.':'');
 };
 due.oninput=()=>{if(followDue)reminder.value=due.value;update()};
 reminder.oninput=()=>{followDue=false;update()};
 alarmEnabled.onchange=update;
 update();
}
function showError(x){const el=dialog.open?form.querySelector('[role=alert]'):document.querySelector('#error');if(el)el.textContent=x.message;else if(!session)login()}
let pendingSlot, preview;
document.addEventListener('click',async e=>{const key=e.target.closest('[data-act]')?.dataset.act;if(!key)return;const [op,id]=key.split(':');try{
 if(op==='nav'){page=id;history.pushState(null,'',siteLink(page));render()}
 else if(op==='back')dialog.close();
 else if(op==='salir'){await api('logout',{});session=null;history.replaceState(null,'',siteLink('login'));login()}
 else if(op==='item'){
   e.target.closest('.activity-notice')?.remove();
   if(!data.activities.some(a=>a.id===id))await refresh();
   const activity=[...data.activities,...data.trash].find(a=>a.id===id);
   if(activity)detail(activity);
 }
 else if(op==='alarmSound')await toggleAlarmSound();
 else if(op==='readalarm'){await api('avisos/read',{generation:id});e.target.closest('.activity-notice')?.remove();await refreshAlarms()}
 else if(op==='new'||op==='edit')editor(op==='new'?{}:editing);
 else if(op==='prev'||op==='next'){month+=op==='next'?1:-1;render()}
 else if(op==='calendarToday'){month=0;calendarDay='';render()}
 else if(op==='day'){calendarDay=id;render();app.querySelector('.calendar-day[aria-pressed=true]')?.focus({preventScroll:true})}
 else if(op==='transition'){requestKey=crypto.randomUUID();popup('<h2>Confirmar cambio</h2>'+field('Motivo','reason')+'<button>Confirmar</button>');form.dataset.op=id}
 else if(op==='catalog'){const items=await api('carreras?q='+encodeURIComponent(document.querySelector('#catalogq').value));document.querySelector('#directory').innerHTML=items.map(c=>`<div class="row"><div><b>${esc(c.name)}</b><br><small>${esc(c.labels.join(' · '))}</small></div><div><a href="${esc(c.url)}" target="_blank" rel="noopener">Ficha oficial</a> ${c.mallas.map((m,i)=>`<a href="${esc(m)}" target="_blank" rel="noopener">Malla ${i+1}</a>`).join(' · ')}</div></div>`).join('')||'Sin resultados.'}
 else if(op==='offers'){const offset=Number(id)||0;const rs=await api('ofertas?q='+encodeURIComponent(document.querySelector('#offerq').value)+'&offset='+offset);document.querySelector('#offers').innerHTML=rs.map(r=>`<div class="row"><div>${esc(r.career)} · ${esc(institutionLabel(r.institution))}<br><small>${esc(r.campus)} · ${esc(r.shift)} · ${esc(r.mode)}<br>Todavía no tenemos una malla verificada para esta oferta.</small></div>${btn('Solicitar revisión','review:'+r.id)}</div>`).join('')||'Sin resultados.';document.querySelector('#offers').insertAdjacentHTML('beforeend',(offset?btn('Anterior','offers:'+Math.max(0,offset-50)):'')+(rs.length===50?btn('Siguiente','offers:'+(offset+50)):''))}
 else if(op==='resolve'){const decision=prompt('Indica el resultado de la revisión');if(decision){await api('resolve',{id:Number(id),decision});render()}}
 else if(op==='review'){await api('review',{offer:id});e.target.textContent='Solicitud registrada'}
 else if(op==='chooseplan')await choosePlan();
 else if(op==='slot'){pendingSlot=data.slots.find(s=>s.id===Number(id))||{};popup('<h2>Clase</h2><label>Ramo'+options('subject',data.subjects.map(s=>[s.id,s.name]),pendingSlot.subject)+'</label><label>Día'+options('day',names.slice(1).map((n,i)=>[i+1,n]),pendingSlot.day)+'</label>'+field('Inicio','start',pendingSlot.start,'time')+field('Término','finish',pendingSlot.finish,'time')+'<button>Guardar clase</button>');form.dataset.op='slot'}
 else if(op==='import'){popup('<h2>Importar actividades</h2><label>Respaldo de tu agenda<input type="file" accept=".json" name="file" required></label><button>Vista previa</button>');form.dataset.op='preview'}
}catch(x){showError(x)}});
form.onsubmit=async e=>{e.preventDefault();const submit=e.submitter;if(!submit||submit.disabled)return;submit.disabled=true;const values=Object.fromEntries(new FormData(form)),op=form.dataset.op;try{
 if(op==='accessChange'){
   await api('alumno',{...studentAccess,reason:form.querySelector('#accessReason').value});
   dialog.close();await openStudent(studentAccess.target);return;
 }
 if(op==='perfil'){
   await api('perfil',{owner,institution:values.institution,career:values.career,plan:values.plan,load_all:true});
 }
 else if(op==='slot')await api('slot',{owner,id:pendingSlot.id,revision:pendingSlot.revision,...values});
 else if(op==='preview'){preview=JSON.parse(await values.file.text());const r=await api('import',{owner,preview:true,backup:preview});popup('<h2>Confirmar importación</h2><p>'+r.count+' actividades nuevas. <a href="'+siteLink('api/backup')+'?owner='+encodeURIComponent(owner)+'">Descargar respaldo actual</a></p><button>Importar</button>');form.dataset.op='import';return}
 else if(op==='import')await api('import',{owner,backup:preview});
 else {
   if(op==='edit'){
     const [kind,...id]=values.activitySubject.split(':');
     delete values.activitySubject;
     values.alarm_enabled=!!form.elements.alarmEnabled.checked;
     values.reminder=values.alarm_enabled?values.reminder:'';
     delete values.alarmEnabled;
     values[kind]=id.join(':');
   }
   await act({...values,id:editing.id,revision:editing.revision,token:requestKey,action:op==='edit'?(editing.id?'edit-activity':'new-activity'):op});
 }
 dialog.close();await refresh()
}catch(x){showError(x);if(x.info?.current){const panel=form.querySelector('[role=alert]');const current=x.info.current;panel.append(document.createElement('br'));panel.append(document.createTextNode('Versión vigente: '+[current.title,current.due,current.priority,current.description].join(' · ')));const b=document.createElement('button');b.type='button';b.textContent='Conservar mi borrador y revisar antes de guardar';b.onclick=()=>{editing.revision=x.info.revision;requestKey=crypto.randomUUID();b.remove()};panel.append(b)}}finally{submit.disabled=false}};
document.querySelector('#tema').onclick=()=>{document.documentElement.classList.toggle('dark');localStorage.setItem('tema',document.documentElement.className)};
document.documentElement.className=localStorage.getItem('tema')??'';
window.onpopstate=()=>{page=routePage();if(session)render();else login('',true)};
boot().catch(error=>{
 if(!session){
   login(error.status===401?'':error.message);
   return;
 }
 app.innerHTML='<p role="alert">'+esc(error.message)+'</p><button id="reloadAgenda">Reintentar</button>';
 app.querySelector('#reloadAgenda').onclick=()=>location.reload();
});





document.querySelector('#rail').onclick=()=>document.body.classList.toggle('expanded');
