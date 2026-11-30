using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.IO;
namespace MouseStudioV2 {
static class Artwork
{
    public static Bitmap Imported; public static PointF ImportedHot=new PointF(0,0);
    public static string Name(int style){return style==8?"自定义图片":Names[style];}
    public static readonly string[] Names = { "轻盈箭头", "复古像素", "甜心", "猫爪", "精准准星", "星光", "小火箭", "菱形" };
    public static readonly string[] Notes = { "清晰利落 · 左上角点击", "像素边缘 · 左上角点击", "柔软轮廓 · 中心点击", "可爱足迹 · 掌心点击", "瞄准中心 · 中心点击", "五角星形 · 中心点击", "向上出发 · 尖端点击", "几何轮廓 · 中心点击" };
    public static Point Hotspot(int style, int size)
    {
        if(style==8)return new Point(Math.Min(size-1,(int)(ImportedHot.X*size)),Math.Min(size-1,(int)(ImportedHot.Y*size)));
        float x = .5f, y = .5f;
        if(style == 0 || style == 1) { x = .12f; y = .08f; }
        if(style == 3) y = .64f;
        if(style == 6) y = .05f;
        return new Point((int)Math.Round(x * size), (int)Math.Round(y * size));
    }
    static PointF[] Points(float[] xy) { PointF[] p = new PointF[xy.Length/2]; for(int i=0;i<p.Length;i++) p[i]=new PointF(xy[i*2],xy[i*2+1]); return p; }
    public static Bitmap Render(int style, int size, Color color)
    {
        Bitmap b = new Bitmap(size,size,PixelFormat.Format32bppArgb);
        if(style==8){using(Graphics g=Graphics.FromImage(b)){g.Clear(Color.Transparent);g.InterpolationMode=InterpolationMode.HighQualityBicubic;if(Imported!=null)g.DrawImage(Imported,0,0,size,size);}return b;}
        using(Graphics g=Graphics.FromImage(b))
        using(SolidBrush fill=new SolidBrush(color))
        using(Pen edge=new Pen(Color.FromArgb(255,23,28,44),.055f))
        {
            g.Clear(Color.Transparent); g.ScaleTransform(size,size);
            g.SmoothingMode=style==1?SmoothingMode.None:SmoothingMode.AntiAlias;
            edge.LineJoin=LineJoin.Round;
            using(GraphicsPath path=new GraphicsPath())
            {
                if(style==0) path.AddPolygon(Points(new float[]{.12f,.08f,.12f,.82f,.31f,.65f,.48f,.94f,.64f,.85f,.47f,.56f,.74f,.54f}));
                if(style==1) path.AddPolygon(Points(new float[]{.12f,.08f,.24f,.08f,.24f,.20f,.36f,.20f,.36f,.32f,.48f,.32f,.48f,.44f,.60f,.44f,.60f,.56f,.72f,.56f,.72f,.68f,.48f,.68f,.60f,.92f,.36f,.92f,.24f,.68f,.12f,.80f}));
                if(style==2) { path.AddBezier(.5f,.88f,-.3f,.38f,.25f,-.1f,.5f,.25f); path.AddBezier(.5f,.25f,.75f,-.1f,1.3f,.38f,.5f,.88f); path.CloseFigure(); }
                if(style==3) { path.AddEllipse(.25f,.43f,.5f,.43f); path.AddEllipse(.08f,.28f,.19f,.24f); path.AddEllipse(.28f,.10f,.19f,.26f); path.AddEllipse(.53f,.10f,.19f,.26f); path.AddEllipse(.73f,.28f,.19f,.24f); }
                if(style==4) { using(Pen halo=new Pen(Color.FromArgb(23,28,44),.10f)) { g.DrawEllipse(halo,.22f,.22f,.56f,.56f); g.DrawLine(halo,.5f,.06f,.5f,.34f);g.DrawLine(halo,.5f,.66f,.5f,.94f);g.DrawLine(halo,.06f,.5f,.34f,.5f);g.DrawLine(halo,.66f,.5f,.94f,.5f); } using(Pen p=new Pen(color,.045f)) {g.DrawEllipse(p,.22f,.22f,.56f,.56f);g.DrawLine(p,.5f,.06f,.5f,.34f);g.DrawLine(p,.5f,.66f,.5f,.94f);g.DrawLine(p,.06f,.5f,.34f,.5f);g.DrawLine(p,.66f,.5f,.94f,.5f);} g.FillEllipse(fill,.465f,.465f,.07f,.07f); }
                if(style==5) { PointF[] p=new PointF[10]; for(int i=0;i<10;i++){double a=-Math.PI/2+i*Math.PI/5;double r=i%2==0?.43:.20;p[i]=new PointF(.5f+(float)(Math.Cos(a)*r),.5f+(float)(Math.Sin(a)*r));} path.AddPolygon(p); }
                if(style==6) {path.AddBezier(.5f,.05f,.2f,.25f,.22f,.53f,.26f,.66f);path.AddLine(.26f,.66f,.10f,.83f);path.AddLine(.10f,.83f,.37f,.76f);path.AddLine(.37f,.76f,.5f,.94f);path.AddLine(.5f,.94f,.63f,.76f);path.AddLine(.63f,.76f,.90f,.83f);path.AddLine(.90f,.83f,.74f,.66f);path.AddBezier(.74f,.66f,.78f,.53f,.8f,.25f,.5f,.05f);path.CloseFigure();}
                if(style==7) path.AddPolygon(Points(new float[]{.5f,.06f,.88f,.5f,.5f,.94f,.12f,.5f}));
                if(path.PointCount>0){g.FillPath(fill,path);g.DrawPath(edge,path);}
                if(style==6){using(SolidBrush white=new SolidBrush(Color.White))g.FillEllipse(white,.40f,.32f,.20f,.20f);g.DrawEllipse(edge,.40f,.32f,.20f,.20f);}
                if(style==0){using(Pen p=new Pen(Color.FromArgb(210,Color.White),.025f))g.DrawLine(p,.18f,.23f,.18f,.61f);}
            }
        }
        return b;
    }
    public static IntPtr Cursor(Bitmap image, Point hot)
    {
        if(image==null)throw new ArgumentNullException("image");
        if(image.Width<1||image.Height<1||image.Width>512||image.Height>512)throw new ArgumentException("指针尺寸应为 1–512 像素。","image");
        if(hot.X<0||hot.Y<0||hot.X>=image.Width||hot.Y>=image.Height)throw new ArgumentOutOfRangeException("hot","点击位置必须在图片范围内。");
        IntPtr color=IntPtr.Zero, mask=IntPtr.Zero;
        try
        {
            int width=image.Width,height=image.Height,maskStride=((width+31)/32)*4;
            byte[] pixels=new byte[width*height*4],andBits=new byte[maskStride*height];
            bool visible=false;
            BitmapData data=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            try
            {
                byte[] row=new byte[width*4];
                for(int y=0;y<height;y++)
                {
                    Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                    for(int x=0;x<width;x++)
                    {
                        int source=x*4,target=(y*width+x)*4,a=row[source+3];
                        if(a==0)andBits[y*maskStride+x/8]|=(byte)(0x80>>(x%8));else visible=true;
                        pixels[target]=(byte)((row[source]*a+127)/255);pixels[target+1]=(byte)((row[source+1]*a+127)/255);pixels[target+2]=(byte)((row[source+2]*a+127)/255);pixels[target+3]=(byte)a;
                    }
                }
            }
            finally{image.UnlockBits(data);}
            if(!visible)throw new InvalidDataException("图片完全透明，请选择能看见图案的图片。");
            IntPtr colorBits,maskBits;
            BitmapInfo colorInfo=BitmapInfo.For(width,height,32),maskInfo=BitmapInfo.For(width,height,1);
            color=CreateDIBSection(IntPtr.Zero,ref colorInfo,0,out colorBits,IntPtr.Zero,0);if(color==IntPtr.Zero)throw new Win32Exception();
            mask=CreateDIBSection(IntPtr.Zero,ref maskInfo,0,out maskBits,IntPtr.Zero,0);if(mask==IntPtr.Zero)throw new Win32Exception();
            Marshal.Copy(pixels,0,colorBits,pixels.Length);Marshal.Copy(andBits,0,maskBits,andBits.Length);
            Native.IconInfo info=new Native.IconInfo{icon=false,x=(uint)hot.X,y=(uint)hot.Y,color=color,mask=mask};
            IntPtr cursor=Native.CreateIconIndirect(ref info);
            if(cursor==IntPtr.Zero)throw new Win32Exception();
            return cursor;
        }
        finally {if(color!=IntPtr.Zero)Native.DeleteObject(color);if(mask!=IntPtr.Zero)Native.DeleteObject(mask);}
    }
    public static void ValidateVisible(Bitmap image)
    {
        if(image==null)throw new ArgumentNullException("image");
        BitmapData data=image.LockBits(new Rectangle(0,0,image.Width,image.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        bool visible=false;
        try{byte[] row=new byte[image.Width*4];for(int y=0;y<image.Height&&!visible;y++){Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);for(int x=0;x<image.Width;x++)if(row[x*4+3]!=0){visible=true;break;}}}
        finally{image.UnlockBits(data);}
        if(!visible)throw new InvalidDataException("图片完全透明，请选择能看见图案的图片。");
    }
    [StructLayout(LayoutKind.Sequential)] struct BitmapInfo
    {
        public uint size;public int width,height;public ushort planes,bits;public uint compression,imageBytes;public int xppm,yppm;public uint colors,important;public uint palette0,palette1;
        public static BitmapInfo For(int w,int h,ushort bpp){return new BitmapInfo{size=40,width=w,height=-h,planes=1,bits=bpp,colors=bpp==1?2u:0u,palette0=0,palette1=0x00ffffff};}
    }
    [DllImport("gdi32.dll",SetLastError=true)] static extern IntPtr CreateDIBSection(IntPtr dc,ref BitmapInfo info,uint usage,out IntPtr bits,IntPtr section,uint offset);
}

}
