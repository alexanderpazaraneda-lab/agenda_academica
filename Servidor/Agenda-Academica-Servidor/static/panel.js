const roleNames={estudiante:'Estudiante',consulta:'Tutor académico',catalogo:'Coordinación académica',jefe:'Docente'};

let panelState;

function entry(registering=false,msg=''){

 document.body.classList.add('guest');

 document.querySelector('#nombre').textContent=''; nav.innerHTML='';

 document.querySelector('#section').textContent='Acceso';

 const fields=registering?field('Nombres','first')+field('Apellidos','last')+field('RUT','rut')+field('Correo','email','','email')+'<label>Invitación (si tienes una)<input name="invite"></label>'+field('Contraseña','password','','password')+field('Confirmar contraseña','confirm','','password'):'<label>Perfil de acceso<select name="perfil" required><option value="">Selecciona tu perfil</option>'+['Estudiante','Docente','Tutor académico','Coordinación académica','Administrador'].map(v=>'<option>'+v+'</option>').join('')+'</select></label>'+field('RUT','rut')+field('Contraseña','password','','password');

 app.innerHTML='<section class="access"><div class="identity"><div class="brandmark" aria-hidden="true"><i></i><i></i><i></i></div><strong>Agenda Académica</strong></div><form id="login" class="'+(registering?'registration':'')+'"><h1>'+(registering?'Registro de estudiante':'Iniciar sesión')+'</h1><p class="muted">'+(registering?'Crea tu cuenta para elegir tu carrera y organizar tus ramos.':'Selecciona tu perfil e ingresa con tu RUT y contraseña.')+'</p><div class="fields">'+fields+'</div><button type="button" class="link" id="showpw">Mostrar contraseña</button><p role="alert"></p><button class="primary">'+(registering?'Crear cuenta':'Ingresar')+'</button><button class="link alt" type="button" id="switch">'+(registering?'Volver al inicio de sesión':'Crear cuenta de estudiante')+'</button></form></section>';

 const f=app.querySelector('form');f.elements.rut.autocomplete='username';f.elements.password.autocomplete=registering?'new-password':'current-password';f.querySelector('[role=alert]').textContent=msg;

 f.querySelector('#switch').onclick=()=>{history.pushState(null,'',registering?'/':'/registro');entry(!registering)};

 f.querySelector('#showpw').onclick=e=>{const show=f.elements.password.type==='password';for(const k of ['password','confirm'])if(f.elements[k])f.elements[k].type=show?'text':'password';e.target.textContent=show?'Ocultar contraseña':'Mostrar contraseña'};

 f.onsubmit=async e=>{e.preventDefault();const b=Object.fromEntries(new FormData(f));try{if(registering){const result=await api('register',b);if(result.pending){history.replaceState(null,'','/login');entry(false,'Solicitud enviada. Administración debe activar tu cuenta.')}else{await api('login',{rut:b.rut,password:b.password,perfil:'Estudiante'});page='plan';history.replaceState(null,'','/plan');await boot()}}else{await api('login',b);await boot();if(session.user.perfil==='Estudiante' && !plan?.plan?.length){page='plan';history.replaceState(null,'','/plan');render()}}}catch(x){f.querySelector('[role=alert]').textContent=x.message}};

}

function table(cols,rows,empty){return '<div class="tablewrap"><table><thead><tr>'+cols.map(c=>'<th>'+c+'</th>').join('')+'</tr></thead><tbody>'+(rows.length?rows.map(r=>'<tr>'+r.map(v=>'<td>'+v+'</td>').join('')+'</tr>').join(''):'<tr><td colspan="'+cols.length+'">'+empty+'</td></tr>')+'</tbody></table></div>'}

function adminRows(q=''){

 const s=panelState, includes=xs=>xs.join(' ').toLocaleLowerCase().includes(q.toLocaleLowerCase());

 return table(['Usuario / RUT','Perfil','Estado','Acciones'],s.accounts.filter(r=>includes([r.name,r.rut,r.system_admin?'Administrador':roleNames[r.jefe?'jefe':r.role]])).map(r=>{

 const label=r.pending?'Pendiente':r.blocked?'Bloqueada':'Activa';

 const select='<select aria-label="Perfil de '+esc(r.name)+'">'+Object.entries(roleNames).map(([k,v])=>'<option value="'+k+'" '+(k===(r.jefe?'jefe':r.role)?'selected':'')+'>'+v+'</option>').join('')+'</select>';

 return ['<strong>'+esc(r.name)+'</strong><small>'+esc(r.rut||'')+'</small>',r.system_admin?'Administrador principal':select,'<span class="status '+(r.blocked?'off':'')+'">'+label+'</span>',r.system_admin?'—':control('role',r.id,'Asignar perfil')+control(r.blocked?'activate':'block',r.id,r.blocked?'Activar':'Bloquear')]}),'Sin cuentas que coincidan.');

}

function control(action,id,label){return '<button type="button" class="mini" data-manage="'+action+'" data-id="'+esc(id)+'">'+label+'</button>'}

async function adminPanel(){

 const s=await api('admin');if(!session?.user.system_admin||page!=='administracion')return;panelState=s;

 app.innerHTML=`<div class="pagehead"><h1>Comunidad académica</h1><button class="primary" id="openinvite" aria-expanded="false">Invitar estudiante</button></div>

 <section class="card invitation" id="invitation" hidden><h2>Invitación de registro</h2><form id="invite"><label>RUT del estudiante<input name="rut" required placeholder="12.345.678-5"></label><button class="primary">Generar invitación</button></form><p id="issued" role="status"></p></section>

 <section class="card records"><div class="sectionhead"><h2>Personas</h2><span class="count">${s.accounts.length}</span></div><label class="search">Buscar por nombre, RUT o perfil<input type="search" id="accountq"></label><div id="records">${adminRows()}</div></section><p role="alert" id="error"></p>`;

 const inviteSection=app.querySelector('#invitation'), trigger=app.querySelector('#openinvite');

 trigger.onclick=()=>{inviteSection.hidden=!inviteSection.hidden;trigger.setAttribute('aria-expanded',String(!inviteSection.hidden));if(!inviteSection.hidden)app.querySelector('#invite input').focus()};

 app.querySelector('#accountq').oninput=e=>app.querySelector('#records').innerHTML=adminRows(e.target.value);

 app.querySelector('#invite').onsubmit=async e=>{e.preventDefault();try{const {code}=await api('admin',{action:'invite',rut:e.target.rut.value});e.target.reset();app.querySelector('#issued').textContent='Invitación válida por 24 horas · '+code}catch(x){showError(x)}};

 app.querySelector('#records').onclick=async e=>{const b=e.target.closest('[data-manage]');if(!b)return;const target=b.dataset.id,action=b.dataset.manage;if(!confirm(b.textContent+' para el registro seleccionado?'))return;try{await api('admin',{action,target,role:b.closest('tr').querySelector('select')?.value});await adminPanel()}catch(x){showError(x)}};

}

