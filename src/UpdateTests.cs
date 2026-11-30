using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Web.Script.Serialization;

namespace MouseStudioV2
{
    static class UpdateTests
    {
        static void Check(bool value, string message) { if (!value) throw new Exception(message); }
        static void Reject(Action action, string message)
        {
            try { action(); } catch (InvalidDataException) { return; }
            throw new Exception(message);
        }
        public static void Run()
        {
            string root = Path.Combine(Path.GetTempPath(), "CursorStudio-update-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(root);
            try
            {
                string json = "{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v9.0.0\",\"html_url\":\"https://github.com/ZGHU26/cursor-studio/releases/tag/v9.0.0\",\"assets\":[{\"name\":\"CursorStudio-9.0.0-Windows.zip\",\"size\":500,\"digest\":\"sha256:" + new string('a',64) + "\",\"browser_download_url\":\"https://github.com/ZGHU26/cursor-studio/releases/download/v9.0.0/CursorStudio-9.0.0-Windows.zip\"}]}";
                Check(Updates.ParseRelease(json, new Version(2,4,0,0)).Version == "9.0.0", "new version not detected");
                Check(Updates.ParseRelease(json, new Version(9,0,0,0)) == null, "same version offered");
                Reject(delegate { Updates.ParseRelease(json.Replace("https://github.com/ZGHU26/cursor-studio/releases/download/", "https://example.com/"), new Version(2,4,0,0)); }, "foreign update source accepted");
                Reject(delegate { Updates.ParseRelease(json.Replace(new string('a',64), "bad"), new Version(2,4,0,0)); }, "invalid digest accepted");

                string bad = Path.Combine(root, "bad.zip");
                using (var zip = ZipFile.Open(bad, ZipArchiveMode.Create)) using (var writer = new StreamWriter(zip.CreateEntry("CursorStudio/../outside.txt").Open())) writer.Write("bad");
                Reject(delegate { Updates.Extract(bad, Path.Combine(root,"bad-stage"), "2.4.0"); }, "zip traversal accepted");
                Check(!File.Exists(Path.Combine(root,"outside.txt")), "zip escaped staging");

                string target = Path.Combine(root,"target"), stage = Path.Combine(root,"stage");
                Directory.CreateDirectory(target); Directory.CreateDirectory(stage); Directory.CreateDirectory(Path.Combine(target,"数据"));
                string user = Path.Combine(target,"数据","设置.xml");File.WriteAllText(user,"my-color-and-presets");
                File.WriteAllText(Path.Combine(target,"MouseStudio.exe"),"old-program");File.WriteAllText(Path.Combine(target,"MouseStudio.exe.config"),"old-config");
                File.WriteAllText(Path.Combine(stage,"MouseStudio.exe"),"new-program");File.WriteAllText(Path.Combine(stage,"MouseStudio.exe.config"),"new-config");
                try { Updates.ReplaceFiles(stage,target,Path.Combine(root,"rollback"),1);throw new Exception("failure injection not triggered"); } catch(IOException) { }
                Check(File.ReadAllText(Path.Combine(target,"MouseStudio.exe")) == "old-program", "rollback failed");
                Check(File.ReadAllText(user) == "my-color-and-presets", "rollback touched personal settings");

                // Build an isolated tiny app to exercise parent wait, replacement and restart.
                string fixture = Path.Combine(root,"fixture.cs"), compiled = Path.Combine(stage,"MouseStudio.exe");
                File.WriteAllText(fixture,"using System;using System.IO;using System.Reflection;using System.Threading;[assembly:AssemblyFileVersion(\"2.4.0.0\")]class Fixture{static void Main(string[] a){if(a.Length>0){Thread.Sleep(1200);return;}File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,\"restarted.txt\"),\"ok\");}}");
                string compiler = Path.Combine(Environment.GetEnvironmentVariable("WINDIR"),"Microsoft.NET","Framework64","v4.0.30319","csc.exe");
                if(!File.Exists(compiler)) compiler = compiler.Replace("Framework64","Framework");
                using(var c=Process.Start(new ProcessStartInfo(compiler,"/nologo /target:winexe /out:\""+compiled+"\" \""+fixture+"\""){UseShellExecute=false,CreateNoWindow=true})){c.WaitForExit();Check(c.ExitCode==0,"fixture build failed");}
                File.WriteAllText(Path.Combine(stage,"MouseStudio.exe.config"),"<configuration/>");
                string package = Path.Combine(root,"package");Directory.CreateDirectory(package);Directory.CreateDirectory(Path.Combine(package,"CursorStudio"));
                foreach(string file in Directory.GetFiles(stage)) File.Copy(file,Path.Combine(package,"CursorStudio",Path.GetFileName(file)));
                string archive = Path.Combine(root,"update.zip");ZipFile.CreateFromDirectory(package,archive);
                string parentExe = Path.Combine(root,"parent.exe");File.Copy(compiled,parentExe);
                using(var parent=Process.Start(new ProcessStartInfo(parentExe,"wait"){UseShellExecute=false,CreateNoWindow=true}))
                {
                    var job = new UpdateJob{Target=target,Archive=archive,Sha256=Updates.Hash(archive),Version="2.4.0",ParentId=parent.Id,ParentStarted=parent.StartTime.ToUniversalTime().Ticks,GuardId=0};
                    string jobFile=Path.Combine(root,"job.json");File.WriteAllText(jobFile,new JavaScriptSerializer().Serialize(job));
                    Check(Updates.InstallUnderMutex(jobFile,"Local\\CursorStudioUpdateTest_"+Guid.NewGuid().ToString("N"))==0,"installer failed");
                }
                for(int i=0;i<60&&!File.Exists(Path.Combine(target,"restarted.txt"));i++) Thread.Sleep(50);
                Check(File.Exists(Path.Combine(target,"restarted.txt")),"new app did not restart");
                Check(File.ReadAllText(user)=="my-color-and-presets","update overwrote personal data");
                Check(File.ReadAllText(Path.Combine(target,"数据","更新结果.json")).Contains("success"),"success result missing");
            }
            finally { Updates.CleanTemporary(root); }
        }
    }
}
