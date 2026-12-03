using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D = System.Collections.Generic.Dictionary<string,object>;

namespace Academia {
public class Agenda : Form {
    readonly FlowLayoutPanel body=new FlowLayoutPanel(), menu=new FlowLayoutPanel();
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    CookieContainer cookies=new CookieContainer();
    string server,owner,profile;
    readonly string config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Academia","servidor.txt");
    D session,agenda;
    readonly Color ink=Color.FromArgb(23,49,76), blue=Color.FromArgb(31,83,143);
    static readonly string[] roles={"Estudiante","Docente","Tutor académico","Coordinación académica","Administrador"};
    [STAThread] public static void Main(){Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new Agenda());}
    public Agenda(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        server=File.Exists(config)?File.ReadAllText(config).Trim():"http://127.0.0.1:8765";
        Text="Academia | Agenda académica"; Size=new Size(940,730); MinimumSize=new Size(660,490);StartPosition=FormStartPosition.CenterScreen;
        Font=new Font("Segoe UI",10);ForeColor=ink;BackColor=Color.FromArgb(246,249,252);
        body.Dock=DockStyle.Fill;body.AutoScroll=true;body.Padding=new Padding(26,15,10,20);
        menu.Dock=DockStyle.Left;menu.Width=172;menu.BackColor=Color.FromArgb(226,237,248);menu.Padding=new Padding(9,20,4,8);
        foreach(var panel in new[]{menu,body}){panel.FlowDirection=FlowDirection.TopDown;panel.WrapContents=false;}
        Controls.Add(body);Controls.Add(menu);Login();
    }
    static D Map(params object[] args){var d=new D();for(int i=0;i<args.Length;i+=2)d[(string)args[i]]=args[i+1];return d;}
    static string S(D d,string k){return d!=null&&d.ContainsKey(k)?Convert.ToString(d[k]):"";}
    static bool Flag(D d,string k){return d.ContainsKey(k)&&Convert.ToBoolean(d[k]);}
    static List<D> Rows(object o){return ((object[])o).Cast<D>().ToList();}
    static void Clear(Control c){while(c.Controls.Count>0)c.Controls[0].Dispose();}
    object Api(string path,D payload=null){
        var req=(HttpWebRequest)WebRequest.Create(server+"/api/"+path);
        req.CookieContainer=cookies;req.Timeout=8000;req.ReadWriteTimeout=8000;req.AllowAutoRedirect=false;
        if(payload!=null){req.Method="POST";req.ContentType="application/json; charset=utf-8";req.Headers["X-Agenda-Request"]="agenda";req.Headers["Origin"]=server;
            byte[] bytes=Encoding.UTF8.GetBytes(json.Serialize(payload));using(var stream=req.GetRequestStream())stream.Write(bytes,0,bytes.Length);}
        try{using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream())){string text=reader.ReadToEnd();if(path.StartsWith("ics?")||path.StartsWith("export.csv?"))return text;return json.DeserializeObject(text);}}
        catch(WebException ex){if(ex.Response==null)throw new Exception("No se pudo conectar. Revisa la dirección en Servidor y que el servicio esté iniciado.");
            using(var response=ex.Response)using(var reader=new StreamReader(response.GetResponseStream())){string raw=reader.ReadToEnd();D err=null;try{err=json.DeserializeObject(raw) as D;}catch(ArgumentException){}throw new Exception(err==null?"El servidor no reconoció la solicitud.":S(err,"error"));}}
    }
    void Run(Action a){try{UseWaitCursor=true;a();}catch(Exception e){MessageBox.Show(this,e.Message,"Academia",MessageBoxButtons.OK,MessageBoxIcon.Information);}finally{UseWaitCursor=false;}}
    void Page(string title){Clear(body);LabelText(title,21);}
    void LabelText(string text,int size=10){body.Controls.Add(new Label{Text=text,AutoSize=true,MaximumSize=new Size(585,0),Font=new Font("Segoe UI",size,size>12?FontStyle.Bold:FontStyle.Regular),Margin=new Padding(3,8,3,4)});}
    TextBox Field(string label,bool secret=false,string value=""){LabelText(label);var t=new TextBox{Width=360,Text=value,UseSystemPasswordChar=secret};body.Controls.Add(t);return t;}
    ComboBox Choice(string label,IEnumerable<string> values){LabelText(label);var c=new ComboBox{Width=385,DropDownStyle=ComboBoxStyle.DropDownList};body.Controls.Add(c);Fill(c,values);return c;}
    static void Fill(ComboBox c,IEnumerable<string> values){c.Items.Clear();c.Items.AddRange(values.Cast<object>().ToArray());if(c.Items.Count>0)c.SelectedIndex=0;}
    Button Button(string text,Action a,bool side=false){var b=new Button{Text=text,AutoSize=true,MinimumSize=new Size(side?145:115,32),FlatStyle=FlatStyle.Flat,ForeColor=side?ink:Color.White,BackColor=side?menu.BackColor:blue,Margin=new Padding(3,5,3,3)};b.FlatAppearance.BorderSize=0;b.Click+=(x,y)=>Run(a);(side?menu:body).Controls.Add(b);return b;}
    void Login(){
        session=null;profile=null;owner=null;agenda=null;Clear(menu);Button("Inicio",Login,true);Button("Servidor",Settings,true);
        Page("Iniciar sesión");var role=Choice("Perfil académico",roles);var rut=Field("RUT");var pass=Field("Contraseña",true);
        AcceptButton=Button("Ingresar",()=>SignIn(rut.Text,pass.Text,role.Text));Button("Crear cuenta de estudiante",Register);
    }
    void Settings(){Page("Conexión al servidor");var url=Field("Dirección del servidor",false,server);
        Button("Probar y guardar",()=>{Uri u;if(!Uri.TryCreate(url.Text.Trim(),UriKind.Absolute,out u)||!(u.Scheme=="https"||(u.Scheme=="http"&&u.IsLoopback))||u.AbsolutePath!="/"||u.UserInfo!=""||u.Query!=""||u.Fragment!="")throw new Exception("Usa el origen HTTPS del servidor, o HTTP en localhost.");
            var origin=u.GetLeftPart(UriPartial.Authority);var req=(HttpWebRequest)WebRequest.Create(origin+"/health");req.Timeout=8000;req.AllowAutoRedirect=false;
            using(var res=req.GetResponse())using(var r=new StreamReader(res.GetResponseStream())){var health=json.DeserializeObject(r.ReadToEnd()) as D;if(S(health,"estado")!="disponible")throw new Exception("La API de Academia no está disponible.");}
            Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllText(config,origin);server=origin;cookies=new CookieContainer();Login();});}
    void Register(){Page("Crear cuenta de estudiante");var name=Field("Nombres");var last=Field("Apellidos");var rut=Field("RUT");var mail=Field("Correo");var inv=Field("Invitación (opcional)");var pass=Field("Contraseña (mínimo 12 caracteres)",true);var confirm=Field("Confirmar contraseña",true);
        Button("Crear cuenta",()=>{var r=(D)Api("register",Map("first",name.Text,"last",last.Text,"rut",rut.Text,"email",mail.Text,"invite",inv.Text,"password",pass.Text,"confirm",confirm.Text));if(Flag(r,"pending")){Login();LabelText("Registro pendiente de activación.");}else SignIn(rut.Text,pass.Text,"Estudiante");});}
    void SignIn(string rut,string pw,string role){Api("login",Map("rut",rut,"password",pw,"perfil",role));session=(D)Api("session");var u=(D)session["user"];profile=S(u,"perfil");Clear(menu);menu.Controls.Add(new Label{AutoSize=true,MaximumSize=new Size(145,0),Text=S(u,"name")+"\n"+profile});
        if(profile=="Administrador")Button("Personas",People,true);
        else if(profile=="Coordinación académica")Button("Solicitudes de malla",Reviews,true);
        else{Button("Mi agenda",Home,true);Button("Calendario",Calendar,true);Button("Horario",Schedule,true);Button("Carrera y ramos",Plan,true);Button("Buscar oferta",Offers,true);Button("Exportar / importar",Files,true);}
        Button("Cerrar sesión",()=>{try{Api("logout",Map());}finally{cookies=new CookieContainer();Login();}},true);
        if(profile=="Administrador"){People();return;}if(profile=="Coordinación académica"){Reviews();return;}
        var owners=Rows(session["agendas"]);if(owners.Count==0){Page("Sin agendas asignadas");return;}owner=S(owners[0],"id");
        if(profile=="Estudiante"&&Rows(((D)Api("plan"+Query()))["plan"]).Count==0)Plan();else Home();
    }
    string Query(){if(String.IsNullOrEmpty(owner))throw new Exception("Falta una agenda asignada.");return "?owner="+Uri.EscapeDataString(owner);}
    bool Write(){return profile=="Estudiante"||profile=="Docente";}
    void RefreshAgenda(){agenda=(D)Api("agenda"+Query());}
    D Post(string op,params object[] args){var d=Map(args);d["owner"]=owner;return (D)Api(op,d);}
    void Plan(){var p=(D)Api("plan"+Query());RefreshAgenda();Page("Carrera y ramos");var assigned=Rows(p["plan"]);LabelText(assigned.Count==0?"Elige tu carrera para comenzar.":S(assigned[0],"institution")+" · "+S(assigned[0],"name"));
        foreach(var s in Rows(agenda["subjects"]))LabelText(S(s,"name"));if(!Write())return;
        Button("Elegir carrera y plan",()=>{var all=Rows(Api("planes"));Page("Elegir carrera y plan");var ins=Choice("Institución",all.Select(x=>S(x,"institution")).Distinct());var career=Choice("Carrera",new string[0]);var version=Choice("Plan",new string[0]);List<D> options=null;
            Action versions=()=>{options=all.Where(x=>S(x,"institution")==ins.Text&&S(x,"name")==career.Text).ToList();Fill(version,options.Select(x=>S(x,"version")));};
            Action careers=()=>{Fill(career,all.Where(x=>S(x,"institution")==ins.Text).Select(x=>S(x,"name")).Distinct());versions();};ins.SelectedIndexChanged+=(x,y)=>careers();career.SelectedIndexChanged+=(x,y)=>versions();careers();
            Button("Guardar selección",()=>{Post("perfil","institution",ins.Text,"career",career.Text,"plan",S(options[version.SelectedIndex],"id"));Plan();});});
        if(assigned.Count==0)return;var courses=Rows(p["courses"]);if(courses.Count>0){var c=Choice("Ramos de la malla",courses.Select(x=>S(x,"name")));Button("Inscribir ramo",()=>{Post("enroll","course",S(courses[c.SelectedIndex],"id"));Plan();});}
        var personal=Field("Ramo personal");Button("Agregar ramo",()=>{Post("subject","name",personal.Text);Plan();});}
    void Home(){RefreshAgenda();Page("Mi agenda");var owners=Rows(session["agendas"]);if(owners.Count>1){var who=Choice("Agenda",owners.Select(x=>S(x,"name")));who.SelectedIndex=owners.FindIndex(x=>S(x,"id")==owner);who.SelectedIndexChanged+=(x,y)=>Run(()=>{owner=S(owners[who.SelectedIndex],"id");Home();});}
        if(Write())Button("Nueva actividad",()=>Editor(null));var filter=Choice("Ver",new[]{"Pendientes","Cerradas","Papelera"});var query=Field("Buscar actividad");
        var list=new ListBox{Width=535,Height=175};body.Controls.Add(list);List<D> shown=null;
        Action search=()=>{shown=Rows(agenda[filter.SelectedIndex==2?"trash":"activities"]).Where(a=>(filter.SelectedIndex==2||Flag(a,"completed")==(filter.SelectedIndex==1))&&S(a,"title").IndexOf(query.Text,StringComparison.CurrentCultureIgnoreCase)>=0).OrderBy(a=>S(a,"due")).ToList();list.Items.Clear();foreach(var a in shown)list.Items.Add(S(a,"due").Replace('T',' ')+"   "+S(a,"title"));if(shown.Count>0)list.SelectedIndex=0;};filter.SelectedIndexChanged+=(x,y)=>search();query.TextChanged+=(x,y)=>search();search();
        Action detail=()=>{if(list.SelectedIndex>=0)Detail(shown[list.SelectedIndex],filter.SelectedIndex==2);};Button("Ver detalle",detail);list.DoubleClick+=(x,y)=>Run(detail);}
    void Detail(D a,bool deleted){Page(S(a,"title"));LabelText(S(a,"type")+" · "+S(a,"due")+" · Prioridad "+S(a,"priority"));LabelText(S(a,"description"));if(Write()){
        if(!deleted&&!Flag(a,"completed"))Button("Editar actividad",()=>Editor(a));var reason=Field("Motivo del cambio");
        Action<string> transition=action=>{Post("change","action",action,"id",S(a,"id"),"revision",a["revision"],"token",Guid.NewGuid().ToString(),"reason",reason.Text);Home();};
        if(deleted)Button("Restaurar",()=>transition("restore"));else{bool closed=Flag(a,"completed");Button(closed?"Reabrir":"Cerrar actividad",()=>transition(closed?"reopen":"complete"));Button("Mover a papelera",()=>transition("trash"));}}
        LabelText("Historial",14);foreach(var h in Rows(agenda["history"]).Where(x=>S(x,"recordId")==S(a,"id")))LabelText(S(h,"at")+" · "+S(h,"action")+"  "+S(h,"reason"));}
    void Editor(D a){var subjects=Rows(agenda["subjects"]);if(subjects.Count==0){Plan();return;}Page(a==null?"Nueva actividad":"Editar actividad");
        var title=Field("Título",false,S(a,"title"));var subject=Choice("Ramo",subjects.Select(x=>S(x,"name")));var kind=Choice("Tipo",new[]{"Prueba","Control","Trabajo","Presentación","Proyecto","Otra"});var priority=Choice("Prioridad",new[]{"Media","Alta","Baja"});
        LabelText("Fecha y hora de entrega");var date=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy  HH:mm",Width=240,Value=DateTime.Today.AddDays(1).AddHours(9)};body.Controls.Add(date);
        if(a!=null){subject.SelectedIndex=subjects.FindIndex(x=>S(x,"id")==S(a,"subject"));kind.SelectedItem=S(a,"type");priority.SelectedItem=S(a,"priority");date.Value=DateTime.Parse(S(a,"due"));}
        var desc=Field("Descripción",false,S(a,"description"));var reminder=Field("Aviso opcional (AAAA-MM-DDTHH:mm)",false,S(a,"reminder"));var reason=a==null?null:Field("Motivo de la edición");
        Button("Guardar actividad",()=>{Post("change","action",a==null?"new-activity":"edit-activity","id",S(a,"id"),"revision",a==null?0:a["revision"],"token",Guid.NewGuid().ToString(),"subject",S(subjects[subject.SelectedIndex],"id"),"title",title.Text,"due",date.Value.ToString("yyyy-MM-ddTHH:mm"),"priority",priority.Text,"type",kind.Text,"description",desc.Text,"reminder",reminder.Text,"reason",reason==null?"":reason.Text);Home();});}
    void Calendar(){RefreshAgenda();Page("Calendario");var cal=new MonthCalendar{MaxSelectionCount=1};body.Controls.Add(cal);var all=Rows(agenda["activities"]);cal.BoldedDates=all.Select(x=>DateTime.Parse(S(x,"due")).Date).Distinct().ToArray();var list=new ListBox{Width=490,Height=145};body.Controls.Add(list);List<D> items=null;
        Action refresh=()=>{items=all.Where(x=>S(x,"due").StartsWith(cal.SelectionStart.ToString("yyyy-MM-dd"))).ToList();list.Items.Clear();foreach(var a in items)list.Items.Add(S(a,"due").Substring(11)+" · "+S(a,"title"));if(items.Count>0)list.SelectedIndex=0;};cal.DateChanged+=(x,y)=>refresh();refresh();Button("Ver actividad",()=>{if(list.SelectedIndex>=0)Detail(items[list.SelectedIndex],false);});}
    void Schedule(){RefreshAgenda();Page("Horario de clases");var days=new[]{"Lunes","Martes","Miércoles","Jueves","Viernes","Sábado","Domingo"};var slots=Rows(agenda["slots"]);var list=new ListBox{Width=530,Height=150};body.Controls.Add(list);
        foreach(var s in slots)list.Items.Add(days[Convert.ToInt32(s["day"])-1]+"  "+S(s,"start")+"–"+S(s,"finish")+"  "+S(s,"name"));if(!Write())return;
        Action<D> edit=s=>{var subs=Rows(agenda["subjects"]);if(subs.Count==0){Plan();return;}Page("Clase");var day=Choice("Día",days);var subject=Choice("Ramo",subs.Select(x=>S(x,"name")));if(s!=null){day.SelectedIndex=Convert.ToInt32(s["day"])-1;subject.SelectedIndex=subs.FindIndex(x=>S(x,"id")==S(s,"subject"));}
            var start=Field("Inicio (HH:mm)",false,s==null?"09:00":S(s,"start"));var end=Field("Término (HH:mm)",false,s==null?"10:30":S(s,"finish"));Button("Guardar clase",()=>{Post("slot","id",s==null?null:s["id"],"revision",s==null?0:s["revision"],"day",day.SelectedIndex+1,"subject",S(subs[subject.SelectedIndex],"id"),"start",start.Text,"finish",end.Text);Schedule();});};
        Button("Agregar clase",()=>edit(null));Button("Editar clase seleccionada",()=>{if(list.SelectedIndex>=0)edit(slots[list.SelectedIndex]);});}
    void Offers(){Page("Oferta académica");var query=Field("Carrera o sede");var list=new ListBox{Width=550,Height=210,HorizontalScrollbar=true};body.Controls.Add(list);List<D> found=null;int offset=0;string search="";
        Action load=()=>{found=Rows(Api("ofertas?q="+Uri.EscapeDataString(search)+"&offset="+offset));list.Items.Clear();foreach(var r in found)list.Items.Add(S(r,"career")+" · "+S(r,"institution")+" · "+S(r,"campus"));if(found.Count>0)list.SelectedIndex=0;};
        Button("Buscar",()=>{offset=0;search=query.Text;load();});Button("Anterior",()=>{offset=Math.Max(0,offset-50);load();});Button("Siguiente",()=>{if(found.Count==50){offset+=50;load();}});if(Write())Button("Solicitar revisión de malla",()=>{if(list.SelectedIndex>=0){Post("review","offer",found[list.SelectedIndex]["id"]);MessageBox.Show("Solicitud registrada.");}});load();}
    void Reviews(){Page("Solicitudes de malla");var all=Rows(Api("reviews"));if(all.Count==0){LabelText("No hay solicitudes de revisión.");return;}var sel=Choice("Solicitud",all.Select(x=>S(x,"institution")+" · "+S(x,"career")+" · "+S(x,"resolution")));var decision=Field("Resultado de la revisión");Button("Registrar decisión",()=>{Api("resolve",Map("id",all[sel.SelectedIndex]["id"],"decision",decision.Text));Reviews();});}
    void People(){Page("Comunidad académica");var all=Rows(((D)Api("admin"))["accounts"]);var rut=Field("Invitar estudiante por RUT");Button("Generar invitación",()=>{var result=(D)Api("admin",Map("action","invite","rut",rut.Text));var code=Field("Invitación válida durante 24 horas",false,S(result,"code"));code.ReadOnly=true;code.SelectAll();code.Focus();});
        var sel=Choice("Persona",all.Select(x=>S(x,"name")+" · "+S(x,"rut")+" · "+(Flag(x,"pending")?"Pendiente":Flag(x,"blocked")?"Inactiva":"Activa")));
        var role=Choice("Perfil",roles.Take(4));string[] keys={"estudiante","jefe","consulta","catalogo"};
        Action display=()=>{var r=all[sel.SelectedIndex];role.SelectedIndex=Array.IndexOf(keys,Flag(r,"jefe")?"jefe":S(r,"role"));role.Enabled=!Flag(r,"system_admin");};sel.SelectedIndexChanged+=(x,y)=>display();display();
        Action<string> change=act=>{var r=all[sel.SelectedIndex];if(Flag(r,"system_admin"))throw new Exception("Esta cuenta está protegida.");if(MessageBox.Show("¿Confirmar el cambio para "+S(r,"name")+"?","Personas",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            Api("admin",Map("action",act,"target",r["id"],"role",keys[role.SelectedIndex]));People();};
        Button("Asignar perfil",()=>change("role"));Button("Activar / desactivar acceso",()=>change(Flag(all[sel.SelectedIndex],"blocked")?"activate":"block"));}
    void Files(){Page("Exportar e importar");Action<string,string> save=(op,ext)=>{using(var dialog=new SaveFileDialog{FileName="agenda."+ext,Filter=ext.ToUpper()+"|*."+ext}){if(dialog.ShowDialog(this)!=DialogResult.OK)return;var result=Api(op+Query());File.WriteAllText(dialog.FileName,result is string?(string)result:json.Serialize(result),Encoding.UTF8);}};
        Button("Calendario (.ics)",()=>save("ics","ics"));Button("Actividades (.csv)",()=>save("export.csv","csv"));Button("Respaldo (.json)",()=>save("backup","json"));
        if(Write())Button("Importar respaldo",()=>{using(var dialog=new OpenFileDialog{Filter="Respaldo de agenda|*.json"}){if(dialog.ShowDialog(this)!=DialogResult.OK)return;var blob=json.DeserializeObject(File.ReadAllText(dialog.FileName));var preview=Post("import","preview",true,"backup",blob);if(MessageBox.Show("¿Importar "+S(preview,"count")+" actividades nuevas?","Importación",MessageBoxButtons.YesNo)==DialogResult.Yes){Post("import","backup",blob);Home();}}});}
}
}
