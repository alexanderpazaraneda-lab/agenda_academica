using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows.Forms;
using D=System.Collections.Generic.Dictionary<string,object>;

namespace Academia {
public partial class Agenda {
    readonly GlassPanel card=new GlassPanel(),identity=new GlassPanel(),top=new GlassPanel{Corner=13};
    static readonly Padding AccessCellMargin=new Padding(3,1,9,6);
    sealed class GlassPanel : Panel {
        public Color Tint, Sheen, Edge;
        public int Corner=18;
        public GlassPanel(){
            DoubleBuffered=true;
            SetStyle(ControlStyles.SupportsTransparentBackColor,true);
            BackColor=Color.Transparent;
        }
        protected override void OnPaintBackground(PaintEventArgs e){
            base.OnPaintBackground(e);
            PaintSurface(e.Graphics,ClientRectangle);
        }
        public void PaintSurface(Graphics graphics,Rectangle bounds){
            if(Tint.A>0||Sheen.A>0)DrawSurface(graphics,bounds,Corner,Sheen,Tint,Edge);
        }
    }
    readonly Label breadcrumb=new Label(),account=new Label();
    readonly Button theme=new GlassButton(),connection=new GlassButton();
    bool dark, surfaceGuest, wallpaperDark;
    Bitmap wallpaper;
    string loadStatus="";
    FlowLayoutPanel todayCards;
    Panel alertPreview;
    SectionHeading sectionHeading;
    sealed class CalendarDayButton : Button {
        public int Lessons;
        public bool HasActivity;
        public Color FlagColor;

        public CalendarDayButton(){DoubleBuffered=true;}

        protected override void OnPaint(PaintEventArgs e){
            bool hover=ClientRectangle.Contains(PointToClient(Cursor.Position));
            e.Graphics.Clear(hover?FlatAppearance.MouseOverBackColor:BackColor);
            var flags=TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix;
            TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(4,3,Width-8,19),ForeColor,flags);
            if(Lessons>0){
                string label=Width<60?Lessons+" cl.":Lessons+(Lessons==1?" clase":" clases");
                TextRenderer.DrawText(e.Graphics,label,Font,new Rectangle(4,22,Width-8,Height-22),ForeColor,flags);
            }
            if(HasActivity){
                int x=Width-15;
                using(var brush=new SolidBrush(FlagColor)){
                    e.Graphics.FillRectangle(brush,x,5,2,13);
                    e.Graphics.FillPolygon(brush,new[]{new Point(x+2,5),new Point(x+11,5),new Point(x+8,8),new Point(x+11,12),new Point(x+2,12)});
                }
            }
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-2,-2));
        }
    }
    sealed class GlassButton : Button {
        public bool UseGlass, Navigation, Current;
        public Color Fill, Hover, Edge;
        public Action<Control,PaintEventArgs> PaintBackdrop;

        public GlassButton(){DoubleBuffered=true;}

        protected override void OnPaintBackground(PaintEventArgs e){
            if(UseGlass&&PaintBackdrop!=null&&Parent!=null)PaintBackdrop(this,e);
            else base.OnPaintBackground(e);
        }

        protected override void OnPaint(PaintEventArgs e){
            if(!UseGlass){base.OnPaint(e);return;}
            bool hovered=Enabled&&ClientRectangle.Contains(PointToClient(Cursor.Position));
            var fill=Enabled?(hovered?Hover:Fill):Color.FromArgb(222,234,249);
            DrawSurface(e.Graphics,ClientRectangle,Navigation?9:8,fill,fill,Edge);
            if(Current&&Height>15){
                using(var pen=new Pen(Color.FromArgb(35,101,181),2.5f)){
                    pen.StartCap=pen.EndCap=LineCap.Round;
                    e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                    e.Graphics.DrawLine(pen,4,8,4,Height-8);
                }
            }
            var textBounds=Rectangle.Inflate(ClientRectangle,-(Navigation?12:6),0);
            var alignment=Navigation?TextFormatFlags.Left:TextFormatFlags.HorizontalCenter;
            var flags=alignment|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine;
            if(!ShowKeyboardCues)flags|=TextFormatFlags.HidePrefix;
            TextRenderer.DrawText(e.Graphics,Text,Font,textBounds,
                Enabled?ForeColor:Color.FromArgb(80,104,133),flags);
            if(Focused&&ShowFocusCues)ControlPaint.DrawFocusRectangle(e.Graphics,Rectangle.Inflate(ClientRectangle,-5,-4));
        }
    }
    sealed class SectionHeading : Label {
        const uint GetClientAreaAnimation=0x1042;
        const int DurationMs=240;
        readonly Timer animation;
        readonly Stopwatch elapsed=new Stopwatch();
        float progress=1;
        public Color Accent;

        [DllImport("user32.dll",CharSet=CharSet.Unicode)]
        static extern bool SystemParametersInfo(uint action,uint param,out int value,uint flags);

        public SectionHeading(bool animate){
            DoubleBuffered=true;
            MinimumSize=new Size(64,0);
            Padding=new Padding(0,0,0,10);
            int enabled;
            if(!animate||!SystemParametersInfo(GetClientAreaAnimation,0,out enabled,0)||enabled==0)return;
            progress=0;
            animation=new Timer{Interval=16};
            animation.Tick+=(sender,e)=>{
                progress=Math.Min(1f,(float)(elapsed.Elapsed.TotalMilliseconds/DurationMs));
                Invalidate(new Rectangle(0,Height-9,Width,9));
                if(progress>=1){animation.Stop();elapsed.Stop();}
            };
        }

        public void Reveal(){
            if(animation==null||elapsed.ElapsedTicks!=0||IsDisposed)return;
            elapsed.Start();
            animation.Start();
        }

        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            if(progress<=0)return;
            float remaining=1-progress;
            float eased=1-remaining*remaining*remaining;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(var pen=new Pen(Color.FromArgb((int)(Accent.A*eased),Accent),2.5f)){
                pen.StartCap=pen.EndCap=LineCap.Round;
                e.Graphics.DrawLine(pen,4f,Height-5f,4f+52f*eased,Height-5f);
            }
        }

        protected override void Dispose(bool disposing){
            if(disposing&&animation!=null)animation.Dispose();
            base.Dispose(disposing);
        }
    }
    sealed class BufferedFlow : FlowLayoutPanel {
        const int WmSetRedraw=0x000B;
        const uint RedrawPage=0x0001|0x0004|0x0080|0x0100|0x0400; // INVALIDATE, ERASE, ALLCHILDREN, UPDATENOW, FRAME
        IntPtr frozenHandle;
        [DllImport("user32.dll")]
        static extern IntPtr SendMessage(IntPtr window,int message,IntPtr wParam,IntPtr lParam);
        [DllImport("user32.dll")]
        static extern bool RedrawWindow(IntPtr window,IntPtr rect,IntPtr region,uint flags);

        public Color SurfaceFill, SurfaceSheen, SurfaceEdge;
        public int Radius;
        public BufferedFlow(){
            DoubleBuffered=true;
            SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.SupportsTransparentBackColor,true);
        }
        public void BeginPageUpdate(){
            if(frozenHandle!=IntPtr.Zero||!IsHandleCreated||!Visible)return;
            // Hold the current pixels while native child windows are created and laid out.
            frozenHandle=Handle;
            SendMessage(frozenHandle,WmSetRedraw,IntPtr.Zero,IntPtr.Zero);
        }
        public void EndPageUpdate(){
            var window=frozenHandle;
            frozenHandle=IntPtr.Zero;
            if(window==IntPtr.Zero||!IsHandleCreated||Handle!=window)return;
            SendMessage(window,WmSetRedraw,new IntPtr(1),IntPtr.Zero);
            RedrawWindow(window,IntPtr.Zero,IntPtr.Zero,RedrawPage);
        }
        protected override void OnPaintBackground(PaintEventArgs e){
            base.OnPaintBackground(e);
            PaintSurface(e.Graphics,ClientRectangle);
        }
        public void PaintSurface(Graphics graphics,Rectangle bounds){
            if(Radius>0)DrawSurface(graphics,bounds,Radius,SurfaceSheen,SurfaceFill,SurfaceEdge);
        }
    }
    string pageName="";
    static void DrawSurface(Graphics graphics,Rectangle bounds,int radius,Color sheen,Color tint,Color edge){
        if(bounds.Width<4||bounds.Height<4)return;
        var state=graphics.Save();
        graphics.SmoothingMode=SmoothingMode.AntiAlias;
        graphics.PixelOffsetMode=PixelOffsetMode.HighQuality;
        graphics.TranslateTransform(bounds.X+.5f,bounds.Y+.5f);
        using(var shape=Outline(bounds.Width-2,bounds.Height-2,radius))
        using(Brush brush=sheen==tint?(Brush)new SolidBrush(tint):
            new LinearGradientBrush(new Rectangle(Point.Empty,bounds.Size),sheen,tint,LinearGradientMode.ForwardDiagonal)){
            graphics.FillPath(brush,shape);
            if(edge.A>0)using(var pen=new Pen(edge))graphics.DrawPath(pen,shape);
        }
        graphics.Restore(state);
    }
    Color Paper {get{return dark?Color.FromArgb(16,32,60):Color.FromArgb(247,251,255);}}
    Color Canvas {get{return dark?Color.FromArgb(7,17,36):Color.FromArgb(213,233,251);}}
    Color TextColor {get{return dark?Color.FromArgb(232,241,251):ink;}}
    Color Line {get{return dark?Color.FromArgb(62,95,145):Color.FromArgb(157,185,217);}}
    Color FieldColor {get{return dark?Color.FromArgb(10,25,51):Color.FromArgb(248,252,255);}}
    Color FieldEdge {get{return dark?Line:Color.FromArgb(122,153,190);}}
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
        account.AutoEllipsis=true;
        theme.AccessibleName="Cambiar tema";theme.Click+=(s,e)=>Run(()=>{dark=!dark;Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllText(ThemeFile,dark?"oscuro":"claro");ApplyColors();});
        connection.Text="Servidor";connection.Click+=(s,e)=>Run(Settings);
        foreach(var button in new[]{theme,connection}){button.FlatStyle=FlatStyle.Flat;button.FlatAppearance.BorderSize=0;}
        identity.Paint+=DrawBrand;
        body.ControlAdded+=(s,e)=>PaintControl(e.Control);menu.ControlAdded+=(s,e)=>PaintControl(e.Control);
        Resize+=(s,e)=>LayoutSurface();
        Shown+=(s,e)=>LayoutSurface();
        FormClosed+=(s,e)=>{if(wallpaper!=null)wallpaper.Dispose();};
        ApplyColors();
    }
    void DrawBrand(object sender,PaintEventArgs e){
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        int x=identity.Width/2-27,y=identity.Height/2-40;
        if(!dark)DrawSurface(g,new Rectangle(identity.Width/2-46,y-23,92,82),19,
            Color.FromArgb(242,255,255,255),Color.FromArgb(233,215,234,255),Color.FromArgb(139,175,215));
        for(int i=0;i<3;i++){
            int h=16+i*11,left=x+i*17,baseY=y+38;
            using(var brush=new SolidBrush(i==0?Color.FromArgb(40,125,214):dark?Color.LightSteelBlue:ink))
                g.FillPolygon(brush,new[]{new Point(left,baseY),new Point(left+11,baseY),new Point(left+20,baseY-h),new Point(left+9,baseY-h)});
        }
        using(var f=new Font("Segoe UI",15,FontStyle.Bold)) TextRenderer.DrawText(g,"Agenda Académica",f,new Rectangle(0,y+56,identity.Width,40),TextColor,TextFormatFlags.HorizontalCenter);
    }
    void LayoutSurface(){
        if(IsDisposed||ClientSize.Width<100)return;
        bool guest=session==null;surfaceGuest=guest;int w=ClientSize.Width,h=ClientSize.Height;
        menu.Visible=!guest;identity.Visible=guest&&w>=790;connection.Visible=guest;account.Visible=!guest;breadcrumb.Visible=!guest;
        int themeWidth=Math.Max(104,TextRenderer.MeasureText("Tema oscuro",theme.Font).Width+16);
        int serverWidth=Math.Max(96,TextRenderer.MeasureText("Servidor",connection.Font).Width+16);
        int guestHeaderWidth=themeWidth+serverWidth+18;
        top.SetBounds(guest?w-guestHeaderWidth-20:205,8,guest?guestHeaderWidth:w-225,44);
        theme.SetBounds(top.Width-themeWidth-9,5,themeWidth,34);
        connection.SetBounds(theme.Left-serverWidth-8,5,serverWidth,34);
        int headerWidth=theme.Left-14,crumbWidth=headerWidth*55/100;
        breadcrumb.SetBounds(14,0,Math.Max(1,crumbWidth-14),44);
        account.SetBounds(crumbWidth,0,Math.Max(1,headerWidth-crumbWidth),44);
        UpdateShellText();
        int width=guest?Math.Min(850,w-38):w-225;
        int height=guest?Math.Min(652,h-74):h-80;
        card.SetBounds(guest?(w-width)/2:205,guest?Math.Max(55,(h-height)/2):61,width,height);
        menu.SetBounds(14,15,172,h-30);
        int brand=guest&&w>=790?width*35/100:0;
        identity.SetBounds(16,18,Math.Max(1,brand-24),height-36);
        body.SetBounds(brand+12,12,width-brand-24,height-24);
        UpdateBodyPadding();
        if(guest)ResizeAccessForm();
        ResizeTodayCards();
        ApplyColors();
    }
    void UpdateBodyPadding(){
        int inset=surfaceGuest?Math.Max(22,(body.Width-520)/2):30;
        bool compact=surfaceGuest&&body.Height<400;
        int topInset=compact?9:22;
        if(surfaceGuest&&identity.Visible&&pageName!="Registro de estudiante")
            topInset=Math.Max(topInset,(body.Height-375)/2);
        body.Padding=new Padding(inset,topInset,surfaceGuest?inset:16,compact?10:24);
    }
    void UpdateShellText(){
        breadcrumb.Text=loadStatus!=""?loadStatus:"Agenda académica   /   "+pageName;
        breadcrumb.AutoEllipsis=true;
        if(session!=null){var u=(D)session["user"];account.Text=S(u,"name")+"   ·   "+profile;}
    }

    void SetLoadStatus(string status){
        loadStatus=status;
        if(surfaceGuest){
            if(status!="")SetAccessStatus(status,!status.StartsWith("Cargando"));
        }else UpdateShellText();
    }

    static GraphicsPath Outline(int width,int height,int radius){
        var p=new GraphicsPath();int n=Math.Max(2,Math.Min(radius*2,Math.Min(width,height)));
        p.AddArc(0,0,n,n,180,90);p.AddArc(width-n,0,n,n,270,90);
        p.AddArc(width-n,height-n,n,n,0,90);p.AddArc(0,height-n,n,n,90,90);p.CloseFigure();return p;
    }
    void ApplyColors(){
        BackColor=Canvas;top.BackColor=Color.Transparent;ForeColor=TextColor;
        body.BackColor=Color.Transparent;
        menu.BackColor=Color.Transparent;
        var rail=(BufferedFlow)menu;
        rail.Radius=16;
        rail.SurfaceFill=dark?Color.FromArgb(18,36,70):Color.FromArgb(175,221,239,255);
        rail.SurfaceSheen=dark?rail.SurfaceFill:Color.FromArgb(224,250,253,255);
        rail.SurfaceEdge=Line;
        card.Tint=dark?Paper:Color.FromArgb(188,227,241,255);
        card.Sheen=dark?Color.FromArgb(22,44,80):Color.FromArgb(229,255,255,255);
        identity.Tint=dark?Color.Transparent:Color.FromArgb(135,191,221,250);
        identity.Sheen=dark?Color.Transparent:Color.FromArgb(194,234,247,255);
        identity.Edge=dark?Color.Transparent:Color.FromArgb(160,172,198,228);
        top.Tint=dark||surfaceGuest?Color.Transparent:Color.FromArgb(172,223,239,255);
        top.Sheen=dark||surfaceGuest?Color.Transparent:Color.FromArgb(216,252,254,255);
        top.Edge=Line;
        card.Edge=Line;theme.Text=dark?"Tema claro":"Tema oscuro";
        PaintControl(top);foreach(Control c in body.Controls)PaintControl(c);foreach(Control c in menu.Controls)PaintControl(c);
        Invalidate();top.Invalidate();identity.Invalidate();card.Invalidate();menu.Invalidate();body.Invalidate();
        if(alertPreview is GlassPanel){
            var notice=(GlassPanel)alertPreview;
            StyleAlertSurface(notice);
            PaintControl(notice);
        }
    }
    void PaintControl(Control c){
        if(c is SectionHeading)((SectionHeading)c).Accent=dark?Color.FromArgb(132,187,255):Color.FromArgb(41,105,183);
        c.ForeColor=TextColor;
        if(c is Button){
            var b=(Button)c;
            bool primary=Equals(b.Tag,"primary");
            bool nav=Equals(b.Tag,"nav");
            bool active=nav && b.Text==NavigationSection();
            b.BackColor=primary?blue:active?(dark?Color.FromArgb(41,83,145):Color.FromArgb(201,224,250)):nav&&dark?menu.SurfaceFill:FieldColor;
            b.ForeColor=primary?Color.White:TextColor;
            b.FlatAppearance.MouseOverBackColor=primary?Color.FromArgb(38,101,179):dark?Color.FromArgb(43,72,117):Color.FromArgb(217,235,255);
            var date=b as CalendarDayButton;
            if(date!=null){
                date.FlagColor=primary||dark?Color.FromArgb(255,199,102):Color.FromArgb(141,68,4);
                if(date.Lessons>0&&!primary)date.BackColor=dark?Color.FromArgb(23,49,82):Color.FromArgb(228,242,255);
                date.Invalidate();
            }
            var glass=b as GlassButton;
            if(glass!=null){
                glass.UseGlass=!dark;
                glass.Navigation=nav;
                glass.Current=active;
                glass.PaintBackdrop=PaintButtonBackdrop;
                glass.Fill=nav?(active?b.BackColor:Color.Transparent):primary?blue:Color.FromArgb(210,247,252,255);
                glass.Hover=primary?Color.FromArgb(26,71,148):Color.FromArgb(200,224,249);
                glass.Edge=primary||nav&&!active?Color.Transparent:Line;
                glass.Invalidate();
            }
        }
        else if(c is TextBoxBase||c is ListBox||c is ComboBox)c.BackColor=FieldColor;
        else if(c is BufferedFlow&&Equals(c.Tag,"card")){
            var panel=(BufferedFlow)c;
            panel.SurfaceFill=dark?FieldColor:Color.FromArgb(204,224,240,255);
            panel.SurfaceSheen=dark?panel.SurfaceFill:Color.FromArgb(243,255,255,255);
            panel.SurfaceEdge=Line;panel.Invalidate();
        }
        else if(c is Label||c is CheckBox){
            c.BackColor=Color.Transparent;
            if(Equals(c.Tag,"error"))c.ForeColor=dark?Color.LightPink:Color.FromArgb(145,32,51);
            if(Equals(c.Tag,"card-title"))c.ForeColor=dark?Color.FromArgb(172,205,251):Color.FromArgb(33,86,147);
        }
        if(c is DataGridView){
            var grid=(DataGridView)c;
            grid.BackgroundColor=Paper;grid.GridColor=Line;grid.DefaultCellStyle.BackColor=Paper;
            grid.DefaultCellStyle.ForeColor=TextColor;grid.ColumnHeadersDefaultCellStyle.BackColor=FieldColor;
            grid.ColumnHeadersDefaultCellStyle.ForeColor=TextColor;
            grid.DefaultCellStyle.SelectionBackColor=dark?blue:Color.FromArgb(203,225,251);
            grid.DefaultCellStyle.SelectionForeColor=TextColor;
        }
        foreach(Control child in c.Controls)PaintControl(child);
    }
    string NavigationSection(){
        switch(pageName){
            case "Nueva actividad": case "Editar actividad": return "Actividades";
            case "Horario de clases": case "Clase": return "Horario";
            case "Elegir carrera": case "Todos mis ramos": case "Oferta académica": case "Directorio de carreras": return "Mi malla";
            case "Comunidad académica": case "Invitación de registro": return "Personas";
            default: return pageName;
        }
    }
    void StyleButton(Button b,bool side){
        b.Tag=side?"nav":"primary";b.Cursor=Cursors.Hand;b.Padding=new Padding(8,3,8,3);
        if(side){b.TextAlign=ContentAlignment.MiddleLeft;b.Width=144;}
        else if(session==null){b.Width=360;b.AutoSize=false;b.Height=40;}
        PaintControl(b);
    }
    void Quiet(Button b){b.Tag="secondary";PaintControl(b);}
    protected override void OnPaintBackground(PaintEventArgs e){
        if(ClientSize.Width<2||ClientSize.Height<2){base.OnPaintBackground(e);return;}
        PrepareWallpaper();
        e.Graphics.DrawImageUnscaled(wallpaper,0,0);
    }

    void PaintButtonBackdrop(Control button,PaintEventArgs e){
        if(ClientSize.Width<2||ClientSize.Height<2){e.Graphics.Clear(Canvas);return;}
        PrepareWallpaper();
        // Compose from the current theme, without reusing a transparent WinForms paint buffer.
        var origin=button.PointToClient(PointToScreen(Point.Empty));
        e.Graphics.DrawImage(wallpaper,new Rectangle(origin,wallpaper.Size),new Rectangle(Point.Empty,wallpaper.Size),GraphicsUnit.Pixel);
        var surfaces=new Stack<Control>();
        for(Control c=button.Parent;c!=null&&c!=this;c=c.Parent)surfaces.Push(c);
        foreach(var c in surfaces){
            var bounds=new Rectangle(button.PointToClient(c.PointToScreen(Point.Empty)),c.ClientSize);
            var panel=c as GlassPanel;
            if(panel!=null)panel.PaintSurface(e.Graphics,bounds);
            var flow=c as BufferedFlow;
            if(flow!=null)flow.PaintSurface(e.Graphics,bounds);
        }
    }

    void PrepareWallpaper(){
        if(wallpaper==null||wallpaper.Size!=ClientSize||wallpaperDark!=dark){
            if(wallpaper!=null)wallpaper.Dispose();
            wallpaper=new Bitmap(ClientSize.Width,ClientSize.Height);
            wallpaperDark=dark;
            using(var graphics=Graphics.FromImage(wallpaper))
            using(var brush=new LinearGradientBrush(ClientRectangle,
                dark?Color.FromArgb(7,15,37):Color.FromArgb(223,241,253),
                dark?Color.FromArgb(19,45,84):Color.FromArgb(164,191,233),
                LinearGradientMode.ForwardDiagonal)){
                graphics.FillRectangle(brush,ClientRectangle);
                int w=ClientSize.Width,h=ClientSize.Height;
                DrawGlow(graphics,new Rectangle(-w/4,-h/2,w,h*2),
                    dark?Color.FromArgb(120,43,98,192):Color.FromArgb(206,251,254,255));
                if(!dark){
                    DrawGlow(graphics,new Rectangle(w/5,-h/2,w,h*3/2),Color.FromArgb(145,124,166,238));
                    DrawGlow(graphics,new Rectangle(-w/2,h/3,w*5/4,h*5/4),Color.FromArgb(140,117,211,231));
                }
            }
        }
    }

    static void DrawGlow(Graphics graphics,Rectangle bounds,Color center){
        using(var shape=new GraphicsPath()){
            shape.AddEllipse(bounds);
            using(var light=new PathGradientBrush(shape)){
                light.CenterColor=center;
                light.SurroundColors=new[]{Color.FromArgb(0,center)};
                graphics.FillEllipse(light,bounds);
            }
        }
    }

    void StyleChoice(ComboBox combo,string label){
        combo.AccessibleName=label;
        combo.DrawMode=DrawMode.OwnerDrawFixed;
        combo.ItemHeight=24;
        combo.DropDownHeight=250;
        combo.DrawItem+=(sender,e)=>{
            bool selected=(e.State&DrawItemState.Selected)!=0;
            using(var background=new SolidBrush(selected?blue:FieldColor))
                e.Graphics.FillRectangle(background,e.Bounds);
            string value=e.Index>=0?combo.GetItemText(combo.Items[e.Index]):label=="Ramo"?"Selecciona un ramo":"";
            var bounds=Rectangle.Inflate(e.Bounds,-8,0);
            TextRenderer.DrawText(e.Graphics,value,combo.Font,bounds,
                selected?Color.White:TextColor,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
            e.DrawFocusRectangle();
        };
    }
    void DrawScheduleRow(ListBox list,DrawItemEventArgs e){
        if(e.Index<0)return;
        bool selected=(e.State&DrawItemState.Selected)!=0;
        var fill=selected?blue:e.Index%2==0?FieldColor:dark?Color.FromArgb(18,36,65):Color.FromArgb(232,243,255);
        using(var brush=new SolidBrush(fill))e.Graphics.FillRectangle(brush,e.Bounds);
        var textBounds=new Rectangle(e.Bounds.X+10,e.Bounds.Y,Math.Max(1,e.Bounds.Width-20),e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics,list.GetItemText(list.Items[e.Index]),list.Font,textBounds,
            selected?Color.White:TextColor,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
        e.DrawFocusRectangle();
    }
    void ArrangeEditor(TextBox title,ComboBox subject,ComboBox kind,ComboBox priority,TextBox description){
        int full=Math.Max(318,Math.Min(560,body.Width-74));
        int half=(full-20)/2;
        title.Width=subject.Width=description.Width=full;
        FrameInput(title,34);
        var columns=new TableLayoutPanel{AutoSize=true,ColumnCount=2,Margin=new Padding(0,2,0,4)};
        int start=body.Controls.IndexOf(kind)-1;
        var kindLabel=body.Controls[start];
        var priorityLabel=body.Controls[body.Controls.IndexOf(priority)-1];
        kind.Width=priority.Width=half;
        columns.Controls.Add(EditorGroup(kindLabel,kind),0,0);
        columns.Controls.Add(EditorGroup(priorityLabel,priority),1,0);
        body.Controls.Add(columns);
        body.Controls.SetChildIndex(columns,start);
        description.Multiline=true;
        description.Height=72;
        description.ScrollBars=ScrollBars.Vertical;
        FrameInput(description,83);
    }
    void FrameInput(TextBox input,int height){
        int index=body.Controls.IndexOf(input);
        var surface=InputFrame(input,height);
        body.Controls.Add(surface);
        body.Controls.SetChildIndex(surface,index);
    }
    Panel InputFrame(TextBox input,int height){
        var surface=new Panel{Width=input.Width,Height=height,MinimumSize=new Size(0,height),BackColor=Color.Transparent};
        input.BorderStyle=BorderStyle.None;input.Dock=DockStyle.Fill;
        surface.Padding=new Padding(10,input.Multiline?8:9,10,6);
        surface.Paint+=(s,e)=>DrawSurface(e.Graphics,surface.ClientRectangle,9,FieldColor,FieldColor,
            input.Focused?(dark?Color.FromArgb(101,168,255):blue):FieldEdge);
        input.GotFocus+=(s,e)=>surface.Invalidate();
        input.LostFocus+=(s,e)=>surface.Invalidate();
        surface.Controls.Add(input);
        return surface;
    }
    static FlowLayoutPanel EditorGroup(Control label,Control input){
        var group=new FlowLayoutPanel{FlowDirection=FlowDirection.TopDown,WrapContents=false,AutoSize=true,
            AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=new Padding(0,0,12,0)};
        group.Controls.Add(label);group.Controls.Add(input);
        return group;
    }
    sealed class DateAndTime : FlowLayoutPanel {
        readonly DateTimePicker date,time;
        public event EventHandler ValueChanged;

        public DateAndTime(string label,DateTime value){
            AutoSize=true;
            AutoSizeMode=AutoSizeMode.GrowAndShrink;
            WrapContents=false;
            Margin=Padding.Empty;
            date=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy",Width=142,AccessibleName="Fecha de "+label,Value=value};
            time=new DateTimePicker{Format=DateTimePickerFormat.Custom,CustomFormat="HH:mm",Width=82,ShowUpDown=true,AccessibleName="Hora de "+label,Value=value};
            Controls.Add(date);Controls.Add(time);
            date.ValueChanged+=OnValueChanged;time.ValueChanged+=OnValueChanged;
        }

        public DateTime Value {
            get{return date.Value.Date.AddHours(time.Value.Hour).AddMinutes(time.Value.Minute);}
            set{if(Value!=value){date.Value=value;time.Value=value;}}
        }

        void OnValueChanged(object sender,EventArgs e){if(ValueChanged!=null)ValueChanged(this,EventArgs.Empty);}
    }
    void AccessPage(string title,string description,Func<Control> build){
        card.SuspendLayout();
        body.SuspendLayout();
        Control focus=null;
        try{
            Page(title);
            UpdateBodyPadding();
            LabelText(description);
            focus=build();
            ResizeAccessForm();
        }finally{
            card.ResumeLayout(false);
            body.ResumeLayout(true);
        }
        body.AutoScrollPosition=Point.Empty;
        if(focus!=null&&Visible)pageFocus=focus;
    }

    int AccessWidth(){return Math.Max(150,body.ClientSize.Width-body.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth-8);}

    void ResizeAccessForm(){
        int width=AccessWidth();
        bool compact=body.Height<400;
        foreach(Control child in body.Controls){
            if(child is TableLayoutPanel){child.MinimumSize=new Size(width,0);child.Width=width;}
            else if(child is Button){
                child.Width=width-AccessCellMargin.Horizontal;
                child.Height=compact?34:40;
                child.Margin=compact?new Padding(3,2,3,2):new Padding(3,5,3,3);
            }
            else if(child is Label){
                child.MaximumSize=new Size(width,0);
                child.Margin=compact?new Padding(3,3,3,2):new Padding(3,8,3,4);
            }
        }
        if(accessStatus!=null){
            accessStatus.MinimumSize=new Size(0,compact?0:20);
            accessStatus.Visible=!compact||accessStatus.Text.Length>0;
        }
    }

    TableLayoutPanel AccessGrid(bool registration){
        var grid=new TableLayoutPanel{Width=AccessWidth(),ColumnCount=registration?2:1,AutoSize=true,
            AutoSizeMode=AutoSizeMode.GrowAndShrink,GrowStyle=TableLayoutPanelGrowStyle.AddRows,Margin=new Padding(0)};
        for(int i=0;i<grid.ColumnCount;i++)grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/grid.ColumnCount));
        body.Controls.Add(grid);
        return grid;
    }

    TextBox AccessField(TableLayoutPanel grid,int column,int row,string name,bool secret=false,string value="",int span=1){
        var cell=new TableLayoutPanel{ColumnCount=1,RowCount=2,AutoSize=true,
            AutoSizeMode=AutoSizeMode.GrowAndShrink,Dock=DockStyle.Fill,Margin=AccessCellMargin,
            TabIndex=row*grid.ColumnCount+column};
        cell.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f));
        var label=new Label{Text=name,AutoSize=true,Margin=new Padding(0,2,0,3)};
        var field=new TextBox{Text=value,UseSystemPasswordChar=secret,AccessibleName=name,TabIndex=0};
        var frame=InputFrame(field,34);
        frame.Dock=DockStyle.Fill;
        frame.Margin=Padding.Empty;
        cell.Controls.Add(label,0,0);
        cell.Controls.Add(frame,0,1);
        grid.Controls.Add(cell,column,row);
        if(span>1)grid.SetColumnSpan(cell,span);
        PaintControl(cell);
        return field;
    }

    void AccessFeedback(){
        accessStatus=new Label{AutoSize=true,MinimumSize=new Size(0,20),AccessibleName="Estado del formulario",
            Margin=new Padding(3,6,3,4)};
        body.Controls.Add(accessStatus);
    }

    void SetAccessStatus(string message,bool error){
        if(accessStatus==null||accessStatus.IsDisposed)return;
        accessStatus.Tag=error?"error":"status";
        accessStatus.Text=message;
        accessStatus.Visible=body.Height>=400||message.Length>0;

        PaintControl(accessStatus);
        if(error&&message.Length>0)body.ScrollControlIntoView(accessStatus);
    }

    bool AccessRequired(params TextBox[] fields){
        var blank=fields.FirstOrDefault(input=>string.IsNullOrWhiteSpace(input.Text));
        if(blank==null)return true;
        SetAccessStatus("Completa el campo "+blank.AccessibleName+".",true);
        blank.Focus();
        return false;
    }

    async void SubmitAccess(Func<Task> submit){
        var status=accessStatus;
        var actions=body.Controls.OfType<Button>().Where(button=>button.Enabled).ToArray();
        foreach(var action in actions)action.Enabled=false;
        connection.Enabled=false;
        SetAccessStatus("Conectando…",false);
        try{
            await submit();
            if(accessStatus==status && status!=null && status.Text=="Conectando…")SetAccessStatus("",false);
        }catch(WebException){
            if(accessStatus==status)SetAccessStatus("No se pudo conectar con el servidor. Revisa la dirección e inténtalo de nuevo.",true);
        }catch(Exception error){
            if(accessStatus==status)SetAccessStatus(error.Message,true);
        }finally{
            if(session==null||!surfaceGuest)foreach(var action in actions)if(!action.IsDisposed)action.Enabled=true;
            if(!connection.IsDisposed)connection.Enabled=true;
        }
    }

    void ShowPasswords(params TextBox[] fields){
        var show=new CheckBox{AutoSize=true,Text="Mostrar contraseña",Margin=new Padding(3,6,3,7)};
        show.CheckedChanged+=(s,e)=>{foreach(var field in fields)field.UseSystemPasswordChar=!show.Checked;};
        body.Controls.Add(show);
    }
    void Today(){
        var query=Query();
        if(Write())Navigate("hoy",results=>{agenda=results[0];notices=Rows(results[1]["items"]);RenderToday();},"agenda"+query,"avisos");
        else Navigate("hoy",results=>{agenda=results[0];RenderToday();},"agenda"+query);
    }

    int ContentWidth(){return Math.Max(190,body.ClientSize.Width-body.Padding.Horizontal-SystemInformation.VerticalScrollBarWidth-8);}
    void ResizeTodayCards(){
        if(todayCards==null||todayCards.IsDisposed)return;
        int width=ContentWidth();
        int columns=width>=760?3:width>=515?2:1;
        int cardWidth=(width-12*columns)/columns;
        todayCards.SuspendLayout();
        try{
            todayCards.MinimumSize=new Size(width,0);
            todayCards.MaximumSize=new Size(width,0);
            todayCards.Width=width;
            foreach(Control card in todayCards.Controls){
                card.Width=cardWidth;
                foreach(var label in card.Controls.OfType<Label>())label.MaximumSize=new Size(cardWidth-30,0);
            }
        }finally{todayCards.ResumeLayout(true);}
    }

    FlowLayoutPanel OverviewCard(string title,string primary,string detail,string button,Action open){
        var surface=new BufferedFlow{Tag="card",Width=242,Height=177,FlowDirection=FlowDirection.TopDown,WrapContents=false,
            Margin=new Padding(3,4,9,7),Padding=new Padding(14,11,8,7),BackColor=Color.Transparent,Radius=14};
        surface.Controls.Add(new Label{Text=title,Tag="card-title",AutoSize=true,Font=new Font("Segoe UI Semibold",10),Margin=new Padding(0,0,0,8)});
        surface.Controls.Add(new Label{Text=primary,AutoSize=true,Font=new Font("Segoe UI Semibold",14),MaximumSize=new Size(210,52),
            AutoEllipsis=true,Margin=new Padding(0,0,0,5)});
        surface.Controls.Add(new Label{Text=detail,AutoSize=true,Margin=new Padding(0,0,0,8)});
        var link=new GlassButton{Text=button,AutoSize=true,FlatStyle=FlatStyle.Flat,Padding=new Padding(7,2,7,2),Margin=Padding.Empty};
        link.FlatAppearance.BorderSize=0;link.Click+=(s,e)=>Run(open);
        surface.Controls.Add(link);Quiet(link);
        todayCards.Controls.Add(surface);
        PaintControl(surface);
        return surface;
    }

    static string FormatAgendaTime(string value){
        DateTime local;
        return DateTime.TryParseExact(value,"yyyy-MM-dd'T'HH:mm",CultureInfo.InvariantCulture,DateTimeStyles.None,out local)
            ?local.ToString("ddd d MMM · HH:mm",new CultureInfo("es-CL")):value;
    }

    void RenderToday(){
        Page("Hoy");
        DateTime now=SantiagoNow();
        LabelText(now.ToString("dddd d 'de' MMMM",new CultureInfo("es-CL")));
        var owners=Rows(session["agendas"]);
        if(owners.Count>1){
            var who=Choice("Agenda del estudiante",owners.Select(x=>S(x,"name")));
            who.SelectedIndex=owners.FindIndex(x=>S(x,"id")==owner);
            who.SelectedIndexChanged+=(s,e)=>Run(()=>{owner=S(owners[who.SelectedIndex],"id");Today();});
        }
        if(Write())Button("Nueva actividad",()=>Editor(null));
        var slots=Rows(agenda["slots"]).Where(x=>Convert.ToInt32(x["day"])==((int)now.DayOfWeek+6)%7+1).ToList();
        var pending=Rows(agenda["activities"]).Where(x=>!Flag(x,"completed")).OrderBy(x=>S(x,"due")).ToList();
        var next=pending.Where(x=>DateTime.Parse(S(x,"due"))>=now).ToList();
        var first=next.FirstOrDefault();
        todayCards=new BufferedFlow{FlowDirection=FlowDirection.LeftToRight,WrapContents=true,AutoSize=true,
            AutoSizeMode=AutoSizeMode.GrowAndShrink,Margin=Padding.Empty,BackColor=Color.Transparent};
        todayCards.MinimumSize=new Size(ContentWidth(),0);
        body.Controls.Add(todayCards);
        OverviewCard("Próxima entrega",S(first,"title")==""?"Sin entregas próximas":S(first,"title"),
            FormatAgendaTime(S(first,"due")),first==null?"Ver actividades":"Ver entrega",()=>{if(first==null)Home();else Detail(first,false);});
        if(Write()){
            var notice=notices.FirstOrDefault(n=>S(n,"state")!="read");
            OverviewCard("Avisos",notice==null?"Sin avisos pendientes":S(notice,"title"),
                FormatAgendaTime(S(notice,"local_time")),"Ver avisos",Inbox);
        }
        OverviewCard("Horario",slots.Count==1?"1 clase hoy":slots.Count+" clases hoy",
            slots.Count==0?"Sin clases registradas":S(slots[0],"start")+" · "+S(slots[0],"name"),"Ver horario",Schedule);
        ResizeTodayCards();
        if(slots.Count>0){
            LabelText("Clases de hoy",15);
            foreach(var x in slots)LabelText(S(x,"start")+" – "+S(x,"finish")+" · "+S(x,"name"));
        }
        if(next.Count>1){
            LabelText("Siguientes entregas",15);
            foreach(var item in next.Skip(1).Take(5))Quiet(Button(FormatAgendaTime(S(item,"due"))+" · "+S(item,"title"),()=>Detail(item,false)));
        }
        var late=pending.Where(x=>DateTime.Parse(S(x,"due"))<now).ToList();
        if(late.Count>0){
            LabelText("Pendientes de días anteriores ("+late.Count+")",15);
            foreach(var item in late.Take(5))Quiet(Button(S(item,"title"),()=>Detail(item,false)));
        }
    }
}
}
