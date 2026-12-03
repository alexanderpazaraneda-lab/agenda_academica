const app=document.querySelector('main'), nav=document.querySelector('nav'), dialog=document.querySelector('dialog'), form=document.querySelector('#editor');
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const btn=(t,id,cls='')=>`<button type="button" class="${cls}" data-act="${esc(id)}">${esc(t)}</button>`;
const pages={hoy:'Hoy',calendario:'Calendario',actividades:'Actividades',horario:'Horario',plan:'Mi plan'};
let page=location.pathname.slice(1)||'hoy',session,owner,data,plan,term='',filter='',month=0,editing,requestKey;
const current=()=>new Intl.DateTimeFormat('sv-SE',{timeZone:'America/Santiago',year:'numeric',month:'2-digit',day:'2-digit',hour:'2-digit',minute:'2-digit',hourCycle:'h23'}).format(new Date()).replace(' ','T');
const today=()=>current().slice(0,10), weekday=()=>new Date(today()+'T12:00:00').getDay()||7;
const names=['','Lunes','Martes','Miércoles','Jueves','Viernes','Sábado','Domingo'];
const institutionLabel=value=>value||'';
const sub=id=>data.subjects.find(s=>s.id===id)?.name||'Pendiente de vinculación';
async function api(path,body){
 const r=await fetch('/api/'+path,body===undefined?{}:{method:'POST',headers:{'Content-Type':'application/json','X-Agenda-Request':'agenda'},body:JSON.stringify(body)});
 const j=await r.json();if(!r.ok){if(r.status===401 && path!=='login'){session=null;dialog.close();login()}throw Object.assign(new Error(j.error||'Falló la consulta.'),{info:j})}return j;
}
const act=(b)=>api('change',{owner,...b});
function login(){entry(location.pathname==='/registro')}
async function boot(signingIn=false){
 session=await api('session');
 owner=session.agendas[0]?.id;
 await refresh(signingIn);
}
async function refresh(signingIn=false){
 if(owner){
   data=await api('agenda?owner='+encodeURIComponent(owner));
   plan=await api('plan?owner='+encodeURIComponent(owner));
 }
 if(signingIn && session.user.perfil==='Estudiante' && !plan?.plan?.length)page='plan';
 render();
}
function rows(list){return list.map(a=>`<div class="row"><div><b>${esc(a.title)}</b><br><small>${esc(sub(a.subject))} · ${esc(a.due.replace('T',' '))} · ${esc(a.priority)}${a.completed?' · Cerrada':''}</small></div>${btn('Ver detalle','item:'+a.id)}</div>`).join('')||'<p class="muted">Sin actividades.</p>'}
function classes(slots){return slots.map(s=>`<p>${names[s.day]} · <b>${esc(s.start)}–${esc(s.finish)}</b> · ${esc(s.name)} ${data.write?btn('Editar','slot:'+s.id):''}</p>`).join('')||'<p>Sin clases registradas.</p>'}
function calendar(){const d=new Date(today()+'T12:00:00');d.setDate(1);d.setMonth(d.getMonth()+month);const year=d.getFullYear(),m=d.getMonth();let cells='<span></span>'.repeat((d.getDay()+6)%7);for(let i=1;i<=new Date(year,m+1,0).getDate();i++){let k=year+'-'+String(m+1).padStart(2,'0')+'-'+String(i).padStart(2,'0');cells+=`<div class="day"><b>${i}</b>${data.activities.filter(a=>a.due.startsWith(k)).map(a=>btn(a.title,'item:'+a.id)).join('')}</div>`}return `<div class="bar">${btn('Anterior','prev')}<h2>${d.toLocaleDateString('es-CL',{month:'long',year:'numeric'})}</h2>${btn('Siguiente','next')}</div><div class="month">${['Lu','Ma','Mi','Ju','Vi','Sá','Do'].map(t=>'<b>'+t+'</b>').join('')}${cells}</div>`}
function render(){
 document.body.classList.remove('guest');
 const admin=session.user.role==='catalogo';
 if(session.user.system_admin)page='administracion';
 else if(admin)page='catalogo';
 else if(!Object.hasOwn(pages,page))page='hoy';
 if(location.pathname!=='/'+page)history.replaceState(null,'','/'+page);
 document.querySelector('#section').textContent=page==='administracion'?'Administración':page==='catalogo'?'Catálogo':pages[page];
 nav.innerHTML=(admin?((session.user.system_admin?btn('Personas','nav:administracion'):btn('Revisiones','nav:catalogo'))):Object.entries(pages).map(([k,v])=>btn(v,'nav:'+k).replace('<button',k===page?'<button aria-current="page"':'<button')).join(''))+btn('Salir','salir');
 document.querySelector('#nombre').textContent=session.user.name;document.querySelector('#perfil').textContent=session.user.perfil;
 if(session.user.system_admin && page==='administracion'){app.innerHTML='<h1>Comunidad académica</h1><p id="error" role="alert"></p>';adminPanel().catch(showError);return}
 if(admin){app.innerHTML='<h1>Solicitudes de malla</h1><section id="sol" class="card"></section>';api('reviews').then(rs=>{const el=document.querySelector('#sol');if(el)el.innerHTML=rs.length?rs.map(r=>'<div class="row"><span>'+esc(institutionLabel(r.institution))+' · '+esc(r.career)+'</span>'+(r.resolution?esc(r.resolution):btn('Registrar revisión','resolve:'+r.id))+'</div>').join(''):'Sin solicitudes de revisión.'}).catch(showError);return}
 if(!owner){app.textContent='Sin agendas asignadas.';return}
 let body='';
 if(page==='hoy'){
   const pending=data.activities.filter(a=>!a.completed).sort((a,b)=>a.due.localeCompare(b.due));
   const late=pending.filter(a=>a.due<current());
   body='<section class="card"><h2>Clases de hoy</h2>'+classes(data.slots.filter(s=>s.day===weekday()))+'</section><section class="card"><h2>'+(session.user.perfil==='Docente'?'Pr�ximas actividades':'Pr�ximas entregas')+'</h2>'+rows(pending.filter(a=>a.due>=current()).slice(0,6))+'</section>';
   if(late.length)body+='<section class="card"><h2>Pendientes de d�as anteriores</h2>'+rows(late)+'</section>';
 }
 if(page==='actividades'){body=`<div class="bar"><label>Buscar<input id="q" value="${esc(term)}"></label><label>Estado<select id="filter"><option value="">Todas</option><option value="pending">Pendientes</option><option value="closed">Cerradas</option><option value="trash">Papelera</option></select></label></div><div id="list"></div><div class="bar"><a href="/api/ics?owner=${encodeURIComponent(owner)}">Exportar ICS</a><a href="/api/backup?owner=${encodeURIComponent(owner)}">Respaldo JSON</a>${data.write?btn('Importar respaldo','import'):''}</div>`}
 if(page==='horario')body=classes(data.slots)+(data.write?(data.subjects.length?btn('Agregar clase','slot:0'):btn('Elegir mis ramos','nav:plan')):'');
 if(page==='calendario')body=calendar();
 if(page==='plan'){
   const selected=plan.plan[0];
   const enrolled=new Set(plan.enrolled.map(item=>item.course));
   const courses=plan.courses.filter(course=>course.term===plan.semester && enrolled.has(course.id));
   body=`<h2>${esc(selected?.name||'Elige tu carrera')}</h2>
     ${selected?`<p>${esc(selected.institution)} · ${esc(selected.version)}${plan.semester?' · Semestre '+plan.semester:''}</p><p><a href="${esc(selected.source)}" target="_blank" rel="noopener">Fuente oficial</a></p>`:''}
     ${data.write?btn(selected?'Cambiar carrera o semestre':'Elegir carrera y semestre','chooseplan','primary'):''}
     ${selected&&!plan.courses.length?'<p>Los ramos de esta malla están pendientes de carga.</p>':''}
     ${selected&&plan.semester?`<h2>Ramos del semestre ${plan.semester}</h2>${courses.length?'<ul>'+courses.map(c=>'<li>'+esc(c.name)+'</li>').join('')+'</ul>':'<p>Sin ramos agregados a este semestre.</p>'}`:''}
     ${data.subjects.length?`<details><summary>Todos mis ramos (${data.subjects.length})</summary><ul>${data.subjects.map(x=>'<li>'+esc(x.name)+'</li>').join('')}</ul></details>`:''}
     <details><summary>Explorar carreras y sedes</summary><label>Buscar en el directorio de admisión<input id="catalogq"></label>${btn('Ver todas las carreras','catalog')}<section id="directory"></section><h2>Ofertas por sede · SIES 2026</h2><label>Buscar carrera o sede<input id="offerq"></label>${btn('Buscar ofertas','offers')}<div id="offers"></div></details>`;
 }

 const context=session.user.role==='consulta'?'<label>Agenda del estudiante'+options('assigned',session.agendas.map(a=>[a.id,a.name]),owner)+'</label>':'';
 app.innerHTML=`<div class="pagehead"><div>${page==='hoy'?'<p class="dateline">'+new Intl.DateTimeFormat('es-CL',{timeZone:'America/Santiago',weekday:'long',day:'numeric',month:'long'}).format(new Date())+'</p>':''}<h1>${pages[page]}</h1></div>${data.write&&['actividades','hoy'].includes(page)?(plan.activity_subjects.length?btn('Nueva actividad','new','primary'):btn('Elegir mis ramos','nav:plan','primary')):''}</div>${context}<section class="${page==='hoy'?'daygrid':'card'}">${body}</section><p role="alert" id="error"></p>`;
 const assigned=app.querySelector('[name=assigned]');if(assigned)assigned.onchange=async()=>{owner=assigned.value;try{await refresh()}catch(x){showError(x)}};
 if(page==='actividades'){const q=document.querySelector('#q'),f=document.querySelector('#filter');f.value=filter;const update=()=>{term=q.value;filter=f.value;document.querySelector('#list').innerHTML=rows((filter==='trash'?data.trash:data.activities).filter(a=>a.title.toLocaleLowerCase().includes(term.toLocaleLowerCase())&&(filter==='closed'?a.completed:filter==='pending'?!a.completed:true)))};q.oninput=f.onchange=update;update()}
}
async function choosePlan(){
 const plans=await api('planes'), currentPlan=plan.plan[0];
 popup(`<h2>Carrera y semestre</h2><label>Institución<select name="institution"></select></label>
   <label>Carrera<select name="career"></select></label><label>Malla<select name="plan"></select></label>
   <label>Semestre<select name="semester"></select></label>
   <fieldset id="curriculum"><legend>Ramos del semestre</legend><div></div></fieldset>
   <button class="primary" disabled>Guardar plan y ramos</button>`);
 form.dataset.op='perfil';
 const {institution,career,plan:version,semester}=form.elements;
 const submit=form.querySelector('.primary'), list=form.querySelector('#curriculum div');
 const fill=(select,entries)=>select.replaceChildren(...entries.map(([value,label])=>new Option(label,value)));
 const unique=values=>[...new Set(values)].map(value=>[value,value]);
 let courses=[], request=0;
 function renderCourses(){
   const term=Number(semester.value);
   list.innerHTML=courses.filter(course=>course.term===term).map(course=>
     `<label class="coursecheck"><input type="checkbox" name="course" value="${esc(course.id)}" checked> <span>${esc(course.name)}</span></label>`).join('')
     ||'<p>Los ramos de esta malla están pendientes de carga. Puedes guardar la carrera.</p>';
 }
 async function loadCourses(){
   const sequence=++request;
   submit.disabled=true;
   semester.replaceChildren();
   list.textContent='Cargando malla…';
   try{
     const result=await api('malla?plan='+encodeURIComponent(version.value));
     if(sequence!==request||!list.isConnected)return;
     courses=result.courses;
     const terms=[...new Set(courses.map(course=>course.term))];
     fill(semester,terms.length?terms.map(term=>[term,'Semestre '+term]):[['','Malla pendiente']]);
     if(version.value===currentPlan?.id && terms.includes(plan.semester))semester.value=plan.semester;
     semester.disabled=!terms.length;
     renderCourses();
     submit.disabled=false;
   }catch(error){if(sequence===request&&list.isConnected)showError(error)}
 }
 function loadVersions(preselect=false){
   const entries=plans.filter(p=>p.institution===institution.value&&p.name===career.value);
   fill(version,entries.map(p=>[p.id,p.version+(p.has_courses?'':' · sin ramos cargados')]));
   if(preselect && entries.some(p=>p.id===currentPlan?.id))version.value=currentPlan.id;
   return loadCourses();
 }
 function loadCareers(preselect=false){
   fill(career,unique(plans.filter(p=>p.institution===institution.value).map(p=>p.name)));
   if(preselect&&currentPlan)career.value=currentPlan.name;
   return loadVersions(preselect);
 }
 fill(institution,unique(plans.map(p=>p.institution)));
 if(currentPlan)institution.value=currentPlan.institution;
 institution.onchange=()=>loadCareers();
 career.onchange=()=>loadVersions();
 version.onchange=loadCourses;
 semester.onchange=renderCourses;
 await loadCareers(true);
}
function popup(html){form.innerHTML=html+'<p role="alert"></p>'+btn('Volver','back');if(!dialog.open)dialog.showModal()}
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
 editing={...a};requestKey=crypto.randomUUID();popup(`<h2>${a.id?'Editar actividad':'Nueva actividad'}</h2>${field('Título','title',a.title)}<label>Asignatura${options('activitySubject',choices,chosen)}</label>${field('Entrega','due',a.due,'datetime-local')}<label>Tipo${options('type',['Prueba','Control','Trabajo','Presentación','Proyecto','Otra'].map(x=>[x,x]),a.type)}</label><label>Prioridad${options('priority',['Media','Alta','Baja'].map(x=>[x,x]),a.priority)}</label><label>Aviso<input name="reminder" type="datetime-local" value="${esc(a.reminder)}"></label><label>Descripción<textarea name="description">${esc(a.description)}</textarea></label>${a.id?field('Motivo','reason'):''}<button class="primary">Guardar</button>`);form.dataset.op='edit'}
function showError(x){const el=dialog.open?form.querySelector('[role=alert]'):document.querySelector('#error');if(el)el.textContent=x.message;else if(!session)login()}
let pendingSlot, preview;
document.addEventListener('click',async e=>{const key=e.target.closest('[data-act]')?.dataset.act;if(!key)return;const [op,id]=key.split(':');try{
 if(op==='nav'){page=id;history.pushState(null,'','/'+page);render()}
 else if(op==='back')dialog.close();
 else if(op==='salir'){await api('logout',{});session=null;history.replaceState(null,'','/login');login()}
 else if(op==='item')detail([...data.activities,...data.trash].find(a=>a.id===id));
 else if(op==='new'||op==='edit')editor(op==='new'?{}:editing);
 else if(op==='prev'||op==='next'){month+=op==='next'?1:-1;render()}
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
 if(op==='perfil'){
   const courses=new FormData(form).getAll('course');
   await api('perfil',{owner,institution:values.institution,career:values.career,plan:values.plan,semester:Number(values.semester)||null,courses});
 }
 else if(op==='slot')await api('slot',{owner,id:pendingSlot.id,revision:pendingSlot.revision,...values});
 else if(op==='preview'){preview=JSON.parse(await values.file.text());const r=await api('import',{owner,preview:true,backup:preview});popup('<h2>Confirmar importación</h2><p>'+r.count+' actividades nuevas. <a href="/api/backup?owner='+encodeURIComponent(owner)+'">Descargar respaldo actual</a></p><button>Importar</button>');form.dataset.op='import';return}
 else if(op==='import')await api('import',{owner,backup:preview});
 else {
   if(op==='edit'){
     const [kind,...id]=values.activitySubject.split(':');
     delete values.activitySubject;
     values[kind]=id.join(':');
   }
   await act({...values,id:editing.id,revision:editing.revision,token:requestKey,action:op==='edit'?(editing.id?'edit-activity':'new-activity'):op});
 }
 dialog.close();await refresh()
}catch(x){showError(x);if(x.info?.current){const panel=form.querySelector('[role=alert]');const current=x.info.current;panel.append(document.createElement('br'));panel.append(document.createTextNode('Versión vigente: '+[current.title,current.due,current.priority,current.description].join(' · ')));const b=document.createElement('button');b.type='button';b.textContent='Conservar mi borrador y revisar antes de guardar';b.onclick=()=>{editing.revision=x.info.revision;requestKey=crypto.randomUUID();b.remove()};panel.append(b)}}finally{submit.disabled=false}};
document.querySelector('#tema').onclick=()=>{document.documentElement.classList.toggle('dark');localStorage.setItem('tema',document.documentElement.className)};
document.documentElement.className=localStorage.getItem('tema')??'';
window.onpopstate=()=>{page=location.pathname.slice(1)||'hoy';if(session)render();else login()};
boot().catch(x=>{if(x.info)login();else{app.textContent='No se pudo cargar la agenda. ';const b=document.createElement('button');b.textContent='Reintentar';b.onclick=()=>location.reload();app.append(b)}});





document.querySelector('#rail').onclick=()=>document.body.classList.toggle('expanded');
