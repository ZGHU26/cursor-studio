using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using System.IO;
using System.Collections.Generic;

namespace MouseStudioV2
{
    static class Palette
    {
        public static Color Bg=Color.FromArgb(15,18,28),Side=Color.FromArgb(20,24,36),Card=Color.FromArgb(28,33,48),Line=Color.FromArgb(48,56,77),Text=Color.FromArgb(235,239,250),Muted=Color.FromArgb(155,167,193),Accent=Color.FromArgb(168,151,255);
        public static GraphicsPath Round(RectangleF r,float radius){GraphicsPath p=new GraphicsPath();float d=radius*2;p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;}
    }
    class SoftButton : Button
    {
        public bool Primary,Chosen;
        bool hover;
        protected virtual Rectangle TextBounds { get { return ClientRectangle; } }
        public SoftButton(){FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;Cursor=Cursors.Hand;BackColor=Palette.Bg;ForeColor=Palette.Text;SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);}
        protected override void OnMouseEnter(EventArgs e){hover=true;Invalidate();base.OnMouseEnter(e);}protected override void OnMouseLeave(EventArgs e){hover=false;Invalidate();base.OnMouseLeave(e);}
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;e.Graphics.Clear(BackColor);
            Color c=Primary?Palette.Accent:Chosen?Color.FromArgb(57,50,88):hover?Color.FromArgb(43,50,69):Palette.Card;
            using(GraphicsPath p=Palette.Round(new RectangleF(1,1,Width-3,Height-3),9))using(SolidBrush b=new SolidBrush(c))e.Graphics.FillPath(b,p);
            TextRenderer.DrawText(e.Graphics,Text,Font,TextBounds,Enabled?(Primary?Palette.Bg:ForeColor):Palette.Muted,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis);
            if(Focused)ControlPaint.DrawFocusRectangle(e.Graphics,new Rectangle(6,6,Width-12,Height-12),Palette.Accent,c);
        }
    }
    class ShapeCard : Control
    {
        public int Style;public bool Chosen;public Color Accent;
        public ShapeCard(int style){Style=style;Size=new Size(126,142);TabStop=true;Cursor=Cursors.Hand;AccessibleName=Artwork.Names[style];DoubleBuffered=true;}
        protected override void OnPaint(PaintEventArgs e)
        {
            float dpi=DpiSupport.ForControl(this);Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(Parent.BackColor);
            using(GraphicsPath p=Palette.Round(new RectangleF(1,1,Width-3,Height-3),12))using(SolidBrush b=new SolidBrush(Chosen?Color.FromArgb(46,40,72):Palette.Card))using(Pen pen=new Pen(Chosen?Accent:Palette.Line,Chosen?2:1)){g.FillPath(b,p);g.DrawPath(pen,p);}
            using(Bitmap b=Artwork.Render(Style,(int)(48*dpi),Accent))g.DrawImageUnscaled(b,(Width-b.Width)/2,(int)(22*dpi));
            TextRenderer.DrawText(g,Artwork.Names[Style],Font,new Rectangle(0,(int)(87*dpi),Width,(int)(24*dpi)),Palette.Text,TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,Chosen?"● 已选择":"点击选择",Font,new Rectangle(0,(int)(114*dpi),Width,(int)(20*dpi)),Chosen?Accent:Palette.Muted,TextFormatFlags.HorizontalCenter);
            if(Focused)ControlPaint.DrawFocusRectangle(g,new Rectangle(6,6,Width-12,Height-12));
        }
        protected override void OnKeyDown(KeyEventArgs e){base.OnKeyDown(e);if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){OnClick(EventArgs.Empty);e.Handled=true;}}
    }
    class PointerPreview : Control
    {
        public StudioSettings Settings;public event EventHandler HotspotChanged;
        public PointerPreview(){DoubleBuffered=true;BackColor=Palette.Side;Cursor=Cursors.Cross;}
        protected override void OnPaint(PaintEventArgs e)
        {
            float dpi=DpiSupport.ForControl(this);Graphics g=e.Graphics;g.Clear(BackColor);using(Pen p=new Pen(Color.FromArgb(34,42,61))){for(int x=0;x<Width;x+=20)g.DrawLine(p,x,0,x,Height);for(int y=0;y<Height;y+=20)g.DrawLine(p,0,y,Width,y);}
            if(Settings==null)return;int size=(int)(112*dpi),left=(Width-size)/2;
            using(Bitmap b=Artwork.Render(Settings.Style,size,Color.FromArgb(Settings.Accent)))g.DrawImageUnscaled(b,left,(int)(35*dpi));
            Point h=Artwork.Hotspot(Settings.Style,size);using(Pen p=new Pen(Color.FromArgb(255,204,109),1.5f)){g.DrawEllipse(p,left+h.X-4,(int)(35*dpi)+h.Y-4,8,8);g.DrawLine(p,left+h.X-7,(int)(35*dpi)+h.Y,left+h.X+7,(int)(35*dpi)+h.Y);g.DrawLine(p,left+h.X,(int)(35*dpi)+h.Y-7,left+h.X,(int)(35*dpi)+h.Y+7);}
            TextRenderer.DrawText(g,Artwork.Name(Settings.Style),Font,new Rectangle(0,(int)(170*dpi),Width,(int)(24*dpi)),Palette.Text,TextFormatFlags.HorizontalCenter);
            TextRenderer.DrawText(g,Settings.Style==8?"点击图片设置点击位置":"金色十字 = 点击位置",Font,new Rectangle(0,(int)(200*dpi),Width,(int)(24*dpi)),Palette.Muted,TextFormatFlags.HorizontalCenter);
        }
        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);float dpi=DpiSupport.ForControl(this);int size=(int)(112*dpi),x=e.X-(Width-size)/2,y=e.Y-(int)(35*dpi);if(Settings!=null&&Settings.Style==8&&x>=0&&y>=0&&x<size&&y<size){Settings.HotX=x/(float)size;Settings.HotY=y/(float)size;Artwork.ImportedHot=new PointF(Settings.HotX,Settings.HotY);Invalidate();if(HotspotChanged!=null)HotspotChanged(this,EventArgs.Empty);}
        }
    }
    class EffectPreview : Control
    {
        StudioSettings settings;Bitmap pointer;public StudioSettings Settings{get{return settings;}set{settings=value;if(pointer!=null){pointer.Dispose();pointer=null;}Invalidate();}}readonly Timer timer=new Timer();double phase;bool animation=true;
        public void SetAnimation(bool enabled){animation=enabled;timer.Enabled=animation&&Visible;}
        public EffectPreview(){DoubleBuffered=true;BackColor=Palette.Side;timer.Interval=33;timer.Tick+=delegate{if(Visible){phase+=.033;Invalidate();}};VisibleChanged+=delegate{timer.Enabled=Visible&&animation;};}
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;g.Clear(BackColor);if(Settings==null)return;
            Color c=Color.FromArgb(Settings.Accent);PointF now=new PointF(Width/2f+(float)Math.Sin(phase*1.3)*Width*.32f,Height/2f+(float)Math.Cos(phase*2.0)*Height*.20f);
            if(Settings.Trail!="off")for(int i=27;i>=0;i--){double t=phase-i*.022;PointF p=new PointF(Width/2f+(float)Math.Sin(t*1.3)*Width*.32f,Height/2f+(float)Math.Cos(t*2.0)*Height*.20f);float r=Math.Max(1,Settings.TrailWidth*(1-i/32f));using(SolidBrush b=new SolidBrush(Color.FromArgb((int)((1-i/29f)*150),c))){if(Settings.Trail=="sparkle"){g.FillEllipse(b,p.X-r/4,p.Y-r,r/2,r*2);g.FillEllipse(b,p.X-r,p.Y-r/4,r*2,r/2);}else g.FillEllipse(b,p.X-r/2,p.Y-r/2,r,r);}}
            if(Settings.Halo){using(SolidBrush b=new SolidBrush(Color.FromArgb(36,c)))g.FillEllipse(b,now.X-23,now.Y-23,46,46);using(Pen p=new Pen(Color.FromArgb(100,c),1.5f))g.DrawEllipse(p,now.X-23,now.Y-23,46,46);}
            if(Settings.ClickRipple){float r=(float)(phase%1.8)*29;using(Pen p=new Pen(Color.FromArgb((int)(180*(1-phase%1.8/1.8)),c),2))g.DrawEllipse(p,Width/2-r,Height/2-r,r*2,r*2);}
            if(pointer==null)pointer=Artwork.Render(Settings.Style,Settings.Size,c);Point h=Artwork.Hotspot(Settings.Style,Settings.Size);g.DrawImageUnscaled(pointer,(int)now.X-h.X,(int)now.Y-h.Y);
            TextRenderer.DrawText(g,"窗口内演示 · 点击应用后在桌面生效",Font,new Rectangle(10,Height-35,Width-20,24),Palette.Muted,TextFormatFlags.HorizontalCenter);
        }
        protected override void Dispose(bool disposing){if(disposing){timer.Dispose();if(pointer!=null){pointer.Dispose();pointer=null;}}base.Dispose(disposing);}
    }

    sealed partial class StudioForm : Form
    {
        StudioSettings settings;StudioSettings confirmedSettings;float appliedDpiScale=1;bool customEdited;readonly Dictionary<string,StudioSettings> profileCache=new Dictionary<string,StudioSettings>();readonly Label emptyProfiles=new Label();readonly CursorController controller;readonly EffectsEngine effects=new EffectsEngine();
        readonly NotifyIcon tray=new NotifyIcon();readonly Timer signalTimer=new Timer();
        readonly Panel body=new Panel();readonly Label status=new Label(),heading=new Label(),subtitle=new Label();
        readonly ShapeCard[] shapes=new ShapeCard[8]; readonly PointerPreview preview=new PointerPreview();readonly EffectPreview demo=new EffectPreview();
        readonly List<SoftButton> nav=new List<SoftButton>();readonly List<Control> pages=new List<Control>();readonly ListBox profiles=new ListBox();
        readonly EventWaitHandleProxy signals; bool loading,hotkey,exitRequested,quietExit,cleaned,savePending,closingPrompt;string saveWarning="";
        readonly Timer saveTimer=new Timer();readonly AppPreferences preferences;readonly bool startupLaunch,applyOnLaunch;readonly string launchNotice;StudioSettings appliedSettings;
        readonly StatusBadge badge=new StatusBadge();CheckBox autoStart,autoApply,startInTray;ComboBox closeAction;int currentPage;
        TrackBar size,trailLength,trailWidth,opacity;CheckBox links,halo,ripple,autoDpi;ComboBox trailType;
        public StudioForm(StudioSettings s,EventWaitHandleProxy eventSignals):this(s,eventSignals,AppPreferences.Load(),false,false,""){}
        public StudioForm(StudioSettings s,EventWaitHandleProxy eventSignals,AppPreferences appPreferences,bool startup,bool canApply,string notice)
        {
            settings=s;confirmedSettings=s.Copy();signals=eventSignals;preferences=appPreferences;startupLaunch=startup;applyOnLaunch=canApply;launchNotice=notice;controller=new CursorController();Text="鼠标指针 · Cursor Studio "+Updates.CurrentVersion.ToString(3);
            AutoScaleMode=AutoScaleMode.None;Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);BackColor=Palette.Bg;ForeColor=Palette.Text;ClientSize=new Size(1140,790);MinimumSize=new Size(900,640);StartPosition=FormStartPosition.CenterScreen;
            Rectangle work=Screen.PrimaryScreen.WorkingArea;MinimumSize=new Size(Math.Min(900,work.Width-24),Math.Min(640,work.Height-24));Size=new Size(Math.Min(Width,work.Width-24),Math.Min(Height,work.Height-24));
            using(Bitmap b=Artwork.Render(0,48,Palette.Accent)){IntPtr h=b.GetHicon();try{Icon=(Icon)Icon.FromHandle(h).Clone();}finally{Native.DestroyIcon(h);}}
            Panel sidebar=new Panel{Dock=DockStyle.Left,Width=184,BackColor=Palette.Side};Controls.Add(sidebar);
            Label brand=LabelAt(sidebar,"CURSOR\nSTUDIO",22,30,145,78,21,Palette.Text);brand.Font=new Font(Font.FontFamily,27,FontStyle.Bold,GraphicsUnit.Pixel);
            LabelAt(sidebar,"鼠标指针工作室",23,116,145,24,9,Palette.Muted);
            string[] names={"指针外观","移动与点击特效","我的方案","启动与关闭","使用与恢复"};
            for(int i=0;i<names.Length;i++){int index=i;SoftButton b=ButtonAt(sidebar,names[i],16,181+i*55,152,44,false);b.BackColor=Palette.Side;b.Click+=delegate{ShowPage(index);};nav.Add(b);}
            LabelAt(sidebar,Updates.CurrentVersion.ToString(3)+" · 本地便携版",24,475,145,26,10,Palette.Muted);LabelAt(sidebar,"快速恢复\nCtrl + Alt + R",24,515,145,56,10,Palette.Muted);
            badge.Location=new Point(20,591);badge.BackColor=Palette.Side;badge.Font=Font;sidebar.Controls.Add(badge);
            Panel main=new Panel{Dock=DockStyle.Fill,Padding=new Padding(28,18,24,12)};Controls.Add(main);main.BringToFront();
            Panel header=new HeaderPanel{Dock=DockStyle.Top,Height=98};main.Controls.Add(header);heading=LabelAt(header,"",10,6,830,42,23,Palette.Text);subtitle=LabelAt(header,"",12,57,830,28,11,Palette.Muted);
            Panel footer=new Panel{Dock=DockStyle.Bottom,Height=102};main.Controls.Add(footer);
            SoftButton apply=ButtonAt(footer,"应用当前方案",0,4,180,44,true);apply.Click+=delegate{ApplySettings();};
            SoftButton restore=ButtonAt(footer,"恢复原来指针",192,4,166,44,false);restore.Click+=delegate{RestoreSettings();};
            SoftButton hide=ButtonAt(footer,"收起到托盘",370,4,152,44,false);hide.Click+=delegate{MinimizeToTray(true);};
            InitializeUpdateUi(footer);
            status=LabelAt(footer,"",0,63,850,31,9,Palette.Muted);status.Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right;
            body.Dock=DockStyle.Fill;body.AutoScroll=true;main.Controls.Add(body);body.BringToFront();
            BuildAppearance();BuildEffects();BuildProfiles();BuildBehavior();BuildHelp();
            ContextMenuStrip menu=new ContextMenuStrip();menu.Items.Add("打开鼠标指针",null,delegate{ShowStudio();});menu.Items.Add("恢复原来指针",null,delegate{RestoreSettings();});menu.Items.Add("退出并恢复",null,delegate{RequestExit();});tray.Icon=Icon;tray.Text="鼠标指针 · Cursor Studio";tray.Visible=true;tray.ContextMenuStrip=menu;tray.DoubleClick+=delegate{ShowStudio();};
            signalTimer.Interval=350;signalTimer.Tick+=delegate{if(signals.Activate.WaitOne(0))ShowStudio();if(signals.Restore.WaitOne(0)&&RestoreSettings(true))signals.RestoreDone.Set();if(controller.Applied&&appliedSettings!=null&&appliedSettings.AutoDpi&&Math.Abs(appliedDpiScale-DpiSupport.PointerScale())>.01f){try{controller.Apply(appliedSettings);appliedDpiScale=DpiSupport.PointerScale();}catch(Exception ex){Storage.Log(ex);}}if(effects.LastError!=null){string error=effects.LastError;effects.Update(new EffectOptions());SetStatus("特效已停止："+error);}};signalTimer.Start();
            saveTimer.Interval=350;saveTimer.Tick+=delegate{FlushSettings();};
            SyncControls();ShowPage(0);SetStatus("已加载上次选择 · 点击「应用当前方案」启用");DpiSupport.ScaleForm(this);
        }
        Label LabelAt(Control parent,string text,int x,int y,int w,int h,float size,Color color){Label l=new Label{Text=text,Bounds=new Rectangle(x,y,w,h),ForeColor=color,Font=new Font(Font.FontFamily,size*1.5f,FontStyle.Regular,GraphicsUnit.Pixel),AutoEllipsis=true};parent.Controls.Add(l);return l;}
        SoftButton ButtonAt(Control parent,string text,int x,int y,int w,int h,bool primary){SoftButton b=new SoftButton{Text=text,Bounds=new Rectangle(x,y,w,h),Font=Font,Primary=primary};parent.Controls.Add(b);return b;}
        Panel Page(){Panel p=new Panel{Size=new Size(850,540),BackColor=Palette.Bg,Visible=false};pages.Add(p);body.Controls.Add(p);return p;}
        CheckBox Check(Control parent,string text,int x,int y,int w){CheckBox c=new CheckBox{Text=text,Bounds=new Rectangle(x,y,w,30),ForeColor=Palette.Text,BackColor=Palette.Bg,AutoSize=false};parent.Controls.Add(c);return c;}
        TrackBar Slider(Control parent,string text,int x,int y,int w,int min,int max,EventHandler changed)
        {
            Label l=LabelAt(parent,text,x,y,w,26,10,Palette.Text);TrackBar b=new TrackBar{Minimum=min,Maximum=max,TickStyle=TickStyle.None,BackColor=Palette.Bg,Bounds=new Rectangle(x-6,y+30,w+12,32),AccessibleName=text};parent.Controls.Add(b);b.ValueChanged+=delegate{l.Text=text+"  "+b.Value;b.AccessibleDescription=b.Value.ToString();if(!loading)changed(b,EventArgs.Empty);};return b;
        }
        void BuildAppearance()
        {
            Panel p=Page();LabelAt(p,"造型库",0,0,500,30,11,Palette.Text);
            for(int i=0;i<8;i++){int index=i;ShapeCard c=new ShapeCard(i){Location=new Point((i%4)*136,40+(i/4)*152),Font=new Font(Font.FontFamily,13,FontStyle.Regular,GraphicsUnit.Pixel)};shapes[i]=c;p.Controls.Add(c);c.Click+=delegate{settings.Style=index;Changed();};}
            ButtonAt(p,"＋ 导入自己的 PNG / CUR",0,361,308,42,false).Click+=delegate{Import();};ButtonAt(p,"导出 CUR 指针",320,361,214,42,false).Click+=delegate{Export();};
            LabelAt(p,"导入图片保留原色；可在右侧图片上点选点击位置。",0,416,540,27,9,Palette.Muted);
            links=Check(p,"链接上也使用所选造型",0,453,530);links.CheckedChanged+=delegate{if(!loading){settings.LinkShape=links.Checked;Changed();}};
            autoDpi=Check(p,"按显示器缩放比例调整指针大小",0,488,540);autoDpi.CheckedChanged+=delegate{if(!loading){settings.AutoDpi=autoDpi.Checked;Changed();}};
            preview.Bounds=new Rectangle(574,0,270,240);preview.Font=new Font(Font.FontFamily,13,FontStyle.Regular,GraphicsUnit.Pixel);preview.HotspotChanged+=delegate{Changed();};p.Controls.Add(preview);
            size=Slider(p,"指针大小 / px",574,261,270,24,96,delegate{settings.Size=size.Value;Changed();});
            LabelAt(p,"配色",574,345,270,26,10,Palette.Text);int[] colors={unchecked((int)0xffa897ff),unchecked((int)0xffff8cbd),unchecked((int)0xff57dfbd),unchecked((int)0xffffd279),unchecked((int)0xfff5f7ff),unchecked((int)0xff6fbdff)};
            for(int i=0;i<colors.Length;i++){int color=colors[i];SoftButton b=ButtonAt(p,"●",574+i*45,379,38,36,false);b.ForeColor=Color.FromArgb(color);b.Font=new Font(Font.FontFamily,25,FontStyle.Regular,GraphicsUnit.Pixel);b.AccessibleName="配色 "+(i+1);b.Click+=delegate{settings.Accent=color;Changed();};}
            ButtonAt(p,"自定义颜色",574,431,270,39,false).Click+=delegate{using(ColorDialog d=new ColorDialog{Color=Color.FromArgb(settings.Accent),FullOpen=true})if(d.ShowDialog(this)==DialogResult.OK){settings.Accent=d.Color.ToArgb();Changed();}};
            LabelAt(p,"左侧预览放大显示，大小以滑块数值为准。",574,486,270,48,9,Palette.Muted);
        }
        void BuildEffects()
        {
            Panel p=Page();demo.Bounds=new Rectangle(0,0,850,226);demo.Font=new Font(Font.FontFamily,13,FontStyle.Regular,GraphicsUnit.Pixel);p.Controls.Add(demo);
            LabelAt(p,"拖尾风格",0,246,170,28,11,Palette.Text);
            trailType=new DarkComboBox{Bounds=new Rectangle(178,246,240,34),AccessibleName="拖尾风格"};trailType.Items.AddRange(new object[]{"关闭拖尾","柔光点阵","流动丝带","星尘粒子"});p.Controls.Add(trailType);trailType.SelectedIndexChanged+=delegate{if(!loading&&trailType.SelectedIndex>=0){settings.Trail=new string[]{"off","dots","ribbon","sparkle"}[trailType.SelectedIndex];Changed();}};
            trailLength=Slider(p,"拖尾长度",0,298,395,10,100,delegate{settings.TrailLength=trailLength.Value;Changed();});trailWidth=Slider(p,"轨迹粗细",451,298,395,2,20,delegate{settings.TrailWidth=trailWidth.Value;Changed();});
            opacity=Slider(p,"特效可见度 / %",0,389,395,15,100,delegate{settings.Opacity=opacity.Value;Changed();});
            halo=Check(p,"跟随光圈",451,391,350);halo.CheckedChanged+=delegate{if(!loading){settings.Halo=halo.Checked;Changed();}};
            ripple=Check(p,"点击涟漪（左键 / 右键）",451,435,380);ripple.CheckedChanged+=delegate{if(!loading){settings.ClickRipple=ripple.Checked;Changed();}};
            LabelAt(p,"特效使用外观页的配色。点击应用后生效；Ctrl + Alt + R 可快速恢复。",0,493,850,35,9,Palette.Muted);
        }
        void BuildProfiles()
        {
            Panel p=Page();LabelAt(p,"精选搭配",0,0,840,30,12,Palette.Text);
            string[] names={"薄荷专注","粉色甜心","星尘漫游","极简高对比"};string[] notes={"箭头 + 轻柔点阵","爱心 + 丝带 + 点击涟漪","星光 + 粒子 + 跟随光圈","白色箭头 · 关闭所有特效"};
            for(int i=0;i<4;i++){int index=i;ButtonAt(p,names[i],(i%2)*435,45+(i/2)*100,410,47,false).Click+=delegate{BuiltIn(index);};LabelAt(p,notes[i],(i%2)*435+12,97+(i/2)*100,400,26,9,Palette.Muted);}
            LabelAt(p,"我的收藏",0,278,500,30,12,Palette.Text);profiles.Bounds=new Rectangle(0,320,540,180);profiles.BackColor=Palette.Card;profiles.ForeColor=Palette.Text;profiles.Font=Font;profiles.BorderStyle=BorderStyle.None;profiles.ItemHeight=32;profiles.IntegralHeight=false;p.Controls.Add(profiles);
            profiles.DrawMode=DrawMode.OwnerDrawFixed;profiles.ItemHeight=56;profiles.DrawItem+=DrawProfile;profiles.DoubleClick+=delegate{LoadProfile();};emptyProfiles.Text="还没有收藏 · 修改配色后点击应用即可保存";emptyProfiles.ForeColor=Palette.Muted;emptyProfiles.BackColor=Palette.Card;emptyProfiles.Bounds=new Rectangle(16,350,510,50);p.Controls.Add(emptyProfiles);emptyProfiles.BringToFront();
            ButtonAt(p,"保存当前方案",575,320,270,42,true).Click+=delegate{SaveProfile();};ButtonAt(p,"使用选中方案",575,377,270,42,false).Click+=delegate{LoadProfile();};ButtonAt(p,"打开方案文件夹",575,434,270,42,false).Click+=delegate{Directory.CreateDirectory(Storage.Presets);System.Diagnostics.Process.Start("explorer.exe",Storage.Presets);};RefreshProfiles();
        }
        void BuildBehavior()
        {
            Panel p=Page();LabelAt(p,"启动方式",0,0,840,32,14,Palette.Text);
            autoStart=Check(p,"登录 Windows 时自动启动",18,53,780);autoStart.CheckedChanged+=delegate{if(loading)return;try{StartupRegistration.SetEnabled(autoStart.Checked,Application.ExecutablePath);SetStatus(autoStart.Checked?"已开启登录 Windows 后自动启动":"已关闭开机自动启动");}catch(Exception ex){MessageBox.Show(this,"启动设置未能更新："+ex.Message,"开机启动");}SyncBehavior();};
            autoApply=Check(p,"启动后自动应用上次记住的设置",18,104,780);autoApply.CheckedChanged+=delegate{if(!loading){preferences.AutoApply=autoApply.Checked;SavePreferences();}};
            startInTray=Check(p,"开机启动时收起到托盘",18,155,780);startInTray.CheckedChanged+=delegate{if(!loading){preferences.StartupInTray=startInTray.Checked;SavePreferences();}};
            LabelAt(p,"开机后台运行；双击托盘图标或重新打开程序即可显示窗口。",20,205,800,30,10,Palette.Muted);
            checkUpdates=Check(p,"自动检查新版本（提示后，点击刷新图标更新）",18,234,780);checkUpdates.CheckedChanged+=delegate{if(!loading){preferences.CheckUpdates=checkUpdates.Checked;SavePreferences();}};
            LabelAt(p,"关闭窗口",0,270,840,32,14,Palette.Text);LabelAt(p,"点击右上角 × 时",18,326,300,32,11,Palette.Text);
            closeAction=new DarkComboBox{Bounds=new Rectangle(310,326,470,36),AccessibleName="关闭窗口时"};closeAction.Items.AddRange(new object[]{"每次询问（默认最小化到托盘）","直接最小化到托盘","直接退出并恢复指针"});p.Controls.Add(closeAction);
            closeAction.SelectedIndexChanged+=delegate{if(!loading&&closeAction.SelectedIndex>=0){preferences.CloseAction=new string[]{"ask","tray","exit"}[closeAction.SelectedIndex];SavePreferences();}};
            LabelAt(p,"最小化到托盘会继续保留效果；退出程序会恢复原指针。\n托盘右键「退出并恢复」始终可以直接退出。\nWindows 关机或注销时自动恢复并退出，不弹出询问。",18,389,800,94,11,Palette.Muted);
            ButtonAt(p,"恢复每次询问",18,490,220,40,false).Click+=delegate{preferences.CloseAction="ask";SavePreferences();SyncBehavior();};SyncBehavior();
        }
        void SyncBehavior(){bool before=loading;loading=true;autoStart.Checked=StartupRegistration.IsEnabled(Application.ExecutablePath);autoApply.Checked=preferences.AutoApply;checkUpdates.Checked=preferences.CheckUpdates;startInTray.Checked=preferences.StartupInTray;closeAction.SelectedIndex=Array.IndexOf(new string[]{"ask","tray","exit"},AppPreferences.ResolveAction(preferences.CloseAction));loading=before;}
        void SavePreferences(){try{preferences.Save();SetStatus("启动与关闭偏好已保存");}catch(Exception ex){Storage.Log(ex);SetStatus("偏好保存失败，请检查软件文件夹");}}
        void MinimizeToTray(bool notify){FlushSettings();demo.SetAnimation(false);Hide();if(notify)tray.ShowBalloonTip(1800,"鼠标指针","程序仍在托盘运行。双击图标打开；右键可以退出并恢复。",ToolTipIcon.Info);}
        public void RequestExit(bool quiet=false){exitRequested=true;quietExit=quiet;Close();}
        void BuildHelp()
        {
            Panel p=Page();LabelAt(p,"快速开始",0,0,840,35,15,Palette.Text);
            LabelAt(p,"1   在外观页选择造型、颜色和大小。\n2   在特效页选择拖尾、跟随光圈或点击涟漪。\n3   点击下方「应用当前方案」，即可在桌面中使用。\n4   喜欢的搭配可保存在「我的方案」。",0,56,840,146,11,Palette.Text);
            LabelAt(p,"恢复与退出",0,222,840,32,15,Palette.Text);
            LabelAt(p,"点击「恢复原来指针」或按 Ctrl + Alt + R，停止全部特效并还原。\n点击 × 会询问收起到托盘还是退出，托盘中继续保留效果。\n托盘右键「退出并恢复」会直接退出；关机和注销不会弹出询问。\n如果发生异常，可以运行主文件夹中的「恢复系统鼠标.cmd」。",0,274,840,120,10,Palette.Muted);
            LabelAt(p,"使用范围",0,407,840,32,15,Palette.Text);
            LabelAt(p,"设置保存在软件旁边的「数据」文件夹，无需安装或联网。\n某些游戏、全屏独占窗口和安全桌面可能使用自己的指针或遮挡特效。\n参考的 GitHub 项目与许可证见「开源参考与许可.txt」。",0,454,840,96,10,Palette.Muted);
        }
        void ShowPage(int index)
        {
            currentPage=index;string[] titles={"你的指针，你的风格。","让每次移动，都有一点不同。","把喜欢的搭配，留在这里。","按你的习惯，安静地运行。","简单使用，随时还原。"};string[] subtitles={"挑选造型、配色与大小，也可以导入自己的图片。","柔光点阵、流动丝带、星尘与点击反馈，自由组合。","精选搭配一键载入，自定义方案会保存在软件文件夹中。","设置登录启动、自动应用与关闭窗口后的动作。","了解快捷恢复、托盘运行和使用范围。"};
            heading.Text=titles[index];subtitle.Text=subtitles[index];body.SuspendLayout();for(int i=0;i<pages.Count;i++){pages[i].Visible=i==index;nav[i].Chosen=i==index;nav[i].Invalidate();}body.AutoScrollPosition=Point.Empty;body.AutoScrollMinSize=pages[index].Size;body.ResumeLayout();demo.SetAnimation(Visible&&WindowState!=FormWindowState.Minimized&&index==1);if(index==2)RefreshProfiles();
        }
        void Changed(bool offerSave=true){if(loading)return;customEdited=offerSave;settings.Normalize();SyncPreviews();savePending=true;saveTimer.Stop();saveTimer.Start();SetStatus(controller.Applied?"当前效果仍在使用 · 修改后点击应用，可收藏新搭配":"设置会自动记住 · 点击应用，可收藏新搭配");}
        internal void CancelChanges(){saveTimer.Stop();settings=confirmedSettings.Copy();Assets.SelectImport(settings);customEdited=false;savePending=true;SyncControls();FlushSettings();SetStatus("已取消本次修改，并恢复上次确认的设置");}
        void FlushSettings(){saveTimer.Stop();if(!savePending)return;try{Storage.Save(settings,Storage.SettingsFile);saveWarning="";savePending=false;}catch(Exception e){Storage.Log(e);saveWarning=" · 设置保存失败";SetStatus("当前选择未能保存，请检查软件文件夹");}}
        void SyncPreviews(){for(int i=0;i<8;i++){shapes[i].Chosen=i==settings.Style;shapes[i].Accent=Color.FromArgb(settings.Accent);shapes[i].Invalidate();}preview.Settings=settings;preview.Invalidate();demo.Settings=settings;demo.Invalidate();}
        void SyncControls(){loading=true;autoDpi.Checked=settings.AutoDpi;size.Value=settings.Size;links.Checked=settings.LinkShape;trailLength.Value=settings.TrailLength;trailWidth.Value=settings.TrailWidth;opacity.Value=settings.Opacity;halo.Checked=settings.Halo;ripple.Checked=settings.ClickRipple;trailType.SelectedIndex=Array.IndexOf(new string[]{"off","dots","ribbon","sparkle"},settings.Trail);loading=false;SyncPreviews();}
        void SetStatus(string text){status.Text=(controller.Applied?"●  ":"○  ")+text+saveWarning+(IsHandleCreated&&!hotkey?" · 恢复快捷键被占用，请使用按钮":"");status.ForeColor=controller.Applied?Color.FromArgb(112,226,193):Palette.Muted;badge.Applied=controller.Applied;badge.Pending=controller.Applied&&!settings.SameVisual(appliedSettings);badge.Text=badge.Pending?"有待应用修改":controller.Applied?"效果运行中":"效果已暂停";badge.Invalidate();}
        void ApplySettings(bool quiet=false,bool askSave=true)
        {
            string saved=null;if(askSave&&customEdited){using(SaveSchemeDialog dialog=new SaveSchemeDialog(settings)){DialogResult choice=dialog.ShowDialog(this);if(choice==DialogResult.Cancel){CancelChanges();return;}if(choice==DialogResult.OK){saved=dialog.SchemeName;}customEdited=false;}}
            try{settings.Normalize();controller.Apply(settings);effects.Update(settings.Effects());if(effects.LastError!=null)throw new Exception(effects.LastError);appliedSettings=settings.Copy();confirmedSettings=settings.Copy();appliedDpiScale=DpiSupport.PointerScale();FlushSettings();try{Storage.Save(appliedSettings,Storage.AppliedFile);}catch(Exception save){Storage.Log(save);saveWarning=" · 已应用，但启动方案保存失败";}SetStatus("正在使用："+Artwork.Name(settings.Style)+" · "+settings.Size+" px · "+(settings.Trail=="off"?"无拖尾":trailType.Text));}
            catch(Exception ex){effects.Stop();try{controller.Restore();}catch(Exception restore){Storage.Log(restore);}Storage.Log(ex);SetStatus("应用没有完成，已尝试恢复原设置");if(!quiet)MessageBox.Show(this,ex.Message,"无法应用",MessageBoxButtons.OK,MessageBoxIcon.Error);}
            if(saved!=null&&controller.Applied&&settings.SameVisual(appliedSettings)){if(PersistProfile(saved)){ShowPage(2);profiles.SelectedItem=Storage.SafeName(saved);}else SetStatus("当前设置已应用，未覆盖或保存收藏");}
        }
        public bool RestoreSettings(bool quiet=false){effects.Stop();try{controller.Restore();SetStatus("已恢复原来的指针和系统拖尾设置");return true;}catch(Exception ex){Storage.Log(ex);SetStatus("恢复未完成，请运行文件夹内的恢复工具");if(!quiet)MessageBox.Show(this,ex.Message,"恢复指针");return false;}}
        void Import()
        {
            using(OpenFileDialog d=new OpenFileDialog{Title="选择 PNG 图片或静态 CUR 指针",Filter="PNG 图片或 CUR 指针|*.png;*.cur"})
            {
                if(d.ShowDialog(this)!=DialogResult.OK)return;try{PointF hot;settings.ImportedFile=Assets.Import(d.FileName,out hot);settings.HotX=hot.X;settings.HotY=hot.Y;settings.Style=8;Assets.SelectImport(settings);Changed();SetStatus("已导入 · 在预览图片上点选点击位置，再点击应用");}catch(Exception ex){Storage.Log(ex);MessageBox.Show(this,ex.Message,"无法导入");}
            }
        }
        void Export(){using(SaveFileDialog d=new SaveFileDialog{Filter="Windows 指针|*.cur",FileName="我的鼠标指针.cur"})if(d.ShowDialog(this)==DialogResult.OK)try{using(Bitmap b=Artwork.Render(settings.Style,settings.Size,Color.FromArgb(settings.Accent)))Assets.ExportCursor(b,Artwork.Hotspot(settings.Style,settings.Size),d.FileName);SetStatus("已导出 CUR 指针文件");}catch(Exception ex){MessageBox.Show(this,ex.Message,"导出失败");}}
        void BuiltIn(int id)
        {
            FlushSettings();settings=new StudioSettings();if(id==0){settings.Accent=unchecked((int)0xff57dfbd);settings.Trail="dots";settings.TrailLength=32;settings.TrailWidth=6;}if(id==1){settings.Style=2;settings.Accent=unchecked((int)0xffff8cbd);settings.Trail="ribbon";settings.ClickRipple=true;}if(id==2){settings.Style=5;settings.Trail="sparkle";settings.Halo=true;settings.ClickRipple=true;}if(id==3){settings.Accent=unchecked((int)0xfff5f7ff);settings.Size=32;}SyncControls();Changed(false);ShowPage(0);
        }
        void RefreshProfiles(){string selected=profiles.SelectedItem as string;profiles.Items.Clear();profileCache.Clear();if(Directory.Exists(Storage.Presets)){string[] files=Directory.GetFiles(Storage.Presets,"*.xml");Array.Sort(files,StringComparer.CurrentCultureIgnoreCase);foreach(string f in files){string n=Path.GetFileNameWithoutExtension(f);StudioSettings item=Storage.Load(f);if(Storage.LastError.Length==0)profileCache[n]=item;profiles.Items.Add(n);}}emptyProfiles.Visible=profiles.Items.Count==0;if(selected!=null)profiles.SelectedItem=selected;}
        void DrawProfile(object sender,DrawItemEventArgs e){if(e.Index<0)return;string n=(string)profiles.Items[e.Index];bool selected=(e.State&DrawItemState.Selected)!=0;using(SolidBrush b=new SolidBrush(selected?Color.FromArgb(56,47,83):Palette.Card))e.Graphics.FillRectangle(b,e.Bounds);StudioSettings s;if(profileCache.TryGetValue(n,out s)){if(s.Style<8)using(Bitmap b=Artwork.Render(s.Style,32,Color.FromArgb(s.Accent)))e.Graphics.DrawImageUnscaled(b,e.Bounds.X+12,e.Bounds.Y+12);else using(SolidBrush b=new SolidBrush(Color.FromArgb(s.Accent)))e.Graphics.FillEllipse(b,e.Bounds.X+18,e.Bounds.Y+18,20,20);TextRenderer.DrawText(e.Graphics,Artwork.Name(s.Style)+" · "+s.Size+" px · #"+(s.Accent&0xffffff).ToString("X6"),Font,new Rectangle(e.Bounds.X+58,e.Bounds.Y+30,e.Bounds.Width-64,22),Palette.Muted,TextFormatFlags.Left|TextFormatFlags.EndEllipsis);}TextRenderer.DrawText(e.Graphics,profileCache.ContainsKey(n)?n:n+"（文件损坏）",Font,new Rectangle(e.Bounds.X+58,e.Bounds.Y+5,e.Bounds.Width-64,24),Palette.Text,TextFormatFlags.Left|TextFormatFlags.EndEllipsis);e.DrawFocusRectangle();}
        bool PersistProfile(string name){string safe=Storage.SafeName(name),file=Path.Combine(Storage.Presets,safe+".xml");if(File.Exists(file)&&MessageBox.Show(this,"覆盖同名方案？","保存方案",MessageBoxButtons.YesNo)!=DialogResult.Yes)return false;try{FlushSettings();Storage.Save(settings.Copy(),file);RefreshProfiles();profiles.SelectedItem=safe;customEdited=false;SetStatus("方案已保存："+safe);return true;}catch(Exception ex){MessageBox.Show(this,ex.Message,"保存失败");return false;}}
        void SaveProfile(){using(SaveSchemeDialog dialog=new SaveSchemeDialog(settings)){if(dialog.ShowDialog(this)==DialogResult.OK&&PersistProfile(dialog.SchemeName))ShowPage(2);}}
        void LoadProfile(){if(profiles.SelectedItem==null){SetStatus("请先在列表中选择一个方案");return;}StudioSettings loaded=Storage.Load(Path.Combine(Storage.Presets,profiles.SelectedItem+".xml"));if(Storage.LastError.Length>0){MessageBox.Show(this,"所选方案损坏，当前选择保持不变。\n"+Storage.LastError,"载入方案失败");return;}try{Assets.SelectImport(loaded);FlushSettings();settings=loaded;SyncControls();Changed(false);ApplySettings(false,false);ShowPage(0);}catch(Exception ex){MessageBox.Show(this,"自定义图片无法载入："+ex.Message,"载入方案");}}
        void ShowStudio(){Show();WindowState=FormWindowState.Normal;demo.SetAnimation(currentPage==1);Activate();}
        protected override void OnShown(EventArgs e){base.OnShown(e);StartUpdateChecks();BeginInvoke(new Action(delegate{if(applyOnLaunch)ApplySettings(startupLaunch,false);if(!string.IsNullOrEmpty(launchNotice))SetStatus(launchNotice);if(startupLaunch&&preferences.StartupInTray&&string.IsNullOrEmpty(launchNotice)&&(!applyOnLaunch||controller.Applied))MinimizeToTray(false);}));}
        protected override void OnResize(EventArgs e){base.OnResize(e);if(demo!=null)demo.SetAnimation(Visible&&WindowState!=FormWindowState.Minimized&&currentPage==1);}
        protected override void OnHandleCreated(EventArgs e){base.OnHandleCreated(e);hotkey=Native.RegisterHotKey(Handle,0x4353,0x4003,0x52);}
        protected override void WndProc(ref Message m){if(m.Msg==0x0312&&m.WParam.ToInt32()==0x4353){RestoreSettings();return;}base.WndProc(ref m);}
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if(e.CloseReason==CloseReason.UserClosing&&!exitRequested)
            {
                if(closingPrompt){e.Cancel=true;return;}string action=AppPreferences.ResolveAction(preferences.CloseAction);
                if(action=="ask"){closingPrompt=true;try{using(CloseChoiceDialog dialog=new CloseChoiceDialog()){dialog.ShowDialog(this);action=dialog.Choice;if(dialog.RememberChoice&&(action=="tray"||action=="exit")){preferences.CloseAction=action;SavePreferences();SyncBehavior();}}}finally{closingPrompt=false;}}
                if(action=="tray"){e.Cancel=true;MinimizeToTray(true);base.OnFormClosing(e);return;}
                if(action!="exit"){e.Cancel=true;base.OnFormClosing(e);return;}
            }
            FlushSettings();if(!RestoreSettings(quietExit||e.CloseReason!=CloseReason.UserClosing)&&e.CloseReason==CloseReason.UserClosing&&!quietExit){e.Cancel=true;exitRequested=false;}base.OnFormClosing(e);
        }
        protected override void OnFormClosed(FormClosedEventArgs e){Cleanup();base.OnFormClosed(e);}
        void Cleanup(){if(cleaned)return;cleaned=true;StopUpdateChecks();FlushSettings();if(hotkey&&IsHandleCreated)Native.UnregisterHotKey(Handle,0x4353);signalTimer.Dispose();saveTimer.Dispose();effects.Dispose();if(controller!=null)controller.Dispose();tray.Visible=false;tray.Dispose();}
        protected override void Dispose(bool disposing){if(disposing)Cleanup();base.Dispose(disposing);}
    }
}






