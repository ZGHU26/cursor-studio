using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.Win32;

namespace MouseStudioV2
{
    // Application behavior is deliberately stored apart from cursor presets.
    // Loading a visual preset must never change login or close preferences.
    public sealed class AppPreferences
    {
        public int Version=3;
        public bool CheckUpdates=true;
        public bool AutoApply=true;
        public bool StartupInTray=true;
        public string CloseAction="ask";
        [XmlIgnore] public static string LastError="";
        public static string FilePath { get { return Path.Combine(Storage.Data,"偏好设置.xml"); } }
        public static string ResolveAction(string action)
        {
            if(string.Equals(action,"tray",StringComparison.OrdinalIgnoreCase))return "tray";
            if(string.Equals(action,"exit",StringComparison.OrdinalIgnoreCase))return "exit";
            return "ask";
        }
        public void Normalize(){CloseAction=ResolveAction(CloseAction);}
        public static AppPreferences Load(){return Load(FilePath);}
        public static AppPreferences Load(string file)
        {
            LastError="";
            if(!File.Exists(file))return new AppPreferences();
            try{return Read(file);}
            catch(Exception ex)
            {
                LastError=ex.Message;
                try{if(File.Exists(file+".bak"))return Read(file+".bak");}catch{}
                return new AppPreferences();
            }
        }
        static AppPreferences Read(string file)
        {
            using(FileStream input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            {
                AppPreferences p=(AppPreferences)new XmlSerializer(typeof(AppPreferences)).Deserialize(input);
                if(p==null)throw new InvalidDataException("偏好设置内容为空。");
                p.Normalize();return p;
            }
        }
        public void Save(){Save(FilePath);}
        public void Save(string file)
        {
            Normalize();string full=Path.GetFullPath(file),dir=Path.GetDirectoryName(full);
            Directory.CreateDirectory(dir);string temporary=full+".tmp";
            try
            {
                using(FileStream output=new FileStream(temporary,FileMode.Create,FileAccess.Write,FileShare.None))
                {new XmlSerializer(typeof(AppPreferences)).Serialize(output,this);output.Flush(true);}
                if(File.Exists(full))File.Replace(temporary,full,full+".bak",true);
                else File.Move(temporary,full);
            }
            finally{if(File.Exists(temporary))try{File.Delete(temporary);}catch{}}
        }
    }

    static class StartupRegistration
    {
        public const string ValueName="CursorStudio";
        const string RunKey="Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        public static string Command(string exePath)
        {
            if(string.IsNullOrWhiteSpace(exePath)||exePath.IndexOf('"')>=0||exePath.IndexOf('\0')>=0)
                throw new ArgumentException("程序路径无效。","exePath");
            return "\""+Path.GetFullPath(exePath)+"\" --startup";
        }
        public static bool IsEnabled(string exePath)
        {
            string expected=Command(exePath);
            try
            {
                using(RegistryKey key=Registry.CurrentUser.OpenSubKey(RunKey,false))
                {
                    string actual=key==null?null:key.GetValue(ValueName,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                    return string.Equals(actual,expected,StringComparison.OrdinalIgnoreCase);
                }
            }
            catch(System.Security.SecurityException){return false;}
            catch(UnauthorizedAccessException){return false;}
            catch(IOException){return false;}
        }
        public static void SetEnabled(bool enabled,string exePath)
        {
            string expected=Command(exePath);
            if(enabled)
            {
                using(RegistryKey key=Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if(key==null)throw new IOException("无法打开当前用户的启动设置。");
                    key.SetValue(ValueName,expected,RegistryValueKind.String);
                }
            }
            else
            {
                using(RegistryKey key=Registry.CurrentUser.OpenSubKey(RunKey,true))
                {
                    if(key==null)return;
                    string actual=key.GetValue(ValueName,null,RegistryValueOptions.DoNotExpandEnvironmentNames) as string;
                    // A second portable copy can own the same dedicated value. Do not
                    // remove its startup registration when this copy is disabled.
                    if(string.Equals(actual,expected,StringComparison.OrdinalIgnoreCase))key.DeleteValue(ValueName,false);
                }
            }
        }
    }

    sealed class CloseChoiceDialog : Form
    {
        public string Choice="cancel";
        public bool RememberChoice;
        readonly CheckBox remember=new CheckBox();
        public static string ResolveAction(string action){return AppPreferences.ResolveAction(action);}
        public CloseChoiceDialog()
        {
            AutoScaleMode=AutoScaleMode.None;Text="关闭窗口";ClientSize=new Size(530,332);BackColor=Palette.Bg;ForeColor=Palette.Text;
            Font=new Font("Microsoft YaHei UI",14,FontStyle.Regular,GraphicsUnit.Pixel);
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
            StartPosition=FormStartPosition.CenterParent;ShowInTaskbar=false;
            AddLabel("关闭窗口后，想怎么做？",25,24,480,36,23,Palette.Text);
            AddLabel("收起后仍可保留当前鼠标效果。",27,67,476,25,14,Palette.Muted);
            SoftButton toTray=MakeButton("最小化到托盘（继续效果）",25,112,480,52,true);
            SoftButton quit=MakeButton("退出程序（恢复指针）",25,176,480,48,false);
            remember.Text="记住我的选择（可在设置中修改）";remember.Bounds=new Rectangle(29,240,470,30);
            remember.BackColor=Palette.Bg;remember.ForeColor=Palette.Muted;remember.Font=Font;Controls.Add(remember);
            SoftButton cancel=MakeButton("取消",379,284,126,34,false);
            toTray.Click+=delegate{Choose("tray");};quit.Click+=delegate{Choose("exit");};
            cancel.Click+=delegate{Choice="cancel";DialogResult=DialogResult.Cancel;Close();};
            AcceptButton=toTray;CancelButton=cancel;
            DpiSupport.ScaleForm(this);Shown+=delegate{toTray.Focus();};
        }
        void Choose(string value){Choice=value;RememberChoice=remember.Checked;DialogResult=DialogResult.OK;Close();}
        void AddLabel(string text,int x,int y,int width,int height,float pixels,Color color)
        {
            Controls.Add(new Label{Text=text,Bounds=new Rectangle(x,y,width,height),ForeColor=color,
                Font=new Font(Font.FontFamily,pixels,FontStyle.Regular,GraphicsUnit.Pixel),AutoEllipsis=true});
        }
        SoftButton MakeButton(string text,int x,int y,int width,int height,bool primary)
        {
            SoftButton button=new SoftButton{Text=text,Bounds=new Rectangle(x,y,width,height),Primary=primary,Font=Font};
            Controls.Add(button);return button;
        }
    }
}


