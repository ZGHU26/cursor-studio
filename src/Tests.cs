using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace MouseStudioV2
{
    static class Tests
    {
        static readonly List<string> lines=new List<string>();
        static void Check(bool value,string message){if(!value)throw new Exception(message);}
        static void Pass(string name){lines.Add("PASS "+name);}
        static void Expect<T>(Action action,string name) where T:Exception{try{action();}catch(T){return;}throw new Exception("Expected "+typeof(T).Name+": "+name);}
        public static int Run(string folder,bool integration)
        {
            lines.Clear();Directory.CreateDirectory(folder);if(integration)Storage.UseIsolatedData(Path.Combine(folder,"isolated-data"));
            try
            {
                TestNative();Pass("24 built-in native cursors: dimensions, hotspots, transparency mask");
                TestAlpha();Pass("premultiplied BGRA and alpha-derived AND mask; invalid hotspot and invisible input rejected");
                TestFiles(folder);Pass("non-square PNG letterboxing and CUR export/import hotspot round-trip");
                TestStorage(folder);Pass("atomic settings replacement, previous-version backup, orphan temporary file, corrupt settings fallback, normalization");
                TestHandles();Pass("400 cursor create/read/destroy cycles; resource counters checked when available");
                if(integration){TestIntegration();Pass("system apply/restore: normal/link role isolation and original cursor/trail restoration");}
                else lines.Add("SKIP system apply/restore: run --integration-test to opt in");
                lines.Add("SUCCESS "+DateTime.Now.ToString("s"));
                File.WriteAllLines(Path.Combine(folder,integration?"integration-result.txt":"test-result.txt"),lines.ToArray(),Encoding.UTF8);return 0;
            }
            catch(Exception ex){lines.Add("FAIL "+ex);File.WriteAllLines(Path.Combine(folder,integration?"integration-result.txt":"test-result.txt"),lines.ToArray(),Encoding.UTF8);return 1;}
        }
        static void TestNative()
        {
            foreach(int size in new int[]{24,40,96})for(int style=0;style<8;style++)
            using(Bitmap b=Artwork.Render(style,size,Color.FromArgb(255,159,144,255)))
            {
                Point expected=Artwork.Hotspot(style,size);IntPtr cursor=Artwork.Cursor(b,expected);
                try
                {
                    Native.IconInfo info;Check(Native.GetIconInfo(cursor,out info),"GetIconInfo failed");
                    try
                    {
                        Check(!info.icon && info.x==expected.X && info.y==expected.Y,"Native cursor hotspot mismatch");
                        Check(info.color!=IntPtr.Zero && info.mask!=IntPtr.Zero,"Missing cursor bitmaps");
                        using(Bitmap color=Image.FromHbitmap(info.color))Check(color.Width==size&&color.Height==size,"Cursor dimension mismatch");
                        byte[] mask=ReadBits(info.mask,size,size,1);int stride=((size+31)/32)*4;
                        for(int y=0;y<size;y++)for(int x=0;x<size;x++)Check(((mask[y*stride+x/8]>>(7-x%8))&1)==(b.GetPixel(x,y).A==0?1:0),"AND mask does not match transparency");
                    }
                    finally{if(info.color!=IntPtr.Zero)Native.DeleteObject(info.color);if(info.mask!=IntPtr.Zero)Native.DeleteObject(info.mask);}
                }
                finally{Native.DestroyCursor(cursor);}
            }
        }
        static void TestAlpha()
        {
            using(Bitmap b=new Bitmap(5,3,PixelFormat.Format32bppArgb))
            {
                b.SetPixel(1,0,Color.FromArgb(128,200,100,50));b.SetPixel(2,0,Color.FromArgb(255,200,100,50));
                IntPtr cursor=Artwork.Cursor(b,new Point(3,1));
                try
                {
                    Native.IconInfo info;Check(Native.GetIconInfo(cursor,out info),"GetIconInfo failed");
                    try
                    {
                        byte[] data=ReadBits(info.color,5,3,32);Check(data[0]==0&&data[1]==0&&data[2]==0&&data[3]==0,"Transparent pixel contaminated");
                        Check(data[4]==25&&data[5]==50&&data[6]==100&&data[7]==128,"Half alpha is not premultiplied");
                        Check(data[8]==50&&data[9]==100&&data[10]==200&&data[11]==255,"Opaque pixel changed");
                        byte[] mask=ReadBits(info.mask,5,3,1);Check((mask[0]&0xf8)==0x98,"AND mask bit order or padding is incorrect");
                    }
                    finally{Native.DeleteObject(info.color);Native.DeleteObject(info.mask);}
                }
                finally{Native.DestroyCursor(cursor);}
                Expect<ArgumentOutOfRangeException>(delegate{IntPtr c=Artwork.Cursor(b,new Point(5,0));Native.DestroyCursor(c);},"out-of-range hotspot");
            }
            using(Bitmap empty=new Bitmap(8,8,PixelFormat.Format32bppArgb))
            {
                Expect<InvalidDataException>(delegate{Artwork.ValidateVisible(empty);},"invisible import");
                Expect<InvalidDataException>(delegate{IntPtr c=Artwork.Cursor(empty,Point.Empty);Native.DestroyCursor(c);},"invisible cursor");
            }
        }
        static void TestFiles(string folder)
        {
            string png=Path.Combine(folder,"wide-source.png");
            using(Bitmap source=new Bitmap(80,40,PixelFormat.Format32bppArgb)){using(Graphics g=Graphics.FromImage(source)){g.Clear(Color.Transparent);g.FillRectangle(Brushes.Coral,8,8,64,24);}source.Save(png,ImageFormat.Png);}
            PointF ignored;
            using(Bitmap read=Assets.Read(png,out ignored))
            {
                Check(read.Width==80&&read.Height==80,"Non-square PNG was not square-padded");Rectangle bounds=AlphaBounds(read,240);
                Check(Math.Abs(bounds.Left-8)<=1&&Math.Abs(bounds.Top-28)<=1&&Math.Abs(bounds.Width-64)<=2&&Math.Abs(bounds.Height-24)<=2,"PNG proportions or centered padding changed");
                Check(Math.Abs(ignored.X-.5f)<.001f&&Math.Abs(ignored.Y-.5f)<.001f,"PNG default hotspot is not center");
            }
            string cur=Path.Combine(folder,"roundtrip.cur");
            using(Bitmap source=Artwork.Render(0,64,Color.Aquamarine))Assets.ExportCursor(source,new Point(7,9),cur);
            PointF hot;
            using(Bitmap read=Assets.Read(cur,out hot))
            {
                Check(read.Width==read.Height && read.Width==64,"CUR native dimensions not retained");
                Check(Math.Abs(hot.X-7f/64)<.001f&&Math.Abs(hot.Y-9f/64)<.001f,"CUR hotspot changed during round-trip");
                Check(read.GetPixel(63,0).A==0,"CUR transparent corner became opaque");Check(!AlphaBounds(read,1).IsEmpty,"CUR image lost alpha or shape");
                IntPtr native=Artwork.Cursor(read,new Point((int)(hot.X*64),(int)(hot.Y*64)));Native.DestroyCursor(native);
            }
            string invalid=Path.Combine(folder,"bad.cur");File.WriteAllText(invalid,"not a cursor");Expect<Win32Exception>(delegate{PointF h;using(Bitmap b=Assets.Read(invalid,out h)){}},"invalid CUR");
        }
        static Rectangle AlphaBounds(Bitmap image,int threshold)
        {
            int x0=image.Width,y0=image.Height,x1=-1,y1=-1;
            for(int y=0;y<image.Height;y++)for(int x=0;x<image.Width;x++)if(image.GetPixel(x,y).A>=threshold){x0=Math.Min(x0,x);x1=Math.Max(x1,x);y0=Math.Min(y0,y);y1=Math.Max(y1,y);}
            return x1<0?Rectangle.Empty:Rectangle.FromLTRB(x0,y0,x1+1,y1+1);
        }
        static void TestStorage(string folder)
        {
            string config=Path.Combine(folder,"isolated-settings.xml");if(File.Exists(config))File.Delete(config);if(File.Exists(config+".bak"))File.Delete(config+".bak");
            StudioSettings first=new StudioSettings{Size=52,Trail="ribbon",HotX=.25f,HotY=.75f};Storage.Save(first,config);
            StudioSettings second=first.Copy();second.Size=64;second.Halo=true;Storage.Save(second,config);
            Check(Storage.Load(config).Size==64&&Storage.Load(config).Halo,"Replacement lost current settings");Check(File.Exists(config+".bak")&&Storage.Load(config+".bak").Size==52,"Previous settings backup missing");
            File.WriteAllText(config+".tmp","interrupted write");Check(Storage.Load(config).Size==64,"Orphan temporary file affected valid settings");
            File.WriteAllText(config,"<broken");StudioSettings recovered=Storage.Load(config);Check(recovered.Size==40||recovered.Size==52,"Corrupt settings did not fall back to defaults or backup");
            Check(!string.IsNullOrEmpty(Storage.LastError),"Corrupt settings did not expose load error");
            StudioSettings invalid=new StudioSettings{Size=999,Trail="unknown",Opacity=-1,HotX=float.NaN,HotY=float.PositiveInfinity,Style=8,ImportedFile=""};
            string normalized=Path.Combine(folder,"normalized-settings.xml");Storage.Save(invalid,normalized);StudioSettings valid=Storage.Load(normalized);
            Check(valid.Size==96&&valid.Opacity==15&&valid.Trail=="off"&&valid.HotX==0&&valid.HotY==0&&valid.Style==0,"Untrusted settings were not normalized");
            string safe=Storage.SafeName("../hello:<>|?*.xml");Check(safe.IndexOfAny(Path.GetInvalidFileNameChars())<0&&safe.Length>0,"Unsafe preset file name");
        }
        static void TestHandles()
        {
            for(int i=0;i<10;i++)using(Bitmap b=Artwork.Render(0,40,Color.AliceBlue)){IntPtr c=Artwork.Cursor(b,Artwork.Hotspot(0,40));Native.DestroyCursor(c);}
            GC.Collect();GC.WaitForPendingFinalizers();Process process=Process.GetCurrentProcess();uint gdi=0,user=0;bool counters=true;
            try{gdi=GetGuiResources(process.Handle,0);user=GetGuiResources(process.Handle,1);}catch(Exception ex){if(!(ex is SEHException)&&!(ex is Win32Exception)&&!(ex is UnauthorizedAccessException))throw;counters=false;lines.Add("SKIP GDI/USER counters: "+ex.GetType().Name);}
            for(int i=0;i<400;i++)using(Bitmap b=Artwork.Render(i%8,40,Color.Aquamarine))
            {
                IntPtr c=Artwork.Cursor(b,Artwork.Hotspot(i%8,40));
                try{Native.IconInfo info;Check(Native.GetIconInfo(c,out info),"Handle test GetIconInfo failed");if(info.color!=IntPtr.Zero)Native.DeleteObject(info.color);if(info.mask!=IntPtr.Zero)Native.DeleteObject(info.mask);}
                finally{Native.DestroyCursor(c);}
            }
            GC.Collect();GC.WaitForPendingFinalizers();if(counters){uint endGdi=GetGuiResources(process.Handle,0),endUser=GetGuiResources(process.Handle,1);lines.Add("INFO resource delta GDI="+((long)endGdi-gdi)+" USER="+((long)endUser-user));Check(endGdi<=gdi+8&&endUser<=user+8,"Native resources grow across repeated cursor operations");}process.Dispose();
        }
        static void TestIntegration()
        {
            uint[] ids={32512,32649,32513};Dictionary<uint,IntPtr> backup=new Dictionary<uint,IntPtr>();Dictionary<uint,string> before=new Dictionary<uint,string>();uint trails=Native.Trails();CursorController controller=null;
            try
            {
                foreach(uint id in ids){IntPtr c=Native.CopyIcon(Native.LoadCursor(IntPtr.Zero,new IntPtr(id)));Check(c!=IntPtr.Zero,"Cannot snapshot original cursor");backup.Add(id,c);before[id]=Fingerprint(c);}
                controller=new CursorController();controller.Apply(new StudioSettings{Style=2,Size=48,LinkShape=false});
                Check(controller.Applied,"Controller did not enter applied state");Check(Fingerprint(Native.LoadCursor(IntPtr.Zero,new IntPtr(32512)))!=before[32512],"Normal cursor did not change");
                Check(Fingerprint(Native.LoadCursor(IntPtr.Zero,new IntPtr(32649)))==before[32649],"Unselected link cursor changed");Check(Fingerprint(Native.LoadCursor(IntPtr.Zero,new IntPtr(32513)))==before[32513],"Text cursor changed unexpectedly");Check(Native.Trails()==trails,"Shape-only selection changed system mouse trails");
                controller.Apply(new StudioSettings{Style=2,Size=48,Trail="ribbon"});Check(Native.Trails()==0,"Custom trails did not suspend system trails");
                controller.Apply(new StudioSettings{Style=2,Size=48,Trail="off"});Check(Native.Trails()==trails,"Disabling custom trails did not restore system trails");
                controller.Apply(new StudioSettings{Style=5,Size=40,LinkShape=true});Check(Fingerprint(Native.LoadCursor(IntPtr.Zero,new IntPtr(32649)))!=before[32649],"Selected link cursor did not change");
                controller.Restore();controller.Restore();Check(!controller.Applied,"Controller did not leave applied state");
                foreach(uint id in ids)Check(Fingerprint(Native.LoadCursor(IntPtr.Zero,new IntPtr(id)))==before[id],"Cursor "+id+" not restored");Check(Native.Trails()==trails,"Original trails not restored");
                #if TEST_BUILD
                using(Process child=Process.Start(new ProcessStartInfo(Path.Combine(Storage.Root,"MouseStudio.exe"),"--crash-probe"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden}))
                {Check(child.WaitForExit(10000),"Crash probe did not exit");}
                bool recovered=false;for(int attempt=0;attempt<60;attempt++){recovered=true;foreach(uint id in ids)if(Fingerprint(Native.LoadCursor(IntPtr.Zero,new IntPtr(id)))!=before[id])recovered=false;if(recovered&&Native.Trails()==trails)break;System.Threading.Thread.Sleep(50);}
                Check(recovered&&Native.Trails()==trails,"Watchdog did not restore after forced process termination");Pass("watchdog ready handshake and restoration after forced child-process termination");
                Native.Trails(7);
                ProcessStartInfo orphan=new ProcessStartInfo(Path.Combine(Storage.Root,"MouseStudio.exe"),"--orphan-probe"){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
                orphan.EnvironmentVariables["CURSORSTUDIO_RECOVERY_DATA"]=Storage.Data;
                using(Process child=Process.Start(orphan))Check(child.WaitForExit(10000),"orphan probe did not exit");
                Check(File.Exists(RecoveryJournal.FilePath)&&RecoveryJournal.Read().MouseTrails==7,"orphaned trail snapshot missing");
                RecoveryJournal.RestoreSavedScheme();Check(Native.Trails()==7&&!File.Exists(RecoveryJournal.FilePath),"manual journal recovery lost original trails");
                RecoveryJournal.RestoreSavedScheme();Check(Native.Trails()==7,"restore without snapshot changed system trails");
                Pass("disk recovery after both processes terminate; no-journal restore preserves trails");
#endif
            }
            finally
            {
                if(controller!=null){try{controller.Restore();}catch(Exception ex){lines.Add("INFO primary recovery failed; using independent backup: "+ex.Message);}finally{controller.Dispose();}}
                Exception restoreError=null;
                foreach(KeyValuePair<uint,IntPtr> pair in backup)
                {
                    try{IntPtr c=Native.CopyIcon(pair.Value);if(c==IntPtr.Zero)throw new Win32Exception();if(!Native.SetSystemCursor(c,pair.Key)){int e=Marshal.GetLastWin32Error();Native.DestroyCursor(c);throw new Win32Exception(e);}}
                    catch(Exception ex){restoreError=ex;}
                    finally{Native.DestroyCursor(pair.Value);}
                }
                try{Native.Trails(trails);}catch(Exception ex){restoreError=ex;}
                if(restoreError!=null)throw new Exception("Integration test independent recovery failed",restoreError);
            }
        }
        static string Fingerprint(IntPtr cursor)
        {
            Native.IconInfo info;Check(Native.GetIconInfo(cursor,out info),"Fingerprint GetIconInfo failed");
            try
            {
                using(MemoryStream memory=new MemoryStream())using(BinaryWriter writer=new BinaryWriter(memory))
                {
                    writer.Write(info.x);writer.Write(info.y);writer.Write(info.color!=IntPtr.Zero);
                    if(info.color!=IntPtr.Zero)using(Bitmap b=Image.FromHbitmap(info.color)){writer.Write(b.Width);writer.Write(b.Height);writer.Write(ReadBits(info.color,b.Width,b.Height,32));}
                    if(info.mask!=IntPtr.Zero)using(Bitmap b=Image.FromHbitmap(info.mask)){writer.Write(b.Width);writer.Write(b.Height);writer.Write(ReadBits(info.mask,b.Width,b.Height,1));}
                    writer.Flush();using(SHA256 sha=SHA256.Create())return Convert.ToBase64String(sha.ComputeHash(memory.ToArray()));
                }
            }
            finally{if(info.color!=IntPtr.Zero)Native.DeleteObject(info.color);if(info.mask!=IntPtr.Zero)Native.DeleteObject(info.mask);}
        }
        [StructLayout(LayoutKind.Sequential)] struct BitmapInfo
        {public uint size;public int width,height;public ushort planes,bits;public uint compression,imageBytes;public int xppm,yppm;public uint colors,important,palette0,palette1;}
        static byte[] ReadBits(IntPtr bitmap,int width,int height,ushort bpp)
        {
            BitmapInfo info=new BitmapInfo{size=40,width=width,height=-height,planes=1,bits=bpp,colors=bpp==1?2u:0u,palette1=0xffffff};int stride=((width*bpp+31)/32)*4;byte[] data=new byte[stride*height];IntPtr dc=GetDC(IntPtr.Zero);
            try{Check(GetDIBits(dc,bitmap,0,(uint)height,data,ref info,0)==height,"GetDIBits failed");return data;}finally{ReleaseDC(IntPtr.Zero,dc);}
        }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDIBits(IntPtr dc,IntPtr bitmap,uint first,uint lines,byte[] data,ref BitmapInfo info,uint usage);
        [DllImport("user32.dll")] static extern uint GetGuiResources(IntPtr process,uint flags);
    }
}

