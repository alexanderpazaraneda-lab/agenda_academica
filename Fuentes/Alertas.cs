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
    readonly Timer dismissAlertTimer=new Timer{Interval=13000};
    bool exiting, refreshingAlerts, audible;
    static readonly TimeZoneInfo Santiago=TimeZoneInfo.FindSystemTimeZoneById("Pacific SA Standard Time");

    static DateTime SantiagoNow(){return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,Santiago).DateTime;}
    void InitializeAlerts(){
        tray.Icon=SystemIcons.Information;
        tray.Text=AppName+" · Avisos";
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Abrir avisos",null,(s,e)=>OpenFromTray());
        tray.ContextMenuStrip.Items.Add("Salir de "+AppName,null,(s,e)=>{exiting=true;Close();});
        tray.DoubleClick+=(s,e)=>OpenFromTray();
        tray.BalloonTipClicked+=(s,e)=>OpenFromTray();
        FormClosing+=(s,e)=>{
            if(!exiting && alertTimer.Enabled && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}
        };
        FormClosed+=(s,e)=>{alertTimer.Dispose();dismissAlertTimer.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();};
        dismissAlertTimer.Tick+=(s,e)=>DismissAlert();
        Resize+=(s,e)=>PositionAlert();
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
        DismissAlert();
    }
    async Task PollAlerts(){
        if(refreshingAlerts||session==null||owner==null)return;
        var current=session;
        string origin=server;
        var jar=cookies;
        refreshingAlerts=true;
        try{
            var snapshot=await Task.Run(()=>(D)Request(origin,jar,"avisos"));
            if(IsDisposed||session!=current||!alertTimer.Enabled)return;
            notices=Rows(snapshot["items"]);
            var due=notices.FirstOrDefault(item=>S(item,"state")=="due" && S(item,"notified_at")=="");
            if(due!=null){
                var claim=await Task.Run(()=>(D)Request(origin,jar,"avisos/claim",Map("generation",S(due,"generation"))));
                if(!IsDisposed&&session==current&&alertTimer.Enabled&&Flag(claim,"claimed"))NotifyActivity(due);
            }
        }catch(ApiFailure error){
            if(!IsDisposed && session==current && (error.Status==HttpStatusCode.Unauthorized||error.Status==HttpStatusCode.Forbidden)){
                cookies=new CookieContainer();
                if(Visible)Run(Login);else{exiting=true;Close();}
            }
        }catch(Exception error){
            System.Diagnostics.Debug.WriteLine("Avisos temporalmente no disponibles: "+error.GetType().Name);
        }finally{refreshingAlerts=false;}
    }

    void DismissAlert(){
        dismissAlertTimer.Stop();
        if(alertPreview!=null){alertPreview.Dispose();alertPreview=null;}
    }

    void PositionAlert(){
        if(alertPreview==null)return;
        alertPreview.Width=Math.Min(408,ClientSize.Width-32);
        alertPreview.Location=new Point(ClientSize.Width-alertPreview.Width-18,ClientSize.Height-alertPreview.Height-18);
    }

    Button AlertAction(string text,Action handler,int x,int width,bool primary=false){
        var button=new RoundedButton{Text=text,Left=x,Top=97,Width=width,Height=34,FlatStyle=FlatStyle.Flat,
            Tag=primary?"primary":"secondary"};
        button.FlatAppearance.BorderSize=0;
        button.Click+=(s,e)=>Run(handler);
        alertPreview.Controls.Add(button);
        return button;
    }

    void StyleAlertSurface(GlassPanel notice){
        notice.Sheen=dark?FieldColor:Color.FromArgb(249,255,255,255);
        notice.Tint=dark?FieldColor:Color.FromArgb(245,222,240,255);
        notice.Edge=Line;
        notice.Invalidate();
    }

    void NotifyActivity(D item){
        string title=S(item,"title");
        if(title.Length>100)title=title.Substring(0,97)+"…";
        string time=S(item,"local_time").Replace('T',' ');
        if(audible)SystemSounds.Exclamation.Play();
        if(!Visible||WindowState==FormWindowState.Minimized||!ContainsFocus){
            tray.ShowBalloonTip(6500,AppName+" · "+S(item,"type"),title+" · "+time,ToolTipIcon.Info);
            return;
        }
        DismissAlert();
        var notice=new GlassPanel{Width=408,Height=145,Corner=12};
        StyleAlertSurface(notice);
        alertPreview=notice;
        var summary=new Label{Text=S(item,"type")+" · "+time,Left=14,Top=10,Width=325,Height=22};
        var heading=new Label{Text=title,Left=14,Top=36,Width=372,Height=53,
            Font=new Font("Segoe UI Semibold",14),AutoEllipsis=true,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
        var close=new RoundedButton{Text="×",AccessibleName="Cerrar aviso",Width=30,Height=32,Left=367,Top=7,
            Anchor=AnchorStyles.Top|AnchorStyles.Right,FlatStyle=FlatStyle.Flat};
        close.Click+=(s,e)=>DismissAlert();
        alertPreview.Controls.Add(summary);alertPreview.Controls.Add(heading);alertPreview.Controls.Add(close);
        AlertAction("Abrir actividad",()=>{DismissAlert();OpenAlertActivity(item);},14,132,true);
        AlertAction("Marcar como leído",()=>{MarkAlertRead(item);DismissAlert();},155,157);
        Controls.Add(alertPreview);
        PaintControl(alertPreview);PositionAlert();
        alertPreview.BringToFront();dismissAlertTimer.Start();
    }
    void MarkAlertRead(D item){Api("avisos/read",Map("generation",S(item,"generation")));}
    void OpenAlertActivity(D item){
        Navigate("actividad",data=>{
            agenda=data[0];
            var activity=Rows(agenda["activities"]).FirstOrDefault(a=>S(a,"id")==S(item,"activity"));
            if(activity!=null)Detail(activity,false);else Inbox();
        },"agenda"+Query());
    }
    void Inbox(){Navigate("avisos",data=>RenderInbox(data[0]),"avisos");}
    void RenderInbox(D result){
        Page("Avisos");
        Quiet(Button(audible?"Desactivar sonido":"Activar sonido",()=>{audible=!audible;Inbox();}));
        LabelText("Con la ventana cerrada, "+AppName+" sigue en el área de notificaciones.");
        notices=Rows(result["items"]);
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
        var button=new RoundedButton{Text="Marcar como leído",AutoSize=true};body.Controls.Add(button);Quiet(button);return button;
    }
    string studentQuery="",studentCareer="",studentState="";
    int studentPage=1;
    void StudentList(){
        Navigate("alumnos",data=>RenderStudents(data[0]),
            "alumnos?q="+Uri.EscapeDataString(studentQuery)+"&career="+Uri.EscapeDataString(studentCareer)+"&status="+studentState+"&page="+studentPage);
    }
    void RenderStudents(D result){
        Page("Alumnos");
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
        Navigate("ficha",data=>RenderStudentCard(data[0]),"alumno?id="+Uri.EscapeDataString(id));
    }
    void RenderStudentCard(D result){
        var student=(D)result["student"];string id=S(student,"id");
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
        bool blocked=S(student,"status")!="Activo";
        string label=S(student,"status")=="Bloqueo temporal"?"Desbloquear acceso":blocked?"Activar acceso":"Bloquear acceso";
        Button(label,()=>{
            if(MessageBox.Show(label+" para "+S(student,"name")+" · "+S(student,"identifier")+"?","Confirmar",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
            Api("alumno",Map("target",id,"action",blocked?"activate":"block","reason",reason.Text));StudentCard(id);
        });
        foreach(var row in Rows(result["history"]))LabelText(S(row,"actor")+" · "+S(row,"at")+" UTC · "+S(row,"reason"));
    }
}
}
