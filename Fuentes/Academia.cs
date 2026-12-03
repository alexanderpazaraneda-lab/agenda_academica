using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string,object>;

[assembly: System.Reflection.AssemblyTitle("EntreRamos")]
[assembly: System.Reflection.AssemblyProduct("EntreRamos")]

namespace Academia {
public partial class Agenda : Form {
    const string AppName="EntreRamos";
#if PUBLICADO
    static readonly string PublishedServer="https://alexanderpaz.alwaysdata.net/entreramos";
#else
    static readonly string PublishedServer=null;
#endif
    readonly BufferedFlow body=new BufferedFlow(), menu=new BufferedFlow();
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    CookieContainer cookies=new CookieContainer();
    string server,owner,profile;
    readonly string config;
    D session,agenda;
    readonly Color ink=Color.FromArgb(23,49,76), blue=Color.FromArgb(35,88,177);
    static readonly string[] roles={"Estudiante","Docente","Tutor académico","Coordinación académica","Administrador"};
    [STAThread] public static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Agenda());}
    public Agenda(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        string initialServer=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"servidor-inicial.txt");
        bool packaged=PublishedServer!=null||File.Exists(initialServer);
        config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Academia",packaged?"servidor-publicado.txt":"servidor.txt");
        string selected=File.Exists(config)?config:initialServer;
        server=File.Exists(selected)
            ?File.ReadAllText(selected).Trim().TrimEnd('/')
            :PublishedServer??"http://127.0.0.1:8765";
        Text=AppName; Size=new Size(940,730); MinimumSize=new Size(660,490);StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);ForeColor=ink;BackColor=Color.FromArgb(246,249,252);
        body.Dock=DockStyle.Fill;body.AutoScroll=true;body.Padding=new Padding(26,15,10,20);
        menu.Dock=DockStyle.Left;menu.Width=172;menu.BackColor=Color.FromArgb(226,237,248);menu.Padding=new Padding(9,20,4,8);
        foreach(var panel in new[]{menu,body}){panel.FlowDirection=FlowDirection.TopDown;panel.WrapContents=false;}
        InitializeSurface();InitializeAlerts();Login();
    }
    static D Map(params object[] args){var d=new D();for(int i=0;i<args.Length;i+=2)d[(string)args[i]]=args[i+1];return d;}
    static string S(D d,string k){return d!=null&&d.ContainsKey(k)?Convert.ToString(d[k]):"";}
    static bool Flag(D d,string k){return d.ContainsKey(k)&&Convert.ToBoolean(d[k]);}
    static List<D> Rows(object o){return ((object[])o).Cast<D>().ToList();}
    static void Clear(Control c){while(c.Controls.Count>0)c.Controls[c.Controls.Count-1].Dispose();}
    sealed class ApiFailure : Exception {
        public readonly HttpStatusCode Status;
        public ApiFailure(string message,HttpStatusCode status) : base(message){Status=status;}
    }

    object Api(string path,D payload=null){return Request(server,cookies,path,payload);}

    static object Request(string origin,CookieContainer jar,string path,D payload=null){
        var serializer=new JavaScriptSerializer();
        var req=(HttpWebRequest)WebRequest.Create(origin+"/api/"+path);
        req.CookieContainer=jar;req.Timeout=6500;req.ReadWriteTimeout=6500;req.AllowAutoRedirect=false;
        try{
            if(payload!=null){
                req.Method="POST";req.ContentType="application/json; charset=utf-8";
                req.Headers["X-Agenda-Request"]="agenda";req.Headers["Origin"]=req.RequestUri.GetLeftPart(UriPartial.Authority);
                byte[] bytes=Encoding.UTF8.GetBytes(serializer.Serialize(payload));
                req.ContentLength=bytes.Length;
                using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);
            }
            using(var response=req.GetResponse())
            using(var reader=new StreamReader(response.GetResponseStream())){
                string text=reader.ReadToEnd();
                if(path.StartsWith("ics?")||path.StartsWith("export.csv?"))return text;
                return serializer.DeserializeObject(text);
            }
        }catch(WebException ex){
            using(var response=ex.Response as HttpWebResponse){
                if(response==null)throw new ApiFailure("No se pudo conectar con "+AppName+". Inténtalo de nuevo.",0);
                using(var reader=new StreamReader(response.GetResponseStream())){
                    string raw=reader.ReadToEnd();
                    D error=null;
                    try{error=serializer.DeserializeObject(raw) as D;}catch(ArgumentException){}
                    string message=S(error,"error");
                    throw new ApiFailure(message==""?"El servidor no pudo completar la solicitud.":message,response.StatusCode);
                }
            }
        }
    }

    long screenRequest;
    int renderDepth;
    Control pageFocus;
    void Run(Action action){
        try{
            bool outer=renderDepth++==0;
            if(outer){body.SuspendLayout();menu.SuspendLayout();}
            try{action();}
            finally{
                renderDepth--;
                if(outer){
                    try{menu.ResumeLayout(true);body.ResumeLayout(true);}
                    finally{body.EndPageUpdate();}
                    var focus=pageFocus;
                    pageFocus=null;
                    if(focus!=null&&body.Contains(focus))focus.Focus();
                    if(sectionHeading!=null)sectionHeading.Reveal();
                }
            }
        }
        catch(Exception error){MessageBox.Show(this,error.Message,AppName,MessageBoxButtons.OK,MessageBoxIcon.Information);}
    }

    void OnUi(Action action){
        if(IsDisposed||Disposing||!IsHandleCreated)return;
        try{
            if(InvokeRequired)BeginInvoke(action);else action();
        }catch(InvalidOperationException){
            if(!IsDisposed&&!Disposing)throw;
        }
    }

    async void Navigate(string title,Action<D[]> render,params string[] paths){
        var ticket=++screenRequest;
        var identity=session;
        string origin=server;
        var jar=cookies;
        SetLoadStatus("Cargando "+title+"…");
        try{
            var payload=await Task.WhenAll(paths.Select(path=>Task.Run(()=>(D)Request(origin,jar,path)))).ConfigureAwait(false);
            OnUi(()=>{
                if(session==identity&&screenRequest==ticket)Run(()=>render(payload));
            });
        }catch(Exception error){
            OnUi(()=>{
                if(session!=identity||screenRequest!=ticket)return;
                var failure=error as ApiFailure;
                if(failure!=null&&failure.Status==HttpStatusCode.Unauthorized){cookies=new CookieContainer();Run(Login);}
                else{
                    if(surfaceGuest){
                        StopAlerts();session=null;profile=null;owner=null;agenda=null;
                        foreach(var button in body.Controls.OfType<Button>())button.Enabled=true;
                    }
                    SetLoadStatus(error.Message);
                }
            });
        }
    }

    void Page(string title){
        screenRequest++;
        if(renderDepth>0)body.BeginPageUpdate();
        pageFocus=null;
        AcceptButton=null;accessStatus=null;
        body.AutoScrollPosition=Point.Empty;
        Clear(body);
        sectionHeading=session==null?null:new SectionHeading(renderDepth>0&&pageName!=title);
        pageName=title;
        SetLoadStatus("");
        if(surfaceGuest!=(session==null))LayoutSurface();
        else{UpdateShellText();PaintControl(menu);}
        LabelText(title,22,sectionHeading);
    }
    void LabelText(string text,int size=10,Label label=null){
        label=label??new Label();
        label.Text=text;
        label.AutoSize=true;
        label.MaximumSize=new Size(585,0);
        label.Font=new Font(size>=17?"Segoe UI Semibold":"Segoe UI",size,size>12?FontStyle.Bold:FontStyle.Regular);
        label.Margin=new Padding(3,8,3,4);
        body.Controls.Add(label);
    }
    TextBox Field(string label,bool secret=false,string value=""){LabelText(label);var t=new TextBox{BorderStyle=BorderStyle.FixedSingle,Width=360,Text=value,UseSystemPasswordChar=secret,AccessibleName=label,Margin=new Padding(3,3,3,8)};body.Controls.Add(t);return t;}
    ComboBox Choice(string label,IEnumerable<string> values){LabelText(label);var c=new ComboBox{Width=360,FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList};StyleChoice(c,label);body.Controls.Add(c);Fill(c,values);return c;}
    static void Fill(ComboBox c,IEnumerable<string> values){c.Items.Clear();c.Items.AddRange(values.Cast<object>().ToArray());if(c.Items.Count>0)c.SelectedIndex=0;}
    Button Button(string text,Action a,bool side=false){var b=new RoundedButton{Text=text,AutoSize=true,MinimumSize=new Size(side?145:115,32),FlatStyle=FlatStyle.Flat,ForeColor=side?ink:Color.White,BackColor=side?menu.BackColor:blue,Margin=new Padding(3,5,3,3)};b.FlatAppearance.BorderSize=0;b.Click+=(x,y)=>Run(a);(side?menu:body).Controls.Add(b);StyleButton(b,side);return b;}
    string accessRut="";
    Label accessStatus;

    void Login(){
        StopAlerts();
        session=null;profile=null;owner=null;agenda=null;Clear(menu);
        AccessPage("Iniciar sesión","Ingresa con tu RUT y contraseña.",()=>{
            var fields=AccessGrid(false);
            var rut=AccessField(fields,0,0,"RUT",false,accessRut);
            var password=AccessField(fields,0,1,"Contraseña",true);
            ShowPasswords(password);
            AccessFeedback();
            AcceptButton=Button("Ingresar",()=>SubmitAccess(async ()=>{
                if(!AccessRequired(rut,password))return;
                await SignIn(rut.Text.Trim(),password.Text);
                accessRut="";
            }));
            Quiet(Button("Crear cuenta de estudiante",()=>{accessRut=rut.Text;Register();}));
            return rut;
        });
    }

    void Settings(){
        AccessPage("Conexión al servidor","Indica la dirección del servidor de "+AppName+".",()=>{
            var fields=AccessGrid(false);
            var url=AccessField(fields,0,0,"Dirección del servidor",false,server);
            AccessFeedback();
            AcceptButton=Button("Probar y guardar",()=>SubmitAccess(async ()=>{
                Uri address;
                if(!Uri.TryCreate(url.Text.Trim(),UriKind.Absolute,out address)||
                   !(address.Scheme=="https"||(address.Scheme=="http"&&address.IsLoopback))||
                   !Regex.IsMatch(address.AbsolutePath,@"\A(?:/[A-Za-z0-9][A-Za-z0-9_-]*)*/?\z")||
                   address.UserInfo!=""||address.Query!=""||address.Fragment!="")
                    throw new Exception("Ingresa la dirección HTTPS del servidor, incluida la carpeta del sitio si tiene una.");
                var origin=address.GetLeftPart(UriPartial.Authority)+address.AbsolutePath.TrimEnd('/');
                var req=(HttpWebRequest)WebRequest.Create(origin+"/health");
                req.Timeout=8000;req.AllowAutoRedirect=false;
                await Task.Run(()=>{
                    using(var res=req.GetResponse())
                    using(var reader=new StreamReader(res.GetResponseStream())){
                        var health=new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd()) as D;
                        if(S(health,"estado")!="disponible")throw new Exception("El servidor de "+AppName+" aún no está disponible.");
                    }
                });
                if(IsDisposed||url.IsDisposed)return;
                Directory.CreateDirectory(Path.GetDirectoryName(config));
                File.WriteAllText(config,origin);
                server=origin;cookies=new CookieContainer();
                Login();
                SetAccessStatus("Conexión guardada.",false);
            }));
            Quiet(Button("Volver al inicio de sesión",Login));
            return url;
        });
    }

    void Register(){
        AccessPage("Registro de estudiante","Completa tus datos para crear tu cuenta.",()=>{
            var fields=AccessGrid(true);
            var first=AccessField(fields,0,0,"Nombres");
            var last=AccessField(fields,1,0,"Apellidos");
            var rut=AccessField(fields,0,1,"RUT",false,accessRut);
            var email=AccessField(fields,1,1,"Correo");
            var invite=AccessField(fields,0,2,"Código de invitación, si te lo entregaron",false,"",2);
            var password=AccessField(fields,0,3,"Contraseña",true);
            var confirmation=AccessField(fields,1,3,"Confirmar contraseña",true);
            LabelText("Usa al menos 12 caracteres.");
            ShowPasswords(password,confirmation);
            AccessFeedback();
            AcceptButton=Button("Crear cuenta",()=>SubmitAccess(async ()=>{
                if(!AccessRequired(first,last,rut,email,password,confirmation))return;
                if(password.Text.Length<12||password.Text.Length>128){
                    SetAccessStatus("La contraseña debe tener entre 12 y 128 caracteres.",true);
                    password.Focus();return;
                }
                if(password.Text!=confirmation.Text){
                    SetAccessStatus("Las contraseñas deben coincidir.",true);
                    confirmation.Focus();return;
                }
                var payload=Map("first",first.Text.Trim(),"last",last.Text.Trim(),"rut",rut.Text.Trim(),
                    "email",email.Text.Trim(),"invite",invite.Text.Trim(),"password",password.Text,"confirm",confirmation.Text);
                string origin=server;
                var jar=cookies;
                var result=await Task.Run(()=>(D)Request(origin,jar,"register",payload));
                if(IsDisposed||rut.IsDisposed||cookies!=jar)return;
                accessRut=rut.Text.Trim();
                if(Flag(result,"pending")){
                    Login();
                    SetAccessStatus("Cuenta solicitada. Administración debe activar tu acceso.",false);
                    return;
                }
                try{
                    await SignIn(accessRut,password.Text);
                    accessRut="";
                }catch{
                    Login();
                    SetAccessStatus("Cuenta creada. Ingresa con tu RUT y contraseña.",false);
                }
            }));
            Quiet(Button("Volver al inicio de sesión",()=>{accessRut=rut.Text;Login();}));
            return first;
        });
    }
    async Task SignIn(string rut,string password){
        string origin=server;
        var jar=cookies;
        var account=await Task.Run(()=>{
            Request(origin,jar,"login",Map("rut",rut,"password",password));
            return (D)Request(origin,jar,"session");
        }).ConfigureAwait(false);
        OnUi(()=>{if(cookies==jar&&server==origin)Run(()=>OpenSession(account));});
    }

    void OpenSession(D account){
        var u=(D)account["user"];
        session=account;
        profile=S(u,"perfil");
        bool administrator=Flag(u,"system_admin");
        bool academicCoordinator=S(u,"role")=="catalogo";
        Clear(menu);menu.Controls.Add(new Label{AutoSize=true,Text=AppName,Font=new Font("Segoe UI Semibold",13,FontStyle.Bold),Margin=new Padding(6,12,3,22)});
        if(administrator){Button("Alumnos",StudentList,true);Button("Personas",People,true);}
        else if(academicCoordinator)Button("Solicitudes de malla",Reviews,true);
        else{Button("Hoy",Today,true);Button("Actividades",Home,true);Button("Calendario",Calendar,true);Button("Horario",Schedule,true);Button("Mi malla",Plan,true);if(Write())Button("Avisos",Inbox,true);}
        Button("Cerrar sesión",()=>{try{Api("logout",Map());}finally{cookies=new CookieContainer();Login();}},true);
        if(administrator){StudentList();return;}
        if(academicCoordinator){Reviews();return;}
        var owners=Rows(session["agendas"]);if(owners.Count==0){Page("Sin agendas asignadas");return;}owner=S(owners[0],"id");
        if(profile=="Estudiante"){
            var query=Query();
            Navigate("tu agenda",results=>{
                agenda=results[0];
                StartAlerts();
                notices=Rows(results[2]["items"]);
                if(Rows(results[1]["plan"]).Count==0)RenderPlan(results[1]);
                else RenderToday();
            },"agenda"+query,"plan"+query,"avisos");
        }else{if(Write())StartAlerts();Today();}
    }
    string Query(){if(String.IsNullOrEmpty(owner))throw new Exception("Falta una agenda asignada.");return "?owner="+Uri.EscapeDataString(owner);}
    bool Write(){return profile=="Estudiante"||profile=="Docente";}

    D Post(string op,params object[] args){var d=Map(args);d["owner"]=owner;return (D)Api(op,d);}
    void Plan(){
        var query=Query();
        Navigate("malla",results=>{agenda=results[0];RenderPlan(results[1]);},"agenda"+query,"plan"+query);
    }
    void RenderPlan(D result){
        Page("Mi malla");
        var selected=Rows(result["plan"]).FirstOrDefault();
        int semester=Convert.ToInt32(result["semester"]);
        LabelText(selected==null?"Elige tu carrera":S(selected,"name"),15);
        if(selected!=null)
            LabelText(S(selected,"institution")+" · "+S(selected,"version")+(semester>0?" · Semestre "+semester:""));
        if(Write())
            Button(selected==null?"Elegir carrera":"Cambiar carrera o cargar malla",()=>ChoosePlan(selected));
        var curriculum=Rows(result["courses"]);
        if(selected!=null && curriculum.Count==0)LabelText("Los ramos de esta malla están pendientes de carga.");
        if(semester>0){
            LabelText("Ramos del semestre "+semester,15);
            var enrolled=new HashSet<string>(Rows(result["enrolled"]).Select(row=>S(row,"course")));
            var subjects=curriculum.Where(row=>Convert.ToInt32(row["term"])==semester && enrolled.Contains(S(row,"id"))).ToList();
            if(subjects.Count==0)LabelText("Sin ramos agregados a este semestre.");
            foreach(var course in subjects)LabelText(S(course,"name"));
        }
        var previous=Rows(agenda["subjects"]);
        if(previous.Count>0)Quiet(Button("Todos mis ramos ("+previous.Count+")",()=>{
            Page("Todos mis ramos");
            foreach(var subject in previous)LabelText(S(subject,"name"));
            Quiet(Button("Volver a Mi malla",Plan));
        }));
        Quiet(Button("Explorar carreras y sedes",Offers));
    }
    void ChoosePlan(D current){
        var plans=Rows(Api("planes"));
        Page("Elegir carrera");
        var institution=Choice("Institución",plans.Select(p=>S(p,"institution")).Distinct());
        var career=Choice("Carrera",new string[0]);
        var version=Choice("Malla",new string[0]);
        var versionLabel=body.Controls[body.Controls.IndexOf(version)-1];
        var message=new Label{AutoSize=true,Margin=new Padding(3,10,3,8)};
        body.Controls.Add(message);
        var versions=new List<D>();
        var save=Button("Guardar carrera y ramos",()=>{
            Post("perfil","institution",institution.Text,"career",career.Text,"plan",S(versions[version.SelectedIndex],"id"),"load_all",true);
            Plan();
        });
        Quiet(Button("Volver",Plan));
        Action preview=()=>{
            save.Enabled=false;
            int count=Rows(((D)Api("malla?plan="+Uri.EscapeDataString(S(versions[version.SelectedIndex],"id"))))["courses"]).Count;
            message.Text=count>0?"Se agregarán los "+count+" ramos disponibles de esta malla.":"Malla pendiente. Puedes guardar la carrera.";
            save.Enabled=true;
        };
        Action loadVersions=()=>{
            var matches=plans.Where(p=>S(p,"institution")==institution.Text&&S(p,"name")==career.Text).ToList();
            versions=matches.Where(p=>Flag(p,"has_courses")).ToList();
            if(versions.Count==0)versions=matches.Take(1).ToList();
            Fill(version,versions.Select(p=>S(p,"version")));
            int selected=versions.FindIndex(p=>S(p,"id")==S(current,"id"));
            if(selected>=0)version.SelectedIndex=selected;
            version.Visible=versionLabel.Visible=versions.Count>1;
            preview();
        };
        Action<bool> loadCareers=preselect=>{
            Fill(career,plans.Where(p=>S(p,"institution")==institution.Text).Select(p=>S(p,"name")).Distinct());
            if(preselect && current!=null)career.SelectedItem=S(current,"name");
            loadVersions();
        };
        if(current!=null)institution.SelectedItem=S(current,"institution");
        loadCareers(true);
        institution.SelectionChangeCommitted+=(o,e)=>Run(()=>loadCareers(false));
        career.SelectionChangeCommitted+=(o,e)=>Run(loadVersions);
        version.SelectionChangeCommitted+=(o,e)=>Run(preview);
    }
    void Home(){Navigate("actividades",data=>{agenda=data[0];RenderActivities();},"agenda"+Query());}
    void RenderActivities(){
        Page("Actividades");
        var owners=Rows(session["agendas"]);
        if(owners.Count>1){
            var who=Choice("Agenda",owners.Select(x=>S(x,"name")));
            who.SelectedIndex=owners.FindIndex(x=>S(x,"id")==owner);
            who.SelectionChangeCommitted+=(x,y)=>Run(()=>{owner=S(owners[who.SelectedIndex],"id");Home();});
        }
        Quiet(Button(Write()?"Exportar / importar":"Exportar",Files));
        if(Write())Button("Nueva actividad",()=>Editor(null));
        var filter=Choice("Ver",new[]{"Pendientes","Cerradas","Papelera"});
        var query=Field("Buscar actividad");
        var empty=new Label{AutoSize=true,MaximumSize=new Size(ContentWidth(),0),Margin=new Padding(3,8,3,4)};
        var list=new ListBox{Width=Math.Min(680,ContentWidth()),Height=175,HorizontalScrollbar=true,AccessibleName="Actividades encontradas"};
        body.Controls.Add(empty);
        body.Controls.Add(list);
        var shown=new List<D>();
        Action open=()=>{if(list.SelectedIndex>=0)Detail(shown[list.SelectedIndex],filter.SelectedIndex==2);};
        var detail=Button("Ver detalle",open);
        list.DoubleClick+=(x,y)=>Run(open);
        list.SelectedIndexChanged+=(x,y)=>detail.Enabled=list.SelectedIndex>=0;
        Action search=()=>{
            bool trash=filter.SelectedIndex==2,closed=filter.SelectedIndex==1;
            shown=Rows(agenda[trash?"trash":"activities"]).Where(a=>(trash||Flag(a,"completed")==closed)
                &&S(a,"title").IndexOf(query.Text,StringComparison.CurrentCultureIgnoreCase)>=0).OrderBy(a=>S(a,"due")).ToList();
            body.SuspendLayout();
            list.BeginUpdate();
            try{
                list.Items.Clear();
                foreach(var a in shown)list.Items.Add(S(a,"due").Replace('T',' ')+"   "+S(a,"title"));
                list.Visible=shown.Count>0;
                empty.Visible=shown.Count==0;
                empty.Text=query.Text.Length==0?"Sin actividades en esta vista.":"No hay actividades que coincidan con la búsqueda.";
                list.SelectedIndex=shown.Count>0?0:-1;
                detail.Enabled=list.SelectedIndex>=0;
            }finally{list.EndUpdate();body.ResumeLayout(true);}
        };
        filter.SelectedIndexChanged+=(x,y)=>search();query.TextChanged+=(x,y)=>search();search();
    }
    void Detail(D a,bool deleted){Page(S(a,"title"));LabelText(S(a,"type")+" · "+S(a,"due")+" · Prioridad "+S(a,"priority"));LabelText(S(a,"description"));if(Write()){
        if(!deleted&&!Flag(a,"completed"))Button("Editar actividad",()=>Editor(a));var reason=Field("Motivo del cambio");
        Action<string> transition=action=>{Post("change","action",action,"id",S(a,"id"),"revision",a["revision"],"token",Guid.NewGuid().ToString(),"reason",reason.Text);Home();};
        if(deleted)Button("Restaurar",()=>transition("restore"));else{bool closed=Flag(a,"completed");Button(closed?"Reabrir":"Cerrar actividad",()=>transition(closed?"reopen":"complete"));Button("Mover a papelera",()=>transition("trash"));}}
        LabelText("Historial",14);foreach(var h in Rows(agenda["history"]).Where(x=>S(x,"recordId")==S(a,"id")))LabelText(S(h,"at")+" · "+S(h,"action")+"  "+S(h,"reason"));}
    List<D> ActivitySubjects(D plan){
        if(plan.ContainsKey("activity_subjects"))return Rows(plan["activity_subjects"]);
        return Rows(agenda["subjects"]).Select(s=>Map("subject",S(s,"id"),"name",S(s,"name"))).ToList();
    }
    void Editor(D activity){
        Navigate(activity==null?"nueva actividad":"edición",data=>RenderEditor(activity,data[0]),"plan"+Query());
    }
    void RenderEditor(D activity,D plan){
        var subjects=ActivitySubjects(plan);
        if(activity!=null && !subjects.Any(s=>S(s,"subject")==S(activity,"subject"))){
            var old=Rows(agenda["subjects"]).FirstOrDefault(s=>S(s,"id")==S(activity,"subject"));
            if(old!=null)subjects.Insert(0,Map("subject",S(old,"id"),"name",S(old,"name")));
        }
        if(subjects.Count==0){Plan();return;}
        Page(activity==null?"Nueva actividad":"Editar actividad");
        var title=Field("Título",false,S(activity,"title"));
        var subject=Choice("Ramo",subjects.Select(s=>S(s,"name")+(S(s,"term")==""?"":" · Semestre "+S(s,"term"))));
        subject.SelectedIndex=activity==null?-1:subjects.FindIndex(s=>S(s,"subject")==S(activity,"subject"));
        var kind=Choice("Tipo",new[]{"Prueba","Control","Trabajo","Presentación","Proyecto","Otra"});
        var priority=Choice("Prioridad",new[]{"Media","Alta","Baja"});
        LabelText("Fecha y hora de entrega (Santiago)");
        var date=new DateAndTime("entrega",activity==null?SantiagoNow().Date.AddDays(1).AddHours(9):DateTime.Parse(S(activity,"due")));
        body.Controls.Add(date);
        if(activity!=null){
            kind.SelectedItem=S(activity,"type");
            priority.SelectedItem=S(activity,"priority");
        }
        var description=Field("Descripción (opcional)",false,S(activity,"description"));
        var alarmEnabled=new CheckBox{Text="Activar aviso",AutoSize=true,Checked=activity==null||Flag(activity,"alarm_enabled")};
        body.Controls.Add(alarmEnabled);
        DateTime savedReminder;
        string recorded=S(activity,"reminder_local");
        if(recorded=="")recorded=S(activity,"reminder");
        bool followDue=!DateTime.TryParse(recorded,out savedReminder)||!alarmEnabled.Checked;
        var reminder=new DateAndTime("aviso",followDue?date.Value:savedReminder);
        var reminderGroup=EditorGroup(new Label{Text="Fecha y hora del aviso (Santiago)",AutoSize=true},reminder);
        var warning=new Label{AutoSize=true,Tag="error",MaximumSize=new Size(ContentWidth(),0),Margin=new Padding(3,4,3,4)};
        body.Controls.Add(reminderGroup);body.Controls.Add(warning);
        bool settingReminder=false;
        Func<string> alarmError=()=>!alarmEnabled.Checked?"":Santiago.IsInvalidTime(reminder.Value)?
            "Esa hora no existe en Santiago por el cambio de hora.":reminder.Value>date.Value?
            "El aviso debe ser anterior o igual a la entrega.":"";
        Action refreshReminder=()=>{
            reminderGroup.Visible=alarmEnabled.Checked;
            warning.Text=alarmError();
            warning.Visible=warning.Text.Length>0;
        };
        alarmEnabled.CheckedChanged+=(x,y)=>refreshReminder();
        date.ValueChanged+=(x,y)=>{
            if(followDue){settingReminder=true;try{reminder.Value=date.Value;}finally{settingReminder=false;}}
            refreshReminder();
        };
        reminder.ValueChanged+=(x,y)=>{if(!settingReminder){followDue=false;refreshReminder();}};
        refreshReminder();
        var reason=activity==null?null:Field("Motivo de la edición");
        ArrangeEditor(title,subject,kind,priority,description);
        Button("Guardar actividad",()=>{
            if(subject.SelectedIndex<0)throw new Exception("Selecciona un ramo.");
            string invalid=alarmError();
            if(invalid!="")throw new Exception(invalid);
            var choice=subjects[subject.SelectedIndex];
            Post("change","action",activity==null?"new-activity":"edit-activity",
                "id",S(activity,"id"),"revision",activity==null?0:activity["revision"],"token",Guid.NewGuid().ToString(),
                "subject",S(choice,"subject"),"course",S(choice,"course"),"title",title.Text,
                "due",date.Value.ToString("yyyy-MM-ddTHH:mm"),"type",kind.Text,"priority",priority.Text,
                "description",description.Text,"alarm_enabled",alarmEnabled.Checked,
                "reminder",alarmEnabled.Checked?reminder.Value.ToString("yyyy-MM-ddTHH:mm"):"","reason",reason==null?"":reason.Text);
            Home();
        });
        Quiet(Button("Volver a actividades",Home));
    }
    void Calendar(){Navigate("calendario",data=>{agenda=data[0];RenderMonth(SantiagoNow().Date);},"agenda"+Query());}
    void RenderMonth(DateTime day,bool focusDay=false){
        Page("Calendario");var first=new DateTime(day.Year,day.Month,1);
        var activities=Rows(agenda["activities"]).ToLookup(a=>S(a,"due").Split('T')[0]);
        var classes=Rows(agenda["slots"]).ToLookup(s=>Convert.ToInt32(s["day"]));
        var culture=new System.Globalization.CultureInfo("es-CL");
        var monthTitle=first.ToString("MMMM yyyy",new System.Globalization.CultureInfo("es-CL"));LabelText(monthTitle,15);
        var strip=new FlowLayoutPanel{AutoSize=true,WrapContents=false};body.Controls.Add(strip);
        foreach(int offset in new[]{-1,0,1}){int step=offset;var b=new RoundedButton{AutoSize=true,Text=step<0?"Anterior":step>0?"Siguiente":"Hoy",FlatStyle=FlatStyle.Flat};b.Click+=(s,e)=>Run(()=>RenderMonth(step==0?SantiagoNow().Date:first.AddMonths(step)));strip.Controls.Add(b);Quiet(b);}
        int start=((int)first.DayOfWeek+6)%7, daysInMonth=DateTime.DaysInMonth(day.Year,day.Month);
        int weeks=(start+daysInMonth+6)/7;
        var grid=new TableLayoutPanel{ColumnCount=7,RowCount=weeks+1,Width=Math.Max(296,Math.Min(750,ContentWidth())),
            Height=26+weeks*46,CellBorderStyle=TableLayoutPanelCellBorderStyle.Single};
        grid.SuspendLayout();
        for(int i=0;i<7;i++)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/7));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute,24));for(int i=0;i<weeks;i++)grid.RowStyles.Add(new RowStyle(SizeType.Percent,100f/weeks));
        string[] days={"Lu","Ma","Mi","Ju","Vi","Sá","Do"};for(int i=0;i<7;i++)grid.Controls.Add(new Label{Text=days[i],Dock=DockStyle.Fill,TextAlign=ContentAlignment.MiddleCenter},i,0);
        for(int i=1;i<=daysInMonth;i++){
            DateTime value=first.AddDays(i-1);int pos=start+i-1;
            int lessons=classes[pos%7+1].Count(),events=activities[value.ToString("yyyy-MM-dd",culture)].Count();
            var b=new CalendarDayButton{Text=i.ToString(),Lessons=lessons,HasActivity=events>0,
                Dock=DockStyle.Fill,Margin=Padding.Empty,FlatStyle=FlatStyle.Flat,
                AccessibleName=value.ToString("D",culture)+" · "+lessons+" clases · "+events+" actividades"};
            b.FlatAppearance.BorderSize=0;b.Tag=value==day.Date?"primary":"secondary";
            b.Click+=(s,e)=>Run(()=>RenderMonth(value,true));grid.Controls.Add(b,pos%7,pos/7+1);
            if(focusDay&&value==day.Date)pageFocus=b;
        }
        grid.ResumeLayout(true);
        body.Controls.Add(grid);
        LabelText(day.ToString("dddd d 'de' MMMM",culture),15);
        var lessonsToday=classes[((int)day.DayOfWeek+6)%7+1].OrderBy(s=>S(s,"start")).ToList();
        var eventsToday=activities[day.ToString("yyyy-MM-dd",culture)].OrderBy(a=>S(a,"due")).ToList();
        if(lessonsToday.Count==0&&eventsToday.Count==0)LabelText("Sin clases ni actividades.");
        if(lessonsToday.Count>0){
            LabelText("Clases",13);
            foreach(var lesson in lessonsToday)LabelText(S(lesson,"start")+" – "+S(lesson,"finish")+" · "+S(lesson,"name"));
        }
        if(eventsToday.Count>0){
            LabelText("Actividades",13);
            foreach(var a in eventsToday)Quiet(Button(S(a,"due").Substring(11)+"   "+S(a,"title"),()=>Detail(a,false)));
        }
    }
    void Schedule(){Navigate("horario",data=>{agenda=data[0];RenderSchedule();},"agenda"+Query());}
    void RenderSchedule(){Page("Horario de clases");var days=new[]{"Lunes","Martes","Miércoles","Jueves","Viernes","Sábado","Domingo"};var slots=Rows(agenda["slots"]);
        var list=new ListBox{Width=Math.Min(680,ContentWidth()),HorizontalScrollbar=true,BorderStyle=BorderStyle.FixedSingle,
            DrawMode=DrawMode.OwnerDrawFixed,ItemHeight=Math.Max(28,Font.Height+10),AccessibleName="Clases del horario"};
        list.Height=list.ItemHeight*Math.Max(2,Math.Min(8,slots.Count))+SystemInformation.HorizontalScrollBarHeight+2;
        list.Items.AddRange(slots.Select(s=>days[Convert.ToInt32(s["day"])-1]+"  "+S(s,"start")+"–"+S(s,"finish")+"   "+S(s,"name")).Cast<object>().ToArray());
        list.HorizontalExtent=list.Items.Cast<string>().Select(text=>TextRenderer.MeasureText(text,Font).Width+24).DefaultIfEmpty(0).Max();
        list.DrawItem+=(s,e)=>DrawScheduleRow(list,e);
        body.Controls.Add(list);
        if(slots.Count==0)LabelText("Todavía no hay clases en este horario.");
        if(!Write())return;
        Action<D> edit=s=>{var subs=Rows(agenda["subjects"]);if(subs.Count==0){Plan();return;}Page("Clase");var day=Choice("Día",days);var subject=Choice("Ramo",subs.Select(x=>S(x,"name")));if(s!=null){day.SelectedIndex=Convert.ToInt32(s["day"])-1;subject.SelectedIndex=subs.FindIndex(x=>S(x,"id")==S(s,"subject"));}
            var start=Field("Inicio (HH:mm)",false,s==null?"09:00":S(s,"start"));var end=Field("Término (HH:mm)",false,s==null?"10:30":S(s,"finish"));Button("Guardar clase",()=>{Post("slot","id",s==null?null:s["id"],"revision",s==null?0:s["revision"],"day",day.SelectedIndex+1,"subject",S(subs[subject.SelectedIndex],"id"),"start",start.Text,"finish",end.Text);Schedule();});};
        if(Rows(agenda["subjects"]).Count==0)Button("Elegir mis ramos",Plan);
        else Button("Agregar clase",()=>edit(null));
        Action open=()=>{if(list.SelectedIndex>=0)edit(slots[list.SelectedIndex]);};
        var editButton=Button("Editar clase seleccionada",open);
        editButton.Enabled=false;
        list.SelectedIndexChanged+=(x,y)=>editButton.Enabled=list.SelectedIndex>=0;
        list.DoubleClick+=(x,y)=>Run(open);
    }
    void Offers(){Page("Oferta académica");Quiet(Button("Directorio de carreras",DirectoryView));var query=Field("Carrera o sede");var list=new ListBox{Width=550,Height=210,HorizontalScrollbar=true};body.Controls.Add(list);List<D> found=null;int offset=0;string search="";
        Action load=()=>{found=Rows(Api("ofertas?q="+Uri.EscapeDataString(search)+"&offset="+offset));list.Items.Clear();foreach(var r in found)list.Items.Add(S(r,"career")+" · "+S(r,"institution")+" · "+S(r,"campus"));if(found.Count>0)list.SelectedIndex=0;};
        Button("Buscar",()=>{offset=0;search=query.Text;load();});Button("Anterior",()=>{offset=Math.Max(0,offset-50);load();});Button("Siguiente",()=>{if(found.Count==50){offset+=50;load();}});if(Write())Button("Solicitar revisión de malla",()=>{if(list.SelectedIndex>=0){Post("review","offer",found[list.SelectedIndex]["id"]);MessageBox.Show("Solicitud registrada.");}});load();}
    void DirectoryView(){
        Page("Directorio de carreras");var items=Rows(Api("carreras"));var search=Field("Buscar carrera o institución");
        var list=new ListBox{Width=520,Height=235,HorizontalScrollbar=true};body.Controls.Add(list);List<D> shown=null;
        Action filter=()=>{shown=items.Where(x=>(S(x,"name")+" "+String.Join(" ",(object[])x["labels"])).IndexOf(search.Text,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();list.Items.Clear();foreach(var x in shown)list.Items.Add(S(x,"name")+"  ·  "+String.Join(" / ",(object[])x["labels"]));if(shown.Count>0)list.SelectedIndex=0;};
        search.TextChanged+=(s,e)=>filter();filter();Action<string> open=url=>{Uri u;if(Uri.TryCreate(url,UriKind.Absolute,out u)&&u.Scheme=="https")System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(u.AbsoluteUri){UseShellExecute=true});};
        Button("Abrir ficha oficial",()=>{if(list.SelectedIndex>=0)open(S(shown[list.SelectedIndex],"url"));});
        Button("Ver mallas publicadas",()=>{if(list.SelectedIndex<0)return;var x=shown[list.SelectedIndex];Page(S(x,"name"));var m=(object[])x["mallas"];if(m.Length==0)LabelText("Consulta la ficha oficial para revisar el plan.");foreach(var v in m){var url=Convert.ToString(v);Button("Abrir malla "+(Array.IndexOf(m,v)+1),()=>open(url));}Quiet(Button("Volver al directorio",DirectoryView));});
    }
    void Reviews(){Page("Solicitudes de malla");var all=Rows(Api("reviews"));if(all.Count==0){LabelText("No hay solicitudes de revisión.");return;}var sel=Choice("Solicitud",all.Select(x=>S(x,"institution")+" · "+S(x,"career")+" · "+S(x,"resolution")));var decision=Field("Resultado de la revisión");Button("Registrar decisión",()=>{Api("resolve",Map("id",all[sel.SelectedIndex]["id"],"decision",decision.Text));Reviews();});}
    void People(){Navigate("personas",data=>RenderPeople(data[0]),"admin");}
    void RenderPeople(D payload){
        Page("Comunidad académica");var all=Rows(payload["accounts"]);
        Button("Invitar estudiante",()=>{Page("Invitación de registro");var rut=Field("RUT del estudiante");
            Button("Generar invitación",()=>{var result=(D)Api("admin",Map("action","invite","rut",rut.Text));var code=Field("Invitación válida durante 24 horas",false,S(result,"code"));code.ReadOnly=true;code.SelectAll();code.Focus();});Quiet(Button("Volver a personas",People));});
        LabelText("Personas  ·  "+all.Count,15);var query=Field("Buscar por nombre, RUT o perfil");
        var grid=new DataGridView{Width=Math.Min(770,Math.Max(350,body.Width-80)),Height=240,BackgroundColor=Paper,
            ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,
            AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,SelectionMode=DataGridViewSelectionMode.FullRowSelect,
            MultiSelect=false,BorderStyle=BorderStyle.None,EnableHeadersVisualStyles=false};
        foreach(var h in new[]{"Nombre","RUT","Perfil","Estado"})grid.Columns.Add(h,h);
        grid.DefaultCellStyle.BackColor=Paper;grid.DefaultCellStyle.ForeColor=TextColor;grid.ColumnHeadersDefaultCellStyle.BackColor=FieldColor;
        grid.ColumnHeadersDefaultCellStyle.ForeColor=TextColor;grid.GridColor=Line;body.Controls.Add(grid);
        var role=Choice("Perfil de la persona seleccionada",roles.Take(4));string[] keys={"estudiante","jefe","consulta","catalogo"};
        Func<D> selected=()=>grid.CurrentRow==null?null:grid.CurrentRow.Tag as D;
        Action load=()=>{grid.Rows.Clear();foreach(var r in all){int ix=Array.IndexOf(keys,Flag(r,"jefe")?"jefe":S(r,"role"));string name=Flag(r,"system_admin")?"Administrador":roles[ix];
            if((S(r,"name")+" "+S(r,"rut")+" "+name).IndexOf(query.Text,StringComparison.CurrentCultureIgnoreCase)<0)continue;
            int n=grid.Rows.Add(S(r,"name"),S(r,"rut"),name,S(r,"status"));grid.Rows[n].Tag=r;}};
        Action<string> change=act=>{var r=selected();if(r==null||Flag(r,"system_admin"))throw new Exception("Selecciona una cuenta que puedas modificar.");
            if(MessageBox.Show("¿Confirmar el cambio para "+S(r,"name")+"?","Personas",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            string operation=act=="toggle"?(Flag(r,"blocked")||S(r,"status")=="Bloqueo temporal"?"activate":"block"):act;
            if(act=="toggle" && S(r,"role")=="estudiante" && !Flag(r,"jefe")){StudentCard(S(r,"id"));return;}
            Api("admin",Map("action",operation,"target",r["id"],"role",keys[role.SelectedIndex]));People();};
        var assign=Button("Asignar perfil",()=>change("role"));
        var access=Button("Activar / desactivar acceso",()=>change("toggle"));
        Quiet(access);
        Action sync=()=>{
            var r=selected();
            bool manageable=r!=null&&!Flag(r,"system_admin");
            role.Enabled=assign.Enabled=access.Enabled=manageable;
            role.SelectedIndex=manageable?Array.IndexOf(keys,Flag(r,"jefe")?"jefe":S(r,"role")):-1;
        };
        grid.SelectionChanged+=(x,y)=>sync();query.TextChanged+=(x,y)=>{load();sync();};load();sync();
    }
    void Files(){Page("Exportar e importar");Action<string,string> save=(op,ext)=>{using(var dialog=new SaveFileDialog{FileName="agenda."+ext,Filter=ext.ToUpper()+"|*."+ext}){if(dialog.ShowDialog(this)!=DialogResult.OK)return;var result=Api(op+Query());File.WriteAllText(dialog.FileName,result is string?(string)result:json.Serialize(result),Encoding.UTF8);}};
        Button("Calendario (.ics)",()=>save("ics","ics"));Button("Actividades (.csv)",()=>save("export.csv","csv"));Button("Respaldo (.json)",()=>save("backup","json"));
        if(Write())Button("Importar respaldo",()=>{using(var dialog=new OpenFileDialog{Filter="Respaldo de agenda|*.json"}){if(dialog.ShowDialog(this)!=DialogResult.OK)return;var blob=json.DeserializeObject(File.ReadAllText(dialog.FileName));var preview=Post("import","preview",true,"backup",blob);if(MessageBox.Show("¿Importar "+S(preview,"count")+" actividades nuevas?","Importación",MessageBoxButtons.YesNo)==DialogResult.Yes){Post("import","backup",blob);Home();}}});}
}
}
