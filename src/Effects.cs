using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace MouseStudioV2
{
    public class EffectOptions
    {
        public string Trail = "off";
        public int TrailLength = 45;
        public int TrailWidth = 8;
        public bool Halo;
        public bool ClickRipple;
        public int Opacity = 75;
        public Color Color = Color.FromArgb(159,144,255);
    }

    // UI-thread component. It does not hook or alter mouse input, create a taskbar item,
    // activate a window, or persist operating-system settings.
    public sealed class EffectsEngine : IDisposable
    {
        sealed class Dot { public PointF P; public long T; public int Seed; }
        sealed class Ripple { public PointF P; public long T; public bool Right; }
        readonly List<Dot> dots = new List<Dot>();
        readonly List<Ripple> ripples = new List<Ripple>();
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly System.Windows.Forms.Timer timer;
        EffectOptions options = new EffectOptions();
        AlphaOverlay overlay;
        Point last;
        bool hasLast, leftDown, rightDown, dirty, disposed;
        int serial;
        public bool Running { get { return timer.Enabled; } }
        public string LastError { get; private set; }
        public EffectsEngine()
        {
            timer = new System.Windows.Forms.Timer(); timer.Interval = 16;
            timer.Tick += Tick;
        }
        static int Clamp(int n,int low,int high) { return Math.Min(high,Math.Max(low,n)); }
        public void Update(EffectOptions value)
        {
            if(disposed) throw new ObjectDisposedException("EffectsEngine");
            if(value == null) throw new ArgumentNullException("value");
            LastError=null;
            options = new EffectOptions { Trail = value.Trail == "dots" || value.Trail == "ribbon" || value.Trail == "sparkle" ? value.Trail : "off",
                TrailLength=Clamp(value.TrailLength,10,100), TrailWidth=Clamp(value.TrailWidth,2,20),
                Halo=value.Halo, ClickRipple=value.ClickRipple, Opacity=Clamp(value.Opacity,0,100), Color=Color.FromArgb(255,value.Color) };
            if(options.Opacity==0 || (options.Trail=="off" && !options.Halo && !options.ClickRipple)) { Stop(); return; }
            dots.Clear(); ripples.Clear(); hasLast=false; dirty=true; LastError=null;
            leftDown=(GetAsyncKeyState(1)&0x8000)!=0; rightDown=(GetAsyncKeyState(2)&0x8000)!=0;
            if(overlay==null || overlay.IsDisposed) overlay=new AlphaOverlay();
            timer.Interval=16; timer.Start(); Tick(this,EventArgs.Empty);
        }
        public void Stop()
        {
            timer.Stop(); dots.Clear(); ripples.Clear(); hasLast=false;
            if(overlay!=null) { overlay.Dispose(); overlay=null; }
        }
        public void Dispose() { if(disposed)return; Stop();timer.Dispose();clock.Stop();disposed=true; }
        void Tick(object sender,EventArgs args)
        {
            try { Step(); }
            catch(Exception ex) { LastError=ex.Message; Stop(); }
        }
        void Step()
        {
            Point current=Cursor.Position; long now=clock.ElapsedMilliseconds;
            bool moved=!hasLast || current!=last;
            long life=150+options.TrailLength*8;
            bool removed=false;
            while(dots.Count>0 && now-dots[0].T>=life) { dots.RemoveAt(0); removed=true; }
            for(int i=ripples.Count-1;i>=0;i--)
                if(now-ripples[i].T>=500 || Distance(ripples[i].P,current)>1400) { ripples.RemoveAt(i); removed=true; }
            bool l=(GetAsyncKeyState(1)&0x8000)!=0, r=(GetAsyncKeyState(2)&0x8000)!=0;
            if(options.ClickRipple && ((l&&!leftDown)||(r&&!rightDown)))
            {
                if(ripples.Count>=8)ripples.RemoveAt(0);
                ripples.Add(new Ripple{P=current,T=now,Right=r&&!rightDown});dirty=true;
            }
            leftDown=l;rightDown=r;
            if(moved && options.Trail!="off")
            {
                double distance=hasLast?Distance(last,current):0;
                if(distance>700) dots.Clear();
                // Fill gaps for quick movements, but bound samples and allocations.
                int steps=hasLast && distance<=700?Math.Min(24,Math.Max(1,(int)(distance/12))):1;
                for(int i=1;i<=steps;i++)
                {
                    float t=(float)i/steps;
                    PointF p=hasLast && distance<=700?new PointF(last.X+(current.X-last.X)*t,last.Y+(current.Y-last.Y)*t):current;
                    if(dots.Count==0 || Distance(dots[dots.Count-1].P,p)>=2)
                        dots.Add(new Dot{P=p,T=now,Seed=serial++});
                }
                while(dots.Count>180)dots.RemoveAt(0);
            }
            last=current; hasLast=true;
            bool animated=dots.Count>0 || ripples.Count>0;
            timer.Interval=animated || moved?16:40;
            if(!dirty && !moved && !removed && !animated)return;
            dirty=false;
            if(!options.Halo && dots.Count==0 && ripples.Count==0) { overlay.HideNative();return; }
            Rectangle bounds=BoundsFor(current);
            // A pointer teleport or two remote clicks must not allocate a whole
            // virtual desktop bitmap. Drop the older fading marks first.
            while((bounds.Width>2048 || bounds.Height>1536 || (long)bounds.Width*bounds.Height>1500000) && (dots.Count>1 || ripples.Count>0))
            {
                if(dots.Count>1)dots.RemoveAt(0);else ripples.RemoveAt(0);
                bounds=BoundsFor(current);
            }
            if(bounds.Width<1 || bounds.Height<1)return;
            using(Bitmap image=new Bitmap(bounds.Width,bounds.Height,PixelFormat.Format32bppPArgb))
            using(Graphics g=Graphics.FromImage(image))
            {
                g.Clear(Color.Transparent);g.SmoothingMode=SmoothingMode.AntiAlias;
                g.CompositingMode=CompositingMode.SourceOver;g.CompositingQuality=CompositingQuality.HighQuality;
                g.TranslateTransform(-bounds.Left,-bounds.Top);
                if(options.Halo)DrawHalo(g,current);
                DrawTrail(g,now,life);
                foreach(Ripple ripple in ripples)DrawRipple(g,ripple,now);
                overlay.Present(image,bounds.Location,(byte)(options.Opacity*255/100));
            }
        }
        Rectangle BoundsFor(Point p)
        {
            float minX=p.X,minY=p.Y,maxX=p.X,maxY=p.Y;
            foreach(Dot d in dots){minX=Math.Min(minX,d.P.X);minY=Math.Min(minY,d.P.Y);maxX=Math.Max(maxX,d.P.X);maxY=Math.Max(maxY,d.P.Y);}
            foreach(Ripple r in ripples){minX=Math.Min(minX,r.P.X);minY=Math.Min(minY,r.P.Y);maxX=Math.Max(maxX,r.P.X);maxY=Math.Max(maxY,r.P.Y);}
            const int pad=64;
            return Rectangle.FromLTRB((int)Math.Floor(minX)-pad,(int)Math.Floor(minY)-pad,(int)Math.Ceiling(maxX)+pad+1,(int)Math.Ceiling(maxY)+pad+1);
        }
        static double Distance(PointF a,PointF b) { double x=a.X-b.X,y=a.Y-b.Y;return Math.Sqrt(x*x+y*y); }
        Color Tint(int a) { return Color.FromArgb(Clamp(a,0,255),options.Color); }
        void DrawHalo(Graphics g,Point p)
        {
            float radius=23+options.TrailWidth*.45f;
            using(GraphicsPath path=new GraphicsPath())
            {
                path.AddEllipse(p.X-radius,p.Y-radius,radius*2,radius*2);
                using(PathGradientBrush brush=new PathGradientBrush(path))
                {brush.CenterColor=Tint(42);brush.SurroundColors=new Color[]{Tint(0)};g.FillPath(brush,path);}
            }
            using(Pen pen=new Pen(Tint(155),1.8f))g.DrawEllipse(pen,p.X-radius*.66f,p.Y-radius*.66f,radius*1.32f,radius*1.32f);
        }
        void DrawTrail(Graphics g,long now,long life)
        {
            if(options.Trail=="off")return;
            for(int i=0;i<dots.Count;i++)
            {
                Dot d=dots[i];float freshness=1f-(float)(now-d.T)/life;
                if(freshness<=0)continue;
                int a=(int)(220*freshness*freshness);float width=options.TrailWidth*(.25f+.75f*freshness);
                if(options.Trail=="ribbon" && i>0)
                {
                    using(Pen glow=new Pen(Tint(a/5),width*2.5f)) {glow.StartCap=glow.EndCap=LineCap.Round;g.DrawLine(glow,dots[i-1].P,d.P);}
                    using(Pen pen=new Pen(Tint(a),width)) {pen.StartCap=pen.EndCap=LineCap.Round;g.DrawLine(pen,dots[i-1].P,d.P);}
                }
                else if(options.Trail=="sparkle")
                {
                    if((d.Seed%2)!=0)continue;
                    float age=1-freshness, offset=((d.Seed*17)%19)-9;
                    float x=d.P.X+offset*age,y=d.P.Y-age*14;
                    float radius=width*.65f;
                    PointF[] star={new PointF(x,y-radius),new PointF(x+radius*.28f,y-radius*.28f),new PointF(x+radius,y),new PointF(x+radius*.28f,y+radius*.28f),new PointF(x,y+radius),new PointF(x-radius*.28f,y+radius*.28f),new PointF(x-radius,y),new PointF(x-radius*.28f,y-radius*.28f)};
                    using(SolidBrush brush=new SolidBrush(Tint(a)))g.FillPolygon(brush,star);
                }
                else
                {
                    using(SolidBrush glow=new SolidBrush(Tint(a/5)))g.FillEllipse(glow,d.P.X-width,d.P.Y-width,width*2,width*2);
                    using(SolidBrush brush=new SolidBrush(Tint(a)))g.FillEllipse(brush,d.P.X-width/2,d.P.Y-width/2,width,width);
                }
            }
        }
        void DrawRipple(Graphics g,Ripple ripple,long now)
        {
            float t=(float)(now-ripple.T)/500;float radius=8+46*(1-(1-t)*(1-t));int alpha=(int)(230*(1-t)*(1-t));
            Color c=ripple.Right?Color.FromArgb(255,194,120):options.Color;
            using(Pen glow=new Pen(Color.FromArgb(alpha/4,c),7*(1-t)+1))g.DrawEllipse(glow,ripple.P.X-radius,ripple.P.Y-radius,radius*2,radius*2);
            using(Pen pen=new Pen(Color.FromArgb(alpha,c),2.4f*(1-t)+.6f))g.DrawEllipse(pen,ripple.P.X-radius,ripple.P.Y-radius,radius*2,radius*2);
        }
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);

        sealed class AlphaOverlay : Form
        {
            public AlphaOverlay()
            {
                FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;StartPosition=FormStartPosition.Manual;
                Bounds=new Rectangle(-32000,-32000,1,1);Text="Mouse Studio Effects";
            }
            protected override bool ShowWithoutActivation { get { return true; } }
            protected override CreateParams CreateParams
            {
                get { CreateParams p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x08000000|0x80;return p; }
            }
            protected override void WndProc(ref Message m)
            {
                if(m.Msg==0x84){m.Result=new IntPtr(-1);return;} // HTTRANSPARENT
                if(m.Msg==0x21){m.Result=new IntPtr(3);return;} // MA_NOACTIVATE
                base.WndProc(ref m);
            }
            public void HideNative() { if(IsHandleCreated)ShowWindow(Handle,0); }
            public void Present(Bitmap image,Point origin,byte opacity)
            {
                IntPtr screen=GetDC(IntPtr.Zero),memory=IntPtr.Zero,bitmap=IntPtr.Zero,old=IntPtr.Zero;
                try
                {
                    if(screen==IntPtr.Zero)throw new Win32Exception();
                    memory=CreateCompatibleDC(screen);if(memory==IntPtr.Zero)throw new Win32Exception();
                    bitmap=image.GetHbitmap(Color.FromArgb(0));old=SelectObject(memory,bitmap);
                    POINT position=new POINT(origin.X,origin.Y),source=new POINT(0,0);SIZE size=new SIZE(image.Width,image.Height);
                    BLENDFUNCTION blend=new BLENDFUNCTION{BlendOp=0,BlendFlags=0,SourceConstantAlpha=opacity,AlphaFormat=1};
                    if(!UpdateLayeredWindow(Handle,screen,ref position,ref size,memory,ref source,0,ref blend,2))throw new Win32Exception();
                    // Native placement preserves negative monitor coordinates and never activates.
                    SetWindowPos(Handle,new IntPtr(-1),0,0,0,0,0x0001|0x0002|0x0010|0x0040);
                }
                finally
                {
                    if(old!=IntPtr.Zero && memory!=IntPtr.Zero)SelectObject(memory,old);
                    if(bitmap!=IntPtr.Zero)DeleteObject(bitmap);
                    if(memory!=IntPtr.Zero)DeleteDC(memory);
                    if(screen!=IntPtr.Zero)ReleaseDC(IntPtr.Zero,screen);
                }
            }
            // Do not call Form.Show / opacity setters: SetLayeredWindowAttributes would
            // conflict with the per-pixel-alpha UpdateLayeredWindow surface.
            protected override void OnPaintBackground(PaintEventArgs e) { }
            [StructLayout(LayoutKind.Sequential)]struct POINT {public int X,Y;public POINT(int x,int y){X=x;Y=y;}}
            [StructLayout(LayoutKind.Sequential)]struct SIZE {public int W,H;public SIZE(int w,int h){W=w;H=h;}}
            [StructLayout(LayoutKind.Sequential,Pack=1)]struct BLENDFUNCTION {public byte BlendOp,BlendFlags,SourceConstantAlpha,AlphaFormat;}
            [DllImport("user32.dll",SetLastError=true)]static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dc,ref POINT dst,ref SIZE size,IntPtr src,ref POINT start,uint key,ref BLENDFUNCTION blend,uint flags);
            [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int hgt,uint flags);
            [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr h,int command);
            [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr h);
            [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr h,IntPtr dc);
            [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
            [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
            [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
            [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
        }
    }
}
