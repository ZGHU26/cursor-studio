using System;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using System.Diagnostics;

namespace MouseStudioV2
{
    sealed class EventWaitHandleProxy : IDisposable
    {
        public readonly EventWaitHandle Activate=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\CursorStudioV2_Activate");
        public readonly EventWaitHandle Restore=new EventWaitHandle(false,EventResetMode.AutoReset,"Local\\CursorStudioV2_Restore");
        public readonly EventWaitHandle RestoreDone=new EventWaitHandle(false,EventResetMode.ManualReset,"Local\\CursorStudioV2_RestoreDone");
        public void Dispose(){Activate.Dispose();Restore.Dispose();RestoreDone.Dispose();}
    }
    static class Program
    {
        [STAThread] static int Main(string[] args)
        {
            if(args.Length==2&&args[0]=="--install-update")return Updates.Install(args[1]);
            DpiSupport.Initialize();
            if(args.Length>0&&(args[0]=="--watch"||args[0]=="--crash-probe"||args[0]=="--orphan-probe")){string recoveryData=Environment.GetEnvironmentVariable("CURSORSTUDIO_RECOVERY_DATA");if(!string.IsNullOrEmpty(recoveryData))Storage.UseIsolatedData(recoveryData);}
            if(args.Length==1&&(args[0]=="--enable-startup"||args[0]=="--disable-startup")){try{StartupRegistration.SetEnabled(args[0]=="--enable-startup",Application.ExecutablePath);return 0;}catch(Exception ex){Storage.Log(ex);return 1;}}
            if(args.Length==3&&args[0]=="--watch"){int parent;if(!int.TryParse(args[1],out parent)||parent<=0)return 2;return CursorController.Watch(parent,args[2]);}
            #if TEST_BUILD
            if(args.Length==1&&(args[0]=="--crash-probe"||args[0]=="--orphan-probe"))
            {
                using(CursorController c=new CursorController()){c.Apply(new StudioSettings{Style=3,Size=56,LinkShape=true,Trail="ribbon"});if(args[0]=="--orphan-probe")c.KillGuardForTest();Process.GetCurrentProcess().Kill();}return 0;
            }
            #endif
            if(args.Length>0&&args[0]=="--restore")
            {
                try{using(EventWaitHandle e=EventWaitHandle.OpenExisting("Local\\CursorStudioV2_Restore"))using(EventWaitHandle done=EventWaitHandle.OpenExisting("Local\\CursorStudioV2_RestoreDone")){done.Reset();e.Set();return done.WaitOne(4000)?0:1;}}
                catch(WaitHandleCannotBeOpenedException){try{RecoveryJournal.RestoreSavedScheme();return 0;}catch(Exception ex){Storage.Log(ex);return 1;}}
            }
            Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length==2&&(args[0]=="--self-test"||args[0]=="--integration-test"))return Tests.Run(args[1],args[0]=="--integration-test");
            bool created;using(Mutex singleton=new Mutex(true,"Local\\CursorStudioV2_Main",out created))
            {
                if(!created){if(Array.IndexOf(args,"--startup")<0)try{using(EventWaitHandle e=EventWaitHandle.OpenExisting("Local\\CursorStudioV2_Activate"))e.Set();}catch{}return 0;}
                using(EventWaitHandleProxy signals=new EventWaitHandleProxy())
                {
                    if(File.Exists(RecoveryJournal.FilePath)){try{RecoveryJournal.RestoreSavedScheme();}catch(Exception recover){Storage.Log(recover);}}
                    AppPreferences preferences=AppPreferences.Load();bool canApply;string notice;StudioSettings s=LoadLaunchSettings(preferences.AutoApply,out canApply,out notice);if(AppPreferences.LastError.Length>0){canApply=false;notice="偏好设置损坏，已暂停自动应用；请确认启动与关闭设置。";}
                    try{Assets.SelectImport(s);}catch(Exception ex){Storage.Log(ex);s.Style=0;canApply=false;notice="自定义图片无法加载，请重新导入后应用。";}
                    StudioForm form=null;
                    Application.ThreadException+=delegate(object sender,ThreadExceptionEventArgs e){Storage.Log(e.Exception);if(form!=null){try{form.RequestExit(true);}catch{}}MessageBox.Show("程序遇到错误，已尝试恢复指针。详情已保存在数据文件夹的错误日志中。","鼠标指针");Application.Exit();};
                    try{using(form=new StudioForm(s,signals,preferences,Array.IndexOf(args,"--startup")>=0,canApply,notice))Application.Run(form);return 0;}
                    catch(Exception ex){Storage.Log(ex);if(form!=null)try{form.RestoreSettings();}catch{}MessageBox.Show("启动未完成："+ex.Message,"鼠标指针");return 1;}
                }
            }
        }
        internal static StudioSettings LoadLaunchSettings(bool autoApply,out bool canApply,out string notice)
        {
            StudioSettings current=Storage.Load(Storage.SettingsFile);canApply=false;notice=Storage.LastError.Length>0?"设置文件损坏，已载入备份或默认值；请确认后再应用。":"";
            if(!autoApply)return current;
            string file=File.Exists(Storage.SettingsFile)?Storage.SettingsFile:Storage.AppliedFile;
            if(!File.Exists(file))return current;
            StudioSettings applied=Storage.Load(file);if(Storage.LastError.Length>0){notice="上次方案无法完整读取，已暂停自动应用。";return current;}
            canApply=true;return applied;
        }
    }
}

