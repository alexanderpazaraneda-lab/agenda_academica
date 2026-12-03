const roleNames={estudiante:'Estudiante',consulta:'Tutor académico',catalogo:'Coordinación académica',jefe:'Docente'};

let panelState;

let accessRut='';

function accessField(label,name,attributes='',wide=false){
  return `<label${wide?' class="full-field"':''}>${label}<input name="${name}" ${attributes}></label>`;
}

function entry(registering=false,message='',focus=false){
 document.body.classList.add('guest');
 document.querySelector('#perfil').textContent='';
 document.querySelector('#nombre').textContent='';
 document.querySelector('#section').textContent='Acceso';
 nav.innerHTML='';
 const title=registering?'Registro de estudiante':'Iniciar sesión';
 const rut=accessField('RUT','rut','autocomplete="username" required');
 const password=accessField('Contraseña','password',registering
   ?'type="password" autocomplete="new-password" minlength="12" maxlength="128" required aria-describedby="passwordHint"'
   :'type="password" autocomplete="current-password" required');
 const fields=registering
   ?accessField('Nombres','first','autocomplete="given-name" maxlength="80" required')
    +accessField('Apellidos','last','autocomplete="family-name" maxlength="80" required')
    +rut+accessField('Correo','email','type="email" autocomplete="email" maxlength="254" required')
    +accessField('Código de invitación, si te lo entregaron','invite','autocomplete="off"',true)
    +password+accessField('Confirmar contraseña','confirm','type="password" autocomplete="new-password" required')
   :rut+password;
 app.innerHTML=`<section class="access">
   <div class="identity"><div class="brandmark" aria-hidden="true"><i></i><i></i><i></i></div><strong>EntreRamos</strong></div>
   <form id="login" class="${registering?'registration':''}" aria-labelledby="accessTitle">
     <h1 id="accessTitle" tabindex="-1">${title}</h1>
     <p class="muted">${registering?'Completa tus datos para crear tu cuenta.':'Ingresa con tu RUT y contraseña.'}</p>
     <div class="fields">${fields}</div>
     ${registering?'<p class="muted access-hint" id="passwordHint">Usa al menos 12 caracteres.</p>':''}
     <label class="password-toggle"><input type="checkbox" id="showpw"> Mostrar contraseña</label>
     <p data-access-message tabindex="-1" role="status"></p>
     <button class="primary" type="submit">${registering?'Crear cuenta':'Ingresar'}</button>
     <a class="alt" id="switch" href="${siteLink(registering?'login':'registro')}">${registering?'Volver al inicio de sesión':'Crear cuenta de estudiante'}</a>
   </form>
 </section>`;
 const form=app.querySelector('#login');
 const heading=form.querySelector('h1'), feedback=form.querySelector('[data-access-message]');
 const {rut:rutInput,password:passwordInput,confirm:confirmInput}=form.elements;
 const submit=form.querySelector('button[type=submit]'), link=form.querySelector('#switch');
 rutInput.value=accessRut;
 let busy=false;
 function status(text,isError=false){
   feedback.textContent=text;
   feedback.classList.toggle('access-error',isError);
   feedback.setAttribute('role',isError?'alert':'status');
 }
 status(message);
 if(focus){window.scrollTo(0,0);heading.focus({preventScroll:true});}
 link.onclick=e=>{
   if(e.ctrlKey||e.metaKey||e.shiftKey||e.altKey)return;
   e.preventDefault();
   if(busy)return;
   accessRut=rutInput.value.trim();
   history.pushState(null,'',link.getAttribute('href'));
   entry(!registering,'',true);
 };
 form.querySelector('#showpw').onchange=e=>{
   const type=e.target.checked?'text':'password';
   passwordInput.type=type;
   if(confirmInput)confirmInput.type=type;
 };
 if(confirmInput){
   const match=()=>confirmInput.setCustomValidity(confirmInput.value===passwordInput.value?'':'Las contraseñas deben coincidir.');
   passwordInput.addEventListener('input',match);
   confirmInput.addEventListener('input',match);
 }
 form.onsubmit=async e=>{
   e.preventDefault();
   if(busy)return;
   busy=true;
   submit.disabled=true;
   form.setAttribute('aria-busy','true');
   link.setAttribute('aria-disabled','true');
   status(registering?'Creando cuenta…':'Iniciando sesión…');
   unlockAlarmSound();
   const credentials=Object.fromEntries(new FormData(form));
   credentials.rut=credentials.rut.trim();
   try{
     if(registering){
       const result=await api('register',credentials);
       if(!form.isConnected)return;
       accessRut=credentials.rut;
       if(result.pending){
         history.replaceState(null,'',siteLink('login'));
         entry(false,'Cuenta solicitada. Administración debe activar tu acceso.',true);
         return;
       }
       try{
         await api('login',{rut:credentials.rut,password:credentials.password});
       }catch{
         if(form.isConnected){
           history.replaceState(null,'',siteLink('login'));
           entry(false,'Cuenta creada. Ingresa con tu RUT y contraseña.',true);
         }
         return;
       }
     }else{
       await api('login',{rut:credentials.rut,password:credentials.password});
     }
     if(!form.isConnected)return;
     accessRut='';
     await boot(true);
   }catch(error){
     if(form.isConnected){status(error.message,true);feedback.focus({preventScroll:true})}
   }finally{
     if(form.isConnected){
       busy=false;
       submit.disabled=false;
       form.removeAttribute('aria-busy');
       link.removeAttribute('aria-disabled');
     }
   }
 };
}

function table(cols,rows,empty){return '<div class="tablewrap"><table><thead><tr>'+cols.map(c=>'<th>'+c+'</th>').join('')+'</tr></thead><tbody>'+(rows.length?rows.map(r=>'<tr>'+r.map(v=>'<td>'+v+'</td>').join('')+'</tr>').join(''):'<tr><td colspan="'+cols.length+'">'+empty+'</td></tr>')+'</tbody></table></div>'}

function adminRows(q=''){

 const s=panelState, includes=xs=>xs.join(' ').toLocaleLowerCase().includes(q.toLocaleLowerCase());

 return table(['Usuario / RUT','Perfil','Estado','Acciones'],s.accounts.filter(r=>includes([r.name,r.rut,r.system_admin?'Administrador':roleNames[r.jefe?'jefe':r.role]])).map(r=>{

 const inactive=r.status!=='Activo';

 const select='<select aria-label="Perfil de '+esc(r.name)+'">'+Object.entries(roleNames).map(([k,v])=>'<option value="'+k+'" '+(k===(r.jefe?'jefe':r.role)?'selected':'')+'>'+v+'</option>').join('')+'</select>';

 return ['<strong>'+esc(r.name)+'</strong><small>'+esc(r.rut||'')+'</small>',r.system_admin?'Administrador principal':select,'<span class="status '+(inactive?'off':'')+'">'+esc(r.status)+'</span>',r.system_admin?'—':control('role',r.id,'Asignar perfil')+control(inactive?'activate':'block',r.id,r.status==='Bloqueo temporal'?'Desbloquear':inactive?'Activar':'Bloquear')]}),'Sin cuentas que coincidan.');

}

function control(action,id,label){return '<button type="button" class="mini" data-manage="'+action+'" data-id="'+esc(id)+'">'+label+'</button>'}

async function manageAccounts(){

 const s=await api('admin');if(!session?.user.system_admin||page!=='administracion')return;panelState=s;

 app.innerHTML=`<div class="pagehead"><h1>Personas</h1><button id="backStudents">Volver a alumnos</button><button class="primary" id="openinvite" aria-expanded="false">Invitar estudiante</button></div>

 <section class="card invitation" id="invitation" hidden><h2>Invitación de registro</h2><form id="invite"><label>RUT del estudiante<input name="rut" required placeholder="12.345.678-5"></label><button class="primary">Generar invitación</button></form><p id="issued" role="status"></p></section>

 <section class="card records"><div class="sectionhead"><h2>Personas</h2><span class="count">${s.accounts.length}</span></div><label class="search">Buscar por nombre, RUT o perfil<input type="search" id="accountq"></label><div id="records">${adminRows()}</div></section><p role="alert" id="error"></p>`;

 app.querySelector('#backStudents').onclick=()=>adminStudents();
 const inviteSection=app.querySelector('#invitation'), trigger=app.querySelector('#openinvite');

 trigger.onclick=()=>{inviteSection.hidden=!inviteSection.hidden;trigger.setAttribute('aria-expanded',String(!inviteSection.hidden));if(!inviteSection.hidden)app.querySelector('#invite input').focus()};

 app.querySelector('#accountq').oninput=e=>app.querySelector('#records').innerHTML=adminRows(e.target.value);

 app.querySelector('#invite').onsubmit=async e=>{e.preventDefault();try{const {code}=await api('admin',{action:'invite',rut:e.target.rut.value});e.target.reset();app.querySelector('#issued').textContent='Invitación válida por 24 horas · '+code}catch(x){showError(x)}};

 app.querySelector('#records').onclick=async e=>{const b=e.target.closest('[data-manage]');if(!b)return;const target=b.dataset.id,action=b.dataset.manage;if(!confirm(b.textContent+' para el registro seleccionado?'))return;try{await api('admin',{action,target,role:b.closest('tr').querySelector('select')?.value,reason:['activate','block'].includes(action)?prompt('Motivo del cambio de acceso')||'':''});await manageAccounts()}catch(x){showError(x)}};

}

const studentFilters={q:'',career:'',status:'',page:1};
let listSequence=0, studentAccess;
function studentTable(items){
  return table(['Alumno','Carrera','Versión','Estado','Ficha'],items.map(s=>[
    '<strong>'+esc(s.name)+'</strong><small>'+esc(s.identifier)+'</small>',
    esc(s.career||'Sin plan asignado'),esc(s.version||'—'),esc(s.status),
    '<button type="button" data-student="'+esc(s.id)+'" aria-label="Abrir ficha de '+esc(s.name)+' '+esc(s.identifier)+'">Abrir ficha</button>'
  ]),'Sin alumnos que coincidan con los filtros.');
}
async function adminStudents(focusId){
  ++listSequence;
  const identity=session.user;
  app.innerHTML='<div class="pagehead"><h1>Alumnos</h1><button id="accountsView">Gestionar perfiles e invitaciones</button></div>'+
  '<div class="admin-layout"><section class="card" id="studentList"><form id="studentFilters" class="bar">'+
  '<label>Nombre o identificador<input name="q" type="search"></label>'+
  '<label>Carrera<select name="career"><option value="">Todas las carreras</option></select></label>'+
  '<label>Estado<select name="status"><option value="">Todos</option><option value="active">Activo</option><option value="blocked">Bloqueado</option><option value="pending">Pendiente</option></select></label>'+
  '<button>Buscar</button></form><div id="studentRows" aria-live="polite">Cargando alumnos…</div></section>'+
  '<section id="studentDetail" class="card" hidden></section></div><p id="error" role="alert"></p>';
  app.querySelector('#accountsView').onclick=()=>manageAccounts().catch(showError);
  const filters=app.querySelector('#studentFilters'), host=app.querySelector('#studentRows');
  filters.elements.q.value=studentFilters.q;
  filters.elements.status.value=studentFilters.status;
  const load=async ()=>{
    const sequence=++listSequence;
    host.setAttribute('aria-busy','true');
    try{
      const result=await api('alumnos?'+new URLSearchParams(studentFilters));
      if(session?.user!==identity||sequence!==listSequence||!host.isConnected)return;
      filters.elements.career.replaceChildren(new Option('Todas las carreras',''),...result.careers.map(x=>new Option(x,x)));
      filters.elements.career.value=studentFilters.career;
      studentFilters.page=result.page;
      host.innerHTML=studentTable(result.items)+'<div class="bar pager"><button data-page="'+(result.page-1)+'" '+(result.page===1?'disabled':'')+'>Anterior</button> Página '+result.page+' de '+result.pages+' · '+result.count+' alumnos <button data-page="'+(result.page+1)+'" '+(result.page===result.pages?'disabled':'')+'>Siguiente</button></div>';
      if(focusId){[...host.querySelectorAll('[data-student]')].find(b=>b.dataset.student===focusId)?.focus();focusId=null}
    }catch(error){if(host.isConnected)host.textContent=error.message}
    finally{if(sequence===listSequence)host.removeAttribute('aria-busy')}
  };
  filters.onsubmit=e=>{e.preventDefault();Object.assign(studentFilters,Object.fromEntries(new FormData(filters)),{page:1});load()};
  filters.elements.status.onchange=filters.elements.career.onchange=()=>filters.requestSubmit();
  host.onclick=e=>{
    const row=e.target.closest('[data-student]'), pager=e.target.closest('[data-page]');
    if(row)openStudent(row.dataset.student).catch(showError);
    if(pager){studentFilters.page=Number(pager.dataset.page);load()}
  };
  await load();
}
async function openStudent(id){
  const panel=app.querySelector('#studentDetail'), list=app.querySelector('#studentList'), active=session?.user;
  if(!panel||!active?.system_admin)return;
  const sequence=++listSequence;
  panel.hidden=false;list.classList.add('student-selected');
  panel.innerHTML='<p role="status">Cargando ficha…</p>';
  let result;
  try{result=await api('alumno?id='+encodeURIComponent(id))}
  catch(error){
    if(panel.isConnected)panel.innerHTML='<p role="alert">'+esc(error.message)+'</p><button id="closeStudent">Volver a alumnos</button>';
    panel.querySelector('#closeStudent')?.addEventListener('click',()=>adminStudents(id));
    return;
  }
  if(sequence!==listSequence||session?.user!==active||!panel.isConnected)return;
  const s=result.student;
  const terms=[...new Set(result.courses.map(c=>c.term))];
  const curriculum=terms.map(term=>'<details><summary>Semestre '+term+'</summary><ul>'+
    result.courses.filter(c=>c.term===term).map(c=>'<li>'+esc(c.name)+(c.enrolled?' <small>· En su agenda</small>':'')+'</li>').join('')+'</ul></details>').join('');
  const action=s.status==='Activo'?'block':'activate';
  const label=action==='block'?'Bloquear acceso':s.status==='Pendiente'?'Activar acceso':'Desbloquear acceso';
  panel.innerHTML='<button id="closeStudent">Volver a alumnos</button><h2 tabindex="-1">'+esc(s.name)+'</h2><p>'+esc(s.identifier)+' · <strong>'+esc(s.status)+'</strong></p>'+
    '<h3>Malla académica</h3>'+(s.plan_id?'<p>'+esc(s.institution)+' · '+esc(s.career)+'</p><p>'+esc(s.version)+(s.semester?' · Semestre '+s.semester:'')+'</p>':'<p>Sin plan asignado.</p>')+
    (result.enrollment_count?'<p>Ramos en su agenda: '+result.enrollment_count+'</p>':'')+
    '<button id="accessChange">'+label+'</button>'+(curriculum||(s.plan_id?'<p>Sin ramos disponibles en esta malla.</p>':''))+
    (result.history.length?'<details><summary>Historial de acceso</summary><ul>'+result.history.map(e=>'<li>'+esc(e.actor)+' · '+esc(e.at)+' UTC · '+esc(e.reason)+'</li>').join('')+'</ul></details>':'');
  panel.querySelector('h2').focus();
  panel.querySelector('#closeStudent').onclick=()=>adminStudents(id);
  panel.querySelector('#accessChange').onclick=()=>{
    popup('<h2>'+label+'</h2><p>'+esc(s.name)+' · '+esc(s.identifier)+'</p><label>Motivo<textarea id="accessReason" required maxlength="250"></textarea></label><button class="primary">Confirmar</button>');
    form.dataset.op='accessChange';studentAccess={target:id,action};
  };
}
