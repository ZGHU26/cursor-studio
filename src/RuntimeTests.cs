using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Windows.Forms;

namespace MouseStudioV2
{
    static class RuntimeTests
    {
        static readonly List<string> log=new List<string>();
        static void Check(bool condition,string message){if(!condition)throw new Exception(message);}
        static void Pass(string text){log.Add("PASS "+text);}
        static readonly BindingFlags Instance=BindingFlags.Instance|BindingFlags.NonPublic;
        [STAThread] public static int Main(string[] args)
        {
            string sandbox=Path.Combine(Path.GetTempPath(),"CursorStudio-tests-"+Guid.NewGuid().ToString("N"));
            Storage.UseIsolatedData(sandbox);
            string results=args.Length>0?Path.GetFullPath(args[0]):Path.Combine(Path.GetTempPath(),"CursorStudio-results-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(results);
            string output=Path.Combine(results,"runtime-result.txt");
            try
            {
                DpiSupport.Initialize();Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
                TestPreferences();TestCommands();TestLaunchSettings();TestDialog();TestLifecycle();TestSavedLibrary();TestCancelAndJournal();UpdateTests.Run();Pass("updater metadata / hash source validation / zip traversal rejection / rollback / parent wait / restart / settings preservation");
                log.Add("SUCCESS "+DateTime.Now.ToString("s"));File.WriteAllLines(output,log.ToArray(),Encoding.UTF8);return 0;
            }
            catch(Exception ex){log.Add("FAIL "+ex);File.WriteAllLines(output,log.ToArray(),Encoding.UTF8);return 1;}
            finally{string temp=Path.GetFullPath(Path.GetTempPath());if(Path.GetFullPath(sandbox).StartsWith(temp,StringComparison.OrdinalIgnoreCase)&&Path.GetFileName(sandbox).StartsWith("CursorStudio-tests-"))try{Directory.Delete(sandbox,true);}catch{}}
        }
        static void TestPreferences()
        {
            string f=Path.Combine(Storage.Data,"isolated-prefs.xml");
            foreach(string path in new[]{f,f+".bak",f+".tmp"})if(File.Exists(path))File.Delete(path);
            AppPreferences p=new AppPreferences{AutoApply=false,StartupInTray=false,CloseAction="tray"};p.Save(f);
            AppPreferences a=AppPreferences.Load(f);Check(!a.AutoApply&&!a.StartupInTray&&a.CloseAction=="tray","preferences roundtrip changed");
            new AppPreferences{AutoApply=true,StartupInTray=true,CloseAction="exit"}.Save(f);File.WriteAllText(f,"<broken");
            a=AppPreferences.Load(f);Check(!a.AutoApply&&!a.StartupInTray&&a.CloseAction=="tray"&&!string.IsNullOrEmpty(AppPreferences.LastError),"preferences backup recovery failed");
            File.WriteAllText(f+".bak","broken backup");a=AppPreferences.Load(f);Check(a.AutoApply&&a.StartupInTray&&a.CloseAction=="ask","preferences default fallback failed");
            Check(AppPreferences.ResolveAction(null)=="ask"&&AppPreferences.ResolveAction("unknown")=="ask"&&AppPreferences.ResolveAction("TRAY")=="tray"&&AppPreferences.ResolveAction("EXIT")=="exit","close action normalization failed");
            Pass("AppPreferences roundtrip, corrupt primary/backup fallback, invalid action normalization");
        }
        static void TestCommands()
        {
            string exe=Path.Combine(Path.GetTempPath(),"中文 空格", "MouseStudio.exe");
            Check(StartupRegistration.Command(exe)=="\""+exe+"\" --startup","startup command quoting changed");
            bool rejected=false;try{StartupRegistration.Command("D:\\bad\"file.exe");}catch(ArgumentException){rejected=true;}Check(rejected,"quoted path accepted");
            Pass("StartupRegistration.Command quotes Chinese/space path; no registry writes invoked");
        }
        static void ClearLaunchFiles()
        {
            foreach(string file in new[]{Storage.SettingsFile,Storage.AppliedFile})foreach(string suffix in new[]{"",".bak",".tmp"})if(File.Exists(file+suffix))File.Delete(file+suffix);
        }
        static void TestLaunchSettings()
        {
            ClearLaunchFiles();Storage.Save(new StudioSettings{Style=2,Size=48},Storage.SettingsFile);Storage.Save(new StudioSettings{Style=5,Size=56},Storage.AppliedFile);
            bool apply;string notice;StudioSettings s=Program.LoadLaunchSettings(true,out apply,out notice);Check(apply&&s.Style==2&&s.Size==48,"launch did not retain latest settings");
            s=Program.LoadLaunchSettings(false,out apply,out notice);Check(!apply&&s.Style==2,"disabled auto-apply did not preserve draft preview");
            File.WriteAllText(Storage.AppliedFile,"broken");s=Program.LoadLaunchSettings(true,out apply,out notice);Check(apply&&s.Style==2,"obsolete applied snapshot replaced latest valid settings");
            ClearLaunchFiles();Storage.Save(new StudioSettings{Style=1},Storage.SettingsFile);s=Program.LoadLaunchSettings(true,out apply,out notice);Check(apply&&s.Style==1,"legacy draft-only migration failed");
            File.WriteAllText(Storage.SettingsFile,"broken");s=Program.LoadLaunchSettings(true,out apply,out notice);Check(!apply&&notice.Length>0,"broken legacy settings enabled auto-apply");
            ClearLaunchFiles();s=Program.LoadLaunchSettings(true,out apply,out notice);Check(!apply,"fresh install unexpectedly applies default cursor");
            Pass("launch retains latest settings and color, rejects damaged current configuration, migrates legacy settings");
        }
        static void DialogKey(CloseChoiceDialog d,Keys key)
        {
            MethodInfo process=typeof(Form).GetMethod("ProcessDialogKey",Instance);
            Check((bool)process.Invoke(d,new object[]{key}),"dialog key was not handled");
        }
        static void RunDialog(Action<CloseChoiceDialog> action,string expected)
        {
            Exception failure=null;
            using(CloseChoiceDialog d=new CloseChoiceDialog())using(Timer timer=new Timer{Interval=60})
            {
                timer.Tick+=delegate{timer.Stop();try{action(d);}catch(Exception ex){failure=ex;d.DialogResult=DialogResult.Cancel;d.Close();}};
                d.Shown+=delegate{timer.Start();};d.ShowDialog();if(failure!=null)throw failure;Check(d.Choice==expected,"dialog choice should be "+expected+", got "+d.Choice);
            }
        }
        static void TestDialog()
        {
            using(CloseChoiceDialog d=new CloseChoiceDialog()){Check(d.Choice=="cancel"&&!d.RememberChoice,"dialog unsafe default");Check(((Control)d.AcceptButton).Text.Contains("最小化到托盘"),"Enter default isn't tray");Check(((Control)d.CancelButton).Text=="取消","Escape cancel missing");}
            RunDialog(delegate(CloseChoiceDialog d){DialogKey(d,Keys.Enter);},"tray");
            RunDialog(delegate(CloseChoiceDialog d){DialogKey(d,Keys.Escape);},"cancel");
            RunDialog(delegate(CloseChoiceDialog d){Button button=d.Controls.OfType<Button>().Single(b=>b.Text.Contains("退出程序"));button.PerformClick();},"exit");
            RunDialog(delegate(CloseChoiceDialog d){d.Controls.OfType<CheckBox>().Single().Checked=true;((Button)d.AcceptButton).PerformClick();Check(d.RememberChoice,"remember choice wasn't captured");},"tray");
            Pass("CloseChoiceDialog safe default, Enter to tray, Escape to cancel, explicit exit and remember-choice");
        }
        static void PauseSignals(StudioForm f){((Timer)typeof(StudioForm).GetField("signalTimer",Instance).GetValue(f)).Stop();}
        static StudioForm NewForm(EventWaitHandleProxy signals,string action)
        {
            StudioForm f=new StudioForm(new StudioSettings(),signals,new AppPreferences{AutoApply=false,CloseAction=action},false,false,"");PauseSignals(f);return f;
        }
        static void TestLifecycle()
        {
            using(EventWaitHandleProxy signals=new EventWaitHandleProxy())
            {
                using(StudioForm f=NewForm(signals,"tray"))
                {
                    f.Show();Application.DoEvents();f.Close();Application.DoEvents();Check(!f.Visible&&!f.IsDisposed,"tray close disposed or left window visible");
                    f.RequestExit();Application.DoEvents();Check(f.IsDisposed,"RequestExit did not dispose tray-hidden form");
                }
                StudioForm direct=NewForm(signals,"ask");direct.Dispose();direct.Dispose();Check(direct.IsDisposed,"direct Dispose failed");
                Check((bool)typeof(StudioForm).GetField("cleaned",Instance).GetValue(direct),"direct Dispose skipped cleanup");
                using(StudioForm f=NewForm(signals,"ask"))
                {
                    FormClosingEventArgs e=new FormClosingEventArgs(CloseReason.WindowsShutDown,false);
                    typeof(StudioForm).GetMethod("OnFormClosing",Instance).Invoke(f,new object[]{e});Check(!e.Cancel,"shutdown was canceled or prompted");
                }
                using(StudioForm f=NewForm(signals,"ask"))using(Timer timer=new Timer{Interval=35})
                {
                    Exception failure=null;int ticks=0;
                    timer.Tick+=delegate{try{CloseChoiceDialog dialog=Application.OpenForms.Cast<Form>().OfType<CloseChoiceDialog>().FirstOrDefault();if(dialog!=null){((Button)dialog.AcceptButton).PerformClick();timer.Stop();}else if(++ticks>80){timer.Stop();failure=new Exception("close prompt never appeared");}}catch(Exception ex){failure=ex;timer.Stop();}};
                    f.Show();Application.DoEvents();timer.Start();f.Close();timer.Stop();if(failure!=null)throw failure;Check(!f.Visible&&!f.IsDisposed,"ask->tray didn't retain hidden form");f.RequestExit();
                }
            }
            Pass("StudioForm tray close retains resources, RequestExit disposes, direct Dispose cleans up, shutdown bypasses prompt, ask selects tray");
        }
        static void TestSavedLibrary()
        {
            using(SaveSchemeDialog dialog=new SaveSchemeDialog(new StudioSettings{Style=2,Accent=Color.Coral.ToArgb()}))
            {dialog.Show();Application.DoEvents();Check(dialog.Controls.OfType<TextBox>().Single().Text.Length>0,"missing default scheme name");dialog.Controls.OfType<Button>().Single(b=>b.DialogResult==DialogResult.No).PerformClick();Check(dialog.DialogResult==DialogResult.No,"keep-only choice failed");}
            using(EventWaitHandleProxy signals=new EventWaitHandleProxy())using(StudioForm f=NewForm(signals,"tray"))
            {
                StudioSettings current=(StudioSettings)typeof(StudioForm).GetField("settings",Instance).GetValue(f);current.Style=2;current.Accent=Color.Coral.ToArgb();current.Size=64;
                string name="SavedColor-"+Guid.NewGuid().ToString("N");bool saved=(bool)typeof(StudioForm).GetMethod("PersistProfile",Instance).Invoke(f,new object[]{name});Check(saved,"preset not saved");
                ListBox list=(ListBox)typeof(StudioForm).GetField("profiles",Instance).GetValue(f);Check(list.Items.Contains(name)&&name.Equals(list.SelectedItem),"saved preset not displayed/selected");
                current.Accent=Color.Blue.ToArgb();StudioSettings read=Storage.Load(Path.Combine(Storage.Presets,name+".xml"));Check(read.Accent==Color.Coral.ToArgb()&&read.Style==2&&read.Size==64,"named preset was mutated with current settings");
            }
            Pass("save dialog keep-only option; named color preset persisted, listed, selected, independent from later changes");
        }
        static void TestCancelAndJournal()
        {
            using(EventWaitHandleProxy signals=new EventWaitHandleProxy())using(StudioForm form=NewForm(signals,"tray"))
            {
                StudioSettings baseline=((StudioSettings)typeof(StudioForm).GetField("settings",Instance).GetValue(form)).Copy();
                StudioSettings changed=(StudioSettings)typeof(StudioForm).GetField("settings",Instance).GetValue(form);changed.Accent=Color.Red.ToArgb();
                Storage.Save(changed,Storage.SettingsFile);form.CancelChanges();
                Check(Storage.Load(Storage.SettingsFile).SameVisual(baseline),"cancelled color remained in startup file");
                bool apply;string notice;Check(Program.LoadLaunchSettings(true,out apply,out notice).SameVisual(baseline),"reopen used cancelled draft");
            }
            RecoveryJournal.Write(7,"test-session");Check(RecoveryJournal.Read().MouseTrails==7,"trail journal lost value");RecoveryJournal.Clear("other-session");Check(File.Exists(RecoveryJournal.FilePath),"unrelated session deleted journal");RecoveryJournal.Clear("test-session");Check(!File.Exists(RecoveryJournal.FilePath),"successful session did not clear journal");
            Check(Storage.SafeName("CONIN$")!="CONIN$"&&Storage.SafeName("COM1 .txt")!="COM1 .txt","reserved file names not normalized");
            Pass("cancel rolls persisted draft back and survives reopen; recovery journal preserves trail count and session ownership");
        }
    }
}


