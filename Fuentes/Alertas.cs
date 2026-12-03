using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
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
    readonly Timer alertTimer=new Timer{Interval=1000};
    readonly Panel notice=new Panel();
    readonly Label noticeMessage=new Label();
    readonly HashSet<string> delivered=new HashSet<string>();
    List<D> alertItems=new List<D>();
    DateTime alertStarted, nextRefresh;
    bool exiting, refreshingAlerts;
    static readonly TimeZoneInfo Santiago=TimeZoneInfo.FindSystemTimeZoneById("Pacific SA Standard Time");

    static DateTime SantiagoNow(){return TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,Santiago).DateTime;}
    void InitializeAlerts(){
        tray.Icon=SystemIcons.Information;
        tray.Text="Academia · Recordatorios";
        tray.ContextMenuStrip=new ContextMenuStrip();
        tray.ContextMenuStrip.Items.Add("Abrir Academia",null,(s,e)=>OpenFromTray());
        tray.ContextMenuStrip.Items.Add("Salir de Academia",null,(s,e)=>{exiting=true;Close();});
        tray.DoubleClick+=(s,e)=>OpenFromTray();
        tray.BalloonTipClicked+=(s,e)=>OpenFromTray();
        FormClosing+=(s,e)=>{
            if(!exiting && alertTimer.Enabled && e.CloseReason==CloseReason.UserClosing){
                e.Cancel=true;
                Hide();
            }
        };
        FormClosed+=(s,e)=>{alertTimer.Dispose();tray.ContextMenuStrip.Dispose();tray.Dispose();};

        notice.Size=new Size(354,73);
        notice.Anchor=AnchorStyles.Right|AnchorStyles.Bottom;
        notice.Visible=false;
        noticeMessage.SetBounds(13,8,302,57);
        noticeMessage.Font=new Font("Segoe UI Semibold",10);
        var dismiss=new Button{Text="×",AccessibleName="Cerrar aviso",Width=29,Height=28,Left=318,Top=8,FlatStyle=FlatStyle.Flat};
        dismiss.Click+=(s,e)=>notice.Hide();
        notice.Controls.Add(noticeMessage);
        notice.Controls.Add(dismiss);
        Controls.Add(notice);
        Action position=()=>notice.Location=new Point(ClientSize.Width-notice.Width-22,ClientSize.Height-notice.Height-22);
        Resize+=(s,e)=>position();
        position();
        alertTimer.Tick+=async (s,e)=>{
            CheckAlerts(DateTime.UtcNow);
            if(!refreshingAlerts && DateTime.UtcNow>=nextRefresh)await PollAlerts();
        };
    }
    void OpenFromTray(){Show();WindowState=FormWindowState.Normal;Activate();}
    void StartAlerts(){
        delivered.Clear();
        alertStarted=DateTime.UtcNow;
        nextRefresh=alertStarted;
        tray.Visible=true;
        alertTimer.Start();
    }
    void StopAlerts(){
        alertTimer.Stop();
        alertItems.Clear();
        notice.Hide();
        tray.Visible=false;
    }
    void UpdateAlerts(D snapshot){
        alertItems=Rows(snapshot["activities"]).Where(a=>!Flag(a,"completed")).ToList();
        nextRefresh=DateTime.UtcNow.AddSeconds(15);
        CheckAlerts(DateTime.UtcNow);
    }
    async Task PollAlerts(){
        var current=session;
        string url=server+"/api/agenda"+Query();
        var jar=cookies;
        refreshingAlerts=true;
        nextRefresh=DateTime.UtcNow.AddSeconds(15);
        try{
            var snapshot=await Task.Run(()=>{
                var request=(HttpWebRequest)WebRequest.Create(url);
                request.CookieContainer=jar;
                request.Timeout=4000;
                request.ReadWriteTimeout=4000;
                request.AllowAutoRedirect=false;
                using(var response=request.GetResponse())
                using(var reader=new StreamReader(response.GetResponseStream()))
                    return (D)new JavaScriptSerializer().DeserializeObject(reader.ReadToEnd());
            });
            if(session==current && alertTimer.Enabled)UpdateAlerts(snapshot);
        }catch(WebException error){
            using(var response=error.Response as HttpWebResponse){
                if(session==current && response!=null && (response.StatusCode==HttpStatusCode.Unauthorized ||
                   response.StatusCode==HttpStatusCode.Forbidden))StopAlerts();
            }
        }finally{refreshingAlerts=false;}
    }
    void CheckAlerts(DateTime now){
        foreach(var item in alertItems){
            string time=S(item,"reminder");
            if(time=="")time=S(item,"due");
            DateTime local;
            if(!DateTime.TryParseExact(time,"yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out local)
                || Santiago.IsInvalidTime(local))continue;
            DateTime scheduled=TimeZoneInfo.ConvertTimeToUtc(local,Santiago);
            if(scheduled<alertStarted || scheduled>now)continue;
            if(delivered.Add(S(item,"id")+"/"+time) && now-scheduled<=TimeSpan.FromMinutes(5))
                NotifyActivity(item,time);
        }
    }
    void NotifyActivity(D item,string time){
        string type=S(item,"type");
        string title=S(item,"title");
        if(title.Length>100)title=title.Substring(0,97)+"…";
        string message=title+" · "+time.Substring(11);
        notice.BackColor=dark?Color.FromArgb(30,68,124):Color.FromArgb(213,233,255);
        noticeMessage.ForeColor=TextColor;
        noticeMessage.Text=type+Environment.NewLine+message;
        notice.BringToFront();
        notice.Show();
        if(!Visible || WindowState==FormWindowState.Minimized || !ContainsFocus)
            tray.ShowBalloonTip(6500,"Academia · "+type,message,ToolTipIcon.Info);
        SystemSounds.Exclamation.Play();
    }
}
}
