using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace Academia {
public partial class Agenda {
    readonly Panel card=new Panel(),identity=new Panel(),top=new Panel();
    readonly Label breadcrumb=new Label(),account=new Label();
    readonly Button theme=new Button(),connection=new Button();
    bool dark;
    string pageName="";
    Color Paper {get{return dark?Color.FromArgb(25,40,56):Color.White;}}
    Color Canvas {get{return dark?Color.FromArgb(17,29,43):Color.FromArgb(244,247,250);}}
    Color TextColor {get{return dark?Color.FromArgb(232,241,251):ink;}}
    Color Line {get{return dark?Color.FromArgb(49,67,89):Color.FromArgb(215,225,233);}}
    Color FieldColor {get{return dark?Color.FromArgb(20,34,48):Color.FromArgb(248,250,252);}}
    string ThemeFile {get{return Path.Combine(Path.GetDirectoryName(config),"tema.txt");}}
    void InitializeSurface(){
        DoubleBuffered=true;AutoScaleMode=AutoScaleMode.Dpi;MinimumSize=new Size(640,500);
        Size=new Size(1080,760);
        dark=File.Exists(ThemeFile)&&File.ReadAllText(ThemeFile).Trim()=="oscuro";
        body.Dock=menu.Dock=DockStyle.None;menu.AutoScroll=true;
        Controls.Add(card);Controls.Add(menu);Controls.Add(top);
        card.Controls.Add(identity);card.Controls.Add(body);
        top.Controls.Add(breadcrumb);top.Controls.Add(account);top.Controls.Add(connection);top.Controls.Add(theme);
        top.Font=new Font("Segoe UI",10);breadcrumb.TextAlign=ContentAlignment.MiddleLeft;account.TextAlign=ContentAlignment.MiddleRight;
        theme.AccessibleName="Cambiar tema";theme.Click+=(s,e)=>Run(()=>{dark=!dark;Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllText(ThemeFile,dark?"oscuro":"claro");ApplyColors();});
        connection.Text="Servidor";connection.Click+=(s,e)=>Run(Settings);
        foreach(var button in new[]{theme,connection}){button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;}
        identity.Paint+=DrawBrand;
        card.Paint+=(s,e)=>{e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;using(var pen=new Pen(Line))using(var path=Outline(card.Width-1,card.Height-1,15))e.Graphics.DrawPath(pen,path);};
        body.ControlAdded+=(s,e)=>PaintControl(e.Control);menu.ControlAdded+=(s,e)=>PaintControl(e.Control);
        Resize+=(s,e)=>LayoutSurface();Shown+=(s,e)=>LayoutSurface();ApplyColors();
    }
    void DrawBrand(object sender,PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        int x=identity.Width/2-27,y=identity.Height/2-40;
        for(int i=0;i<3;i++){
            int h=16+i*11,left=x+i*17,baseY=y+38;
            using(var brush=new SolidBrush(i==0?Color.FromArgb(40,125,214):dark?Color.LightSteelBlue:ink))
                g.FillPolygon(brush,new[]{new Point(left,baseY),new Point(left+11,baseY),new Point(left+20,baseY-h),new Point(left+9,baseY-h)});
        }
        using(var f=new Font("Segoe UI",15,FontStyle.Bold)) TextRenderer.DrawText(g,"Agenda Académica",f,new Rectangle(0,y+56,identity.Width,40),TextColor,TextFormatFlags.HorizontalCenter);
    }
    void LayoutSurface(){
        if(IsDisposed||ClientSize.Width<100)return;
        bool guest=session==null;int w=ClientSize.Width,h=ClientSize.Height;
        menu.Visible=!guest;identity.Visible=guest&&w>=790;connection.Visible=guest;account.Visible=!guest;breadcrumb.Visible=!guest;
        top.SetBounds(guest?12:210,8,w-(guest?24:230),44);
        theme.SetBounds(top.Width-90,2,90,36);connection.SetBounds(top.Width-185,2,90,36);
        breadcrumb.SetBounds(0,0,Math.Max(80,top.Width-350),40);account.SetBounds(Math.Max(0,top.Width-345),0,245,40);
        breadcrumb.Text="Agenda académica   /   "+pageName;
        if(!guest){var u=(D)session["user"];account.Text=S(u,"name")+"   ·   "+profile;}
        int width=guest?Math.Min(850,w-38):w-225;
        int height=guest?Math.Min(pageName=="Registro de estudiante"?685:510,h-74):h-80;
        card.SetBounds(guest?(w-width)/2:205,guest?Math.Max(55,(h-height)/2):61,width,height);
        menu.SetBounds(14,15,172,h-30);
        int brand=guest&&w>=790?width*39/100:0;
        identity.SetBounds(14,14,Math.Max(1,brand-14),height-28);
        body.SetBounds(brand+2,2,width-brand-5,height-5);
        body.Padding=new Padding(guest?22:24,guest?20:16,12,22);
        Round(card,16);Round(identity,12);Round(menu,14);ApplyColors();
    }
    static GraphicsPath Outline(int width,int height,int radius){
        var p=new GraphicsPath();int n=Math.Max(2,Math.Min(radius*2,Math.Min(width,height)));
        p.AddArc(0,0,n,n,180,90);p.AddArc(width-n,0,n,n,270,90);
        p.AddArc(width-n,height-n,n,n,0,90);p.AddArc(0,height-n,n,n,90,90);p.CloseFigure();return p;
    }
    static void Round(Control c,int r){if(c.Width<4||c.Height<4)return;using(var p=Outline(c.Width,c.Height,r)){var old=c.Region;c.Region=new Region(p);if(old!=null)old.Dispose();}}
    void ApplyColors(){
        BackColor=top.BackColor=Canvas;ForeColor=TextColor;body.BackColor=menu.BackColor=card.BackColor=Paper;
        identity.BackColor=FieldColor;theme.Text=dark?"Tema claro":"Tema oscuro";
        PaintControl(top);foreach(Control c in body.Controls)PaintControl(c);foreach(Control c in menu.Controls)PaintControl(c);
        identity.Invalidate();card.Invalidate();
    }
    void PaintControl(Control c){
        c.ForeColor=TextColor;
        if(c is Button){var b=(Button)c;bool primary=(string)b.Tag=="primary";b.BackColor=primary?blue:FieldColor;b.ForeColor=primary?Color.White:TextColor;}
        else if(c is TextBoxBase||c is ListBox||c is ComboBox)c.BackColor=FieldColor;
        else if(c is Label||c is CheckBox)c.BackColor=Color.Transparent;
        foreach(Control child in c.Controls)PaintControl(child);
    }
    void StyleButton(Button b,bool side){
        b.Tag=side?"nav":"primary";b.Cursor=Cursors.Hand;b.Padding=new Padding(8,3,8,3);
        if(side){b.TextAlign=ContentAlignment.MiddleLeft;b.Width=144;}
        else if(session==null){b.Width=360;b.AutoSize=false;b.Height=36;}
        Round(b,6);PaintControl(b);
    }
    void Quiet(Button b){b.Tag="secondary";Round(b,6);PaintControl(b);}
    void ArrangeRegistration(){
        var inputs=body.Controls.OfType<TextBox>().ToArray();
        var grid=new TableLayoutPanel{ColumnCount=2,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty};
        int row=0,col=0;
        foreach(var input in inputs){
            var label=body.Controls[body.Controls.IndexOf(input)-1];bool wide=input==inputs[4];
            var group=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0,0,7,0)};
            input.Width=wide?354:169;group.Controls.Add(label);group.Controls.Add(input);grid.Controls.Add(group,col,row);
            if(wide){grid.SetColumnSpan(group,2);row++;}else if(++col==2){col=0;row++;}
        }
        body.Controls.Add(grid);
    }
    void ShowPasswords(params TextBox[] fields){
        var show=new CheckBox{AutoSize=true,Text="Mostrar contraseña",Margin=new Padding(3,6,3,7)};
        show.CheckedChanged+=(s,e)=>{foreach(var field in fields)field.UseSystemPasswordChar=!show.Checked;};
        body.Controls.Add(show);
    }
    void Today(){
        RefreshAgenda();Page("Hoy");
        DateTime now=TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow,TimeZoneInfo.FindSystemTimeZoneById("Pacific SA Standard Time")).DateTime;
        LabelText(now.ToString("dddd d 'de' MMMM",new CultureInfo("es-CL")));
        var owners=Rows(session["agendas"]);if(owners.Count>1){var who=Choice("Agenda del estudiante",owners.Select(x=>S(x,"name")));who.SelectedIndex=owners.FindIndex(x=>S(x,"id")==owner);who.SelectedIndexChanged+=(s,e)=>Run(()=>{owner=S(owners[who.SelectedIndex],"id");Today();});}
        if(Write()){if(Rows(agenda["subjects"]).Count>0)Button("Nueva actividad",()=>Editor(null));else Button("Elegir mis ramos",Plan);}
        LabelText("Clases de hoy",15);
        var slots=Rows(agenda["slots"]).Where(x=>Convert.ToInt32(x["day"])==((int)now.DayOfWeek+6)%7+1).ToList();
        if(slots.Count==0)LabelText("Sin clases registradas.");foreach(var x in slots)LabelText(S(x,"start")+"  –  "+S(x,"finish")+"     "+S(x,"name"));
        var pending=Rows(agenda["activities"]).Where(x=>!Flag(x,"completed")).OrderBy(x=>S(x,"due")).ToList();
        LabelText(profile=="Docente"?"Próximas actividades":"Próximas entregas",15);
        var next=pending.Where(x=>DateTime.Parse(S(x,"due"))>=now).Take(6).ToList();
        if(next.Count==0)LabelText("Sin actividades.");foreach(var a in next)Quiet(Button(S(a,"due").Replace('T',' ')+"     "+S(a,"title"),()=>Detail(a,false)));
        var late=pending.Where(x=>DateTime.Parse(S(x,"due"))<now).ToList();if(late.Count>0)LabelText("Pendientes de días anteriores",15);
        foreach(var a in late)Quiet(Button(S(a,"due").Replace('T',' ')+"     "+S(a,"title"),()=>Detail(a,false)));
    }
}
}


