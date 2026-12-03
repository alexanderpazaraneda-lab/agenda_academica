using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Media;
using System.Net;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace Academia {
public partial class Agenda {
    readonly NotifyIcon tray=new NotifyIcon();
    readonly Timer alertTimer=new Timer{Interval=2500};
    List<D> notices=new List<D>();
    Form openNotice;
    bool exiting, refreshingAlerts, audible;
    static readonly TimeZoneInfo Santiago=TimeZoneInfo.FindSystemTimeZoneById("Pacific SA Standard Time");

    static DateTime SantiagoNow(){return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,Santiago).DateTime;}
    void InitializeAlerts(){
        tray.Icon=SystemIcons.Information;
        tray.Text="Academia · Avisos";
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Abrir avisos",null,(s,e)=>OpenFromTray());
        tray.ContextMenuStrip.Items.Add("Salir de Academia",null,(s,e)=>{exiting=true;Close();});
        tray.DoubleClick+=(s,e)=>OpenFromTray();
        tray.BalloonTipClicked+=(s,e)=>OpenFromTray();
        FormClosing+=(s,e)=>{
            if(!exiting && alertTimer.Enabled && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
        };
        FormClosed+=(s,e)=>{alertTimer.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();};
        alertTimer.Tick+=async (s,e)=>await PollAlerts();
    }
    void OpenFromTray(){Show();WindowState=FormWindowState.Normal;Activate();Run(Inbox);}
    void StartAlerts(){
        audible=false;
        notices.Clear();
        tray.Visible=true;alertTimer.Start();
    }
    void StopAlerts(){
        alertTimer.Stop();notices.Clear();tray.Visible=false;audible=false;
        if(openNotice!=null)openNotice.Close();
    }
    async Task PollAlerts(){
        if(refreshingAlerts||session==null||owner==null)return;
        var current=session;
        string url=server+"/api/avisos";
        var jar=cookies;
        refreshingAlerts=true;
        try{
            var snapshot=await Task.Run(()=>{
                var request=(HttpWebRequest)WebRequest.Create(url);
                request.CookieContainer=jar;request.Timeout=4000;request.ReadWriteTimeout=4000;request.AllowAutoRedirect=false;
                using(var response=request.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream()))
                    return (D)new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
            });
            if(session!=current||!alertTimer.Enabled)return;
            notices=Rows(snapshot["items"]);
            var due=notices.FirstOrDefault(item=>S(item,"state")=="due" && S(item,"notified_at")=="");
            if(due!=null){
                var claim=(D)Api("avisos/claim",Map("generation",S(due,"generation")));
                if(Flag(claim,"claimed"))NotifyActivity(due);
            }
        }catch(WebException error){
            using(var response=error.Response as HttpWebResponse){
                if(session==current && response!=null && (response.StatusCode==HttpStatusCode.Unauthorized ||
                   response.StatusCode==HttpStatusCode.Forbidden)){
                    cookies=new CookieContainer();
                    if(Visible)Login();else{exiting=true;Close();}
                }
            }
        }catch(Exception error){
            System.Diagnostics.Debug.WriteLine("Avisos temporalmente no disponibles: "+error.GetType().Name);
        }finally{refreshingAlerts=false;}
    }
    void NotifyActivity(D item){
        string title=S(item,"title");
        if(title.Length>100)title=title.Substring(0,97)+"…";
        string message=title+" · "+S(item,"local_time").Replace('T',' ');
        tray.ShowBalloonTip(6500,"Academia · "+S(item,"type"),message,ToolTipIcon.Info);
        if(audible)SystemSounds.Exclamation.Play();
        if(Visible&&WindowState!=FormWindowState.Minimized){
            if(openNotice!=null)openNotice.Close();
            var prompt=new Form{Text="Aviso de actividad",Width=410,Height=160,StartPosition=FormStartPosition.CenterParent,
                BackColor=Paper,ForeColor=TextColor,ShowInTaskbar=false};
            var messageLabel=new Label{Text=message,Left=14,Top=15,Width=365,Height=42};
            var open=new Button{Text="Abrir actividad",Left=14,Top=61,Width=125};
            var read=new Button{Text="Marcar como leído",Left=149,Top=61,Width=149};
            open.Click+=(s,e)=>Run(()=>{prompt.Close();OpenAlertActivity(item);});
            read.Click+=(s,e)=>Run(()=>{MarkAlertRead(item);prompt.Close();});
            FormClosedEventHandler closeOnLogout=null;
            closeOnLogout=(s,e)=>prompt.Close();
            FormClosed+=closeOnLogout;
            prompt.FormClosed+=(s,e)=>FormClosed-=closeOnLogout;
            openNotice=prompt;
            prompt.FormClosed+=(s,e)=>{if(openNotice==prompt)openNotice=null;};
            prompt.Show(this);
        }
    }
    void MarkAlertRead(D item){Api("avisos/read",Map("generation",S(item,"generation")));}
    void OpenAlertActivity(D item){
        RefreshAgenda();
        var activity=Rows(agenda["activities"]).FirstOrDefault(a=>S(a,"id")==S(item,"activity"));
        if(activity!=null)Detail(activity,false);else Inbox();
    }
    void Inbox(){
        Page("Avisos");
        Quiet(Button(audible?"Desactivar sonido":"Activar sonido",()=>{audible=!audible;Inbox();}));
        LabelText("Con la ventana cerrada, Academia sigue en el área de notificaciones.");
        notices=Rows(((D)Api("avisos"))["items"]);
        if(notices.Count==0){LabelText("Sin avisos.");return;}
        var items=notices;
        var selector=Choice("Actividad",items.Select(n=>S(n,"title")+" · "+S(n,"local_time").Replace('T',' ')));
        Button("Abrir actividad",()=>OpenAlertActivity(items[selector.SelectedIndex]));
        var status=new Label{AutoSize=true};body.Controls.Add(status);
        var read=QuietReadButton();
        Action update=()=>{
            string state=S(items[selector.SelectedIndex],"state");
            status.Text=state=="due"?"Vencido · pendiente de lectura":state=="read"?"Leído":"Programado";
            read.Enabled=state=="due";
        };
        read.Click+=(s,e)=>Run(()=>{MarkAlertRead(items[selector.SelectedIndex]);Inbox();});
        selector.SelectedIndexChanged+=(s,e)=>update();update();
    }
    Button QuietReadButton(){
        var button=new Button{Text="Marcar como leído",AutoSize=true};body.Controls.Add(button);Quiet(button);return button;
    }
    string studentQuery="",studentCareer="",studentState="";
    int studentPage=1;
    void StudentList(){
        Page("Alumnos");
        var result=(D)Api("alumnos?q="+Uri.EscapeDataString(studentQuery)+"&career="+Uri.EscapeDataString(studentCareer)+
            "&status="+studentState+"&page="+studentPage);
        var query=Field("Nombre o identificador",false,studentQuery);
        var career=Choice("Carrera",new[]{""}.Concat(((object[])result["careers"]).Select(x=>Convert.ToString(x))));
        career.SelectedItem=studentCareer;
        var state=Choice("Estado",new[]{"Todos","Activo","Bloqueado","Pendiente"});
        var keys=new[]{"","active","blocked","pending"};state.SelectedIndex=Array.IndexOf(keys,studentState);
        Button("Buscar",()=>{studentQuery=query.Text;studentCareer=career.Text;studentState=keys[state.SelectedIndex];studentPage=1;StudentList();});
        var students=Rows(result["items"]);
        if(students.Count==0)LabelText("Sin alumnos que coincidan.");
        else{
            var entries=Choice("Alumno",students.Select(s=>S(s,"name")+" · "+S(s,"identifier")+" · "+S(s,"career")+" · "+S(s,"status")));
            Button("Abrir ficha",()=>StudentCard(S(students[entries.SelectedIndex],"id")));
        }
        int page=Convert.ToInt32(result["page"]), pages=Convert.ToInt32(result["pages"]);studentPage=page;
        LabelText("Página "+page+" de "+pages);
        if(page>1)Quiet(Button("Anterior",()=>{studentPage--;StudentList();}));
        if(page<pages)Quiet(Button("Siguiente",()=>{studentPage++;StudentList();}));
    }
    void StudentCard(string id){
        var result=(D)Api("alumno?id="+Uri.EscapeDataString(id));var student=(D)result["student"];
        Page(S(student,"name"));
        LabelText(S(student,"identifier")+" · "+S(student,"status"));
        Quiet(Button("Volver a alumnos",StudentList));
        if(S(student,"plan_id")=="")LabelText("Sin plan asignado.");
        else LabelText(S(student,"institution")+" · "+S(student,"career")+" · "+S(student,"version"));
        var courses=Rows(result["courses"]);
        if(courses.Count>0){
            var terms=courses.Select(c=>S(c,"term")).Distinct().ToList();
            var term=Choice("Semestre",terms.Select(x=>"Semestre "+x));
            var list=new ListBox{Width=500,Height=138,HorizontalScrollbar=true};body.Controls.Add(list);
            Action fill=()=>{list.Items.Clear();foreach(var row in courses.Where(c=>S(c,"term")==terms[term.SelectedIndex]))list.Items.Add(S(row,"name")+(Flag(row,"enrolled")?" · En su agenda":""));};
            term.SelectedIndexChanged+=(s,e)=>fill();fill();
        }
        var reason=Field("Motivo del cambio");
        bool blocked=Flag(student,"blocked");
        string label=blocked?"Activar acceso":"Bloquear acceso";
        Button(label,()=>{
            if(MessageBox.Show(label+" para "+S(student,"name")+" · "+S(student,"identifier")+"?","Confirmar",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            Api("alumno",Map("target",id,"action",blocked?"activate":"block","reason",reason.Text));StudentCard(id);
        });
        foreach(var row in Rows(result["history"]))LabelText(S(row,"actor")+" · "+S(row,"at")+" UTC · "+S(row,"reason"));
    }
}
}
