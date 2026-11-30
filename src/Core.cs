using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Xml.Serialization;

namespace MouseStudioV2
{
    static class Native
    {
        [StructLayout(LayoutKind.Sequential)] public struct IconInfo { public bool icon; public uint x,y; public IntPtr mask,color; }
        [DllImport("user32.dll", SetLastError=true)] public static extern IntPtr CreateIconIndirect(ref IconInfo info);
        [DllImport("user32.dll", SetLastError=true)] public static extern bool SetSystemCursor(IntPtr cursor,uint id);
        [DllImport("user32.dll")] public static extern bool DestroyCursor(IntPtr cursor);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
        [DllImport("user32.dll", SetLastError=true)] public static extern bool GetIconInfo(IntPtr cursor,out IconInfo info);
        [DllImport("user32.dll")] public static extern IntPtr LoadCursor(IntPtr instance,IntPtr id);
        [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)] public static extern IntPtr LoadImage(IntPtr module,string file,uint type,int w,int h,uint flags);
        [DllImport("user32.dll")] public static extern IntPtr CopyIcon(IntPtr icon);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);
        [DllImport("user32.dll", SetLastError=true)] public static extern bool SystemParametersInfo(uint action,uint p,IntPtr v,uint flags);
        [DllImport("user32.dll",EntryPoint="SystemParametersInfoW",SetLastError=true)] static extern bool GetParameter(uint action,uint p,out uint v,uint flags);
        [DllImport("user32.dll")] public static extern bool DrawIconEx(IntPtr hdc,int x,int y,IntPtr icon,int w,int h,uint step,IntPtr brush,uint flags);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll",SetLastError=true)] public static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        public static uint Trails(){uint v;if(!GetParameter(0x5e,0,out v,0))throw new Win32Exception();return v;}
        public static void Trails(uint v){if(!SystemParametersInfo(0x5d,v,IntPtr.Zero,0))throw new Win32Exception();}
        public static void Reset(){if(!SystemParametersInfo(0x57,0,IntPtr.Zero,0))throw new Win32Exception();}
        public static Bitmap CursorBitmap(IntPtr handle,out Point hot)
        {
            IconInfo i;if(!GetIconInfo(handle,out i))throw new Win32Exception();
            try
            {
                int w,h;using(Bitmap b=Image.FromHbitmap(i.color!=IntPtr.Zero?i.color:i.mask)){w=b.Width;h=i.color!=IntPtr.Zero?b.Height:b.Height/2;}
                if(w<=0||h<=0||w>512||h>512)throw new InvalidDataException("指针尺寸不受支持。");
                Bitmap result=new Bitmap(w,h,PixelFormat.Format32bppArgb);
                try{using(Graphics g=Graphics.FromImage(result)){IntPtr dc=g.GetHdc();try{if(!DrawIconEx(dc,0,0,handle,w,h,0,IntPtr.Zero,3))throw new Win32Exception();}finally{g.ReleaseHdc(dc);}}}catch{result.Dispose();throw;}
                hot=new Point((int)i.x,(int)i.y);return result;
            }
            finally{if(i.color!=IntPtr.Zero)DeleteObject(i.color);if(i.mask!=IntPtr.Zero)DeleteObject(i.mask);}
        }
    }

    public class StudioSettings
    {
        public int Version=3; public bool AutoDpi=true;
        public int Style=0, Size=40, Accent=unchecked((int)0xffa897ff);
        public bool LinkShape=false, Halo=false, ClickRipple=false;
        public string Trail="off", ImportedFile="";
        public int TrailLength=45, TrailWidth=8, Opacity=75;
        public float HotX=0,HotY=0;
        public StudioSettings Copy(){return (StudioSettings)MemberwiseClone();}
        public bool SameVisual(StudioSettings other){return other!=null&&AutoDpi==other.AutoDpi&&Style==other.Style&&Size==other.Size&&Accent==other.Accent&&LinkShape==other.LinkShape&&Halo==other.Halo&&ClickRipple==other.ClickRipple&&Trail==other.Trail&&ImportedFile==other.ImportedFile&&TrailLength==other.TrailLength&&TrailWidth==other.TrailWidth&&Opacity==other.Opacity&&HotX==other.HotX&&HotY==other.HotY;}
        public void Normalize()
        {
            Style=Math.Max(0,Math.Min(8,Style));Size=Math.Max(24,Math.Min(96,Size));TrailLength=Math.Max(10,Math.Min(100,TrailLength));TrailWidth=Math.Max(2,Math.Min(20,TrailWidth));Opacity=Math.Max(15,Math.Min(100,Opacity));
            if(float.IsNaN(HotX)||float.IsInfinity(HotX))HotX=0;if(float.IsNaN(HotY)||float.IsInfinity(HotY))HotY=0;
            HotX=Math.Max(0,Math.Min(.99f,HotX));HotY=Math.Max(0,Math.Min(.99f,HotY));
            if(Trail!="off"&&Trail!="dots"&&Trail!="ribbon"&&Trail!="sparkle")Trail="off";
            if(ImportedFile==null)ImportedFile="";if(Style==8&&ImportedFile.Length==0)Style=0;
        }
        public EffectOptions Effects(){return new EffectOptions{Trail=Trail,TrailLength=TrailLength,TrailWidth=TrailWidth,Opacity=Opacity,Halo=Halo,ClickRipple=ClickRipple,Color=Color.FromArgb(Accent)};}
    }

    public static class Storage
    {
        public static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        private static string dataOverride;
        public static string Data{get{return dataOverride ?? Path.Combine(Root,"数据");}}
        internal static void UseIsolatedData(string path){dataOverride=Path.GetFullPath(path);Directory.CreateDirectory(dataOverride);}
        public static string Presets{get{return Path.Combine(Data,"我的方案");}}
        public static string LastError="";
        public static StudioSettings Load(string file)
        {
            LastError="";if(!File.Exists(file))return new StudioSettings();
            try{using(FileStream fs=File.OpenRead(file)){StudioSettings s=(StudioSettings)new XmlSerializer(typeof(StudioSettings)).Deserialize(fs);s.Normalize();return s;}}
            catch(Exception e){LastError=e.Message;if(File.Exists(file+".bak"))try{using(FileStream fs=File.OpenRead(file+".bak")){StudioSettings s=(StudioSettings)new XmlSerializer(typeof(StudioSettings)).Deserialize(fs);s.Normalize();return s;}}catch{}return new StudioSettings();}
        }
        public static void Save(StudioSettings settings,string file)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));string temp=file+".tmp";
            using(FileStream fs=File.Create(temp)){new XmlSerializer(typeof(StudioSettings)).Serialize(fs,settings);fs.Flush(true);}
            if(File.Exists(file)){File.Replace(temp,file,file+".bak",true);}else File.Move(temp,file);
        }
        public static string SettingsFile{get{return Path.Combine(Data,"设置.xml");}}
        public static string AppliedFile{get{return Path.Combine(Data,"已应用方案.xml");}}
        public static string SafeName(string name){name=name??"";foreach(char c in Path.GetInvalidFileNameChars())name=name.Replace(c,'_');name=name.Trim().Trim('.');if(name.Length==0)return "我的方案";name=name.Substring(0,Math.Min(64,name.Length));string first=name.Split('.')[0].TrimEnd().ToUpperInvariant();if(first=="CON"||first=="PRN"||first=="AUX"||first=="NUL"||first=="CONIN$"||first=="CONOUT$"||(first.Length==4&&(first.StartsWith("COM")||first.StartsWith("LPT"))&&first[3]>='1'&&first[3]<='9'))name="_"+name;return name;}
        public static void Log(Exception ex){try{Directory.CreateDirectory(Data);string f=Path.Combine(Data,"错误日志.txt");if(File.Exists(f)&&new FileInfo(f).Length>1024*1024)File.Move(f,f+"."+DateTime.Now.Ticks+".old");File.AppendAllText(f,DateTime.Now.ToString("s")+" "+ex+Environment.NewLine);}catch{}}
    }

    static class Assets
    {
        public static string Import(string file,out PointF hot)
        {
            using(Bitmap b=Read(file,out hot))
            {
                string dir=Path.Combine(Storage.Data,"自定义图片");Directory.CreateDirectory(dir);
                string dest=Path.Combine(dir,Guid.NewGuid().ToString("N")+".png");b.Save(dest,ImageFormat.Png);return Path.GetFileName(dest);
            }
        }
        public static Bitmap Read(string file,out PointF hot)
        {
            Bitmap raw;Point nativeHot=Point.Empty;bool isCursor=Path.GetExtension(file).Equals(".cur",StringComparison.OrdinalIgnoreCase);
            if(new FileInfo(file).Length>16*1024*1024)throw new InvalidDataException("文件过大，请选择小于 16 MB 的 PNG 或 CUR。");
            if(isCursor)
            {
                IntPtr c=Native.LoadImage(IntPtr.Zero,file,2,0,0,0x10);if(c==IntPtr.Zero)throw new Win32Exception();
                try{raw=Native.CursorBitmap(c,out nativeHot);}finally{Native.DestroyCursor(c);}
            }
            else
            {
                using(Image img=Image.FromFile(file)){if(img.Width>4096||img.Height>4096)throw new InvalidDataException("图片应不超过 4096 × 4096 像素。");raw=new Bitmap(img);}
            }
            using(raw)
            {
                int side=Math.Max(raw.Width,raw.Height),outSize=Math.Min(512,side);float factor=(float)outSize/side;
                Bitmap output=new Bitmap(outSize,outSize,PixelFormat.Format32bppArgb);float ox=(side-raw.Width)/2f,oy=(side-raw.Height)/2f;
                try{using(Graphics g=Graphics.FromImage(output)){g.Clear(Color.Transparent);g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;g.DrawImage(raw,ox*factor,oy*factor,raw.Width*factor,raw.Height*factor);}Artwork.ValidateVisible(output);}catch{output.Dispose();throw;}
                hot=isCursor?new PointF((nativeHot.X+ox)/side,(nativeHot.Y+oy)/side):new PointF(.5f,.5f);return output;
            }
        }
        public static void SelectImport(StudioSettings settings)
        {
            if(settings.Style!=8)return;
            string name=Path.GetFileName(settings.ImportedFile);string file=Path.Combine(Path.Combine(Storage.Data,"自定义图片"),name);
            PointF ignored;Bitmap b=Read(file,out ignored);if(Artwork.Imported!=null)Artwork.Imported.Dispose();Artwork.Imported=b;Artwork.ImportedHot=new PointF(settings.HotX,settings.HotY);
        }
        public static void ExportCursor(Bitmap image,Point hot,string file)
        {
            int size=image.Width,maskStride=((size+31)/32)*4;int bytes=40+size*size*4+maskStride*size;
            using(BinaryWriter w=new BinaryWriter(File.Create(file)))
            {
                w.Write((ushort)0);w.Write((ushort)2);w.Write((ushort)1);w.Write((byte)size);w.Write((byte)size);w.Write((byte)0);w.Write((byte)0);w.Write((ushort)hot.X);w.Write((ushort)hot.Y);w.Write(bytes);w.Write(22);
                w.Write(40);w.Write(size);w.Write(size*2);w.Write((ushort)1);w.Write((ushort)32);w.Write(0);w.Write(size*size*4);w.Write(0);w.Write(0);w.Write(0);w.Write(0);
                for(int y=size-1;y>=0;y--)for(int x=0;x<size;x++){Color c=image.GetPixel(x,y);w.Write(c.B);w.Write(c.G);w.Write(c.R);w.Write(c.A);}
                for(int y=size-1;y>=0;y--){byte[] row=new byte[maskStride];for(int x=0;x<size;x++)if(image.GetPixel(x,y).A==0)row[x/8]|=(byte)(0x80>>(x%8));w.Write(row);}
            }
        }
    }

    sealed class CursorController : IDisposable
    {
        readonly Dictionary<uint,IntPtr> originals=new Dictionary<uint,IntPtr>();
        string sessionId;
        uint trails; EventWaitHandle active,ready; Process watcher; bool applied,disposed;
        public bool Applied{get{return applied;}}
        public int GuardProcessId{get{try{return watcher!=null&&!watcher.HasExited?watcher.Id:0;}catch{return 0;}}}
#if TEST_BUILD
        internal void KillGuardForTest(){if(watcher!=null&&!watcher.HasExited){watcher.Kill();watcher.WaitForExit();}}
#endif
        public CursorController(){trails=Native.Trails();try{foreach(uint id in new uint[]{32512,32649}){IntPtr copy=Native.CopyIcon(Native.LoadCursor(IntPtr.Zero,new IntPtr(id)));if(copy==IntPtr.Zero)throw new Win32Exception();originals.Add(id,copy);}}catch{Dispose();throw;}}
        void EnsureWatcher()
        {
            if(watcher!=null&&!watcher.HasExited){if(ready!=null&&ready.WaitOne(0))return;throw new Exception("恢复守护进程尚未就绪，请稍后重试。");}
            if(applied)Restore();
            Dictionary<uint,IntPtr> fresh=new Dictionary<uint,IntPtr>();
            try{uint freshTrails=Native.Trails();foreach(uint id in new uint[]{32512,32649}){IntPtr c=Native.CopyIcon(Native.LoadCursor(IntPtr.Zero,new IntPtr(id)));if(c==IntPtr.Zero)throw new Win32Exception();fresh.Add(id,c);}foreach(IntPtr old in originals.Values)Native.DestroyCursor(old);originals.Clear();foreach(KeyValuePair<uint,IntPtr> pair in fresh)originals.Add(pair.Key,pair.Value);fresh.Clear();trails=freshTrails;}finally{foreach(IntPtr c in fresh.Values)Native.DestroyCursor(c);}
            if(watcher!=null)watcher.Dispose();
            if(active!=null)active.Dispose();if(ready!=null)ready.Dispose();
            string name="Local\\CursorStudioV2_"+Process.GetCurrentProcess().Id+"_"+Guid.NewGuid().ToString("N");sessionId=name;
            active=new EventWaitHandle(false,EventResetMode.ManualReset,name+"_active");ready=new EventWaitHandle(false,EventResetMode.ManualReset,name+"_ready");
            ProcessStartInfo p=new ProcessStartInfo(Storage.Root+"MouseStudio.exe","--watch "+Process.GetCurrentProcess().Id+" "+name){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};p.EnvironmentVariables["CURSORSTUDIO_RECOVERY_DATA"]=Storage.Data;watcher=Process.Start(p);
            if(!ready.WaitOne(5000)||watcher.HasExited)throw new Exception("恢复守护进程未能就绪，本次没有应用指针。");
        }
        static void SetCopy(IntPtr source,uint id){IntPtr c=Native.CopyIcon(source);if(c==IntPtr.Zero)throw new Win32Exception();if(!Native.SetSystemCursor(c,id)){int error=Marshal.GetLastWin32Error();Native.DestroyCursor(c);throw new Win32Exception(error);}}
        public void Apply(StudioSettings s)
        {
            if(disposed)throw new ObjectDisposedException("CursorController");
            IntPtr handle=IntPtr.Zero;
            try
            {
                int pixels=DpiSupport.CursorPixels(s);
                using(Bitmap b=Artwork.Render(s.Style,pixels,Color.FromArgb(s.Accent)))handle=Artwork.Cursor(b,Artwork.Hotspot(s.Style,pixels));
                EnsureWatcher();if(!applied)RecoveryJournal.Write(trails,sessionId);active.Set();applied=true;SetCopy(handle,32512);
                if(s.LinkShape)SetCopy(handle,32649);else SetCopy(originals[32649],32649);
                // Halo and click ripples do not replace the system trail.
                Native.Trails(s.Trail!="off" ? 0u : trails);
            }
            catch(Exception original){if(applied)try{Restore();}catch(Exception restore){throw new AggregateException("应用失败，恢复也未能完整完成。",original,restore);}throw;}
            finally{if(handle!=IntPtr.Zero)Native.DestroyCursor(handle);}
        }
        public void Restore()
        {
            if(!applied)return;Exception first=null;
            foreach(KeyValuePair<uint,IntPtr> pair in originals)try{SetCopy(pair.Value,pair.Key);}catch(Exception ex){first=ex;}
            try{Native.Trails(trails);}catch(Exception ex){first=ex;}
            if(first!=null)throw new Exception("部分设置没有恢复，请使用文件夹中的恢复工具。",first);
            RecoveryJournal.Clear(sessionId);applied=false;if(active!=null)active.Reset();
        }
        public static int Watch(int parentId,string name)
        {
            try
            {
                using(EventWaitHandle active=EventWaitHandle.OpenExisting(name+"_active"))
                using(EventWaitHandle ready=EventWaitHandle.OpenExisting(name+"_ready"))
                using(CursorController snapshot=new CursorController())
                {
                    Process parent;try{parent=Process.GetProcessById(parentId);}catch(ArgumentException){return 0;}
                    using(parent){ready.Set();parent.WaitForExit();}
                    if(active.WaitOne(0)){snapshot.sessionId=name;snapshot.applied=true;snapshot.Restore();}
                }
                return 0;
            }
            catch(Exception ex){Storage.Log(ex);return 1;}
        }
        public void Dispose()
        {
            if(disposed)return;try{Restore();}catch(Exception ex){Storage.Log(ex);}disposed=true;
            foreach(IntPtr c in originals.Values)Native.DestroyCursor(c);originals.Clear();if(active!=null)active.Dispose();if(ready!=null)ready.Dispose();if(watcher!=null)watcher.Dispose();
        }
    }
}
