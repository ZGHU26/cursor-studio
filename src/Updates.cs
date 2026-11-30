using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace MouseStudioV2
{
    public sealed class UpdateRelease
    {
        public string Version;
        public string DownloadUrl;
        public string Sha256;
        public long Size;
        public string ReleaseUrl;
    }

    public sealed class UpdateJob
    {
        public string Target;
        public string Archive;
        public string Sha256;
        public string Version;
        public int ParentId;
        public long ParentStarted;
        public int GuardId;
    }

    static class Updates
    {
        public const string LatestUrl = "https://api.github.com/repos/ZGHU26/cursor-studio/releases/latest";
        const long MaxArchive = 32 * 1024 * 1024;
        internal static readonly string[] AllowedFiles = { "MouseStudio.exe", "MouseStudio.exe.config", "README.md", "CHANGELOG.md", "LICENSE", "LICENSE.txt", "使用说明.txt", "开源参考与许可.txt", "启动鼠标指针.cmd", "恢复系统鼠标.cmd" };
        static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 2 * 1024 * 1024 };

        public static Version CurrentVersion { get { return Assembly.GetExecutingAssembly().GetName().Version; } }

        public static UpdateRelease ParseRelease(string text, Version current)
        {
            var root = Json.Deserialize<Dictionary<string, object>>(text);
            if (root == null || Convert.ToBoolean(root["draft"]) || Convert.ToBoolean(root["prerelease"])) return null;
            string tag = Convert.ToString(root["tag_name"]).TrimStart('v', 'V');
            Version version;
            if (!Version.TryParse(tag, out version) || version.Major < 1) throw new InvalidDataException("版本号不受支持。");
            Version normalized = new Version(version.Major, version.Minor, Math.Max(0, version.Build), Math.Max(0, version.Revision));
            if (normalized <= current) return null;
            System.Collections.IEnumerable assets = root["assets"] as System.Collections.IEnumerable;
            if (assets == null) throw new InvalidDataException("发布内容缺少附件。");
            string expected = "CursorStudio-" + tag + "-Windows.zip";
            foreach (object item in assets)
            {
                var asset = item as Dictionary<string, object>;
                if (asset == null || Convert.ToString(asset["name"]) != expected) continue;
                string url = Convert.ToString(asset["browser_download_url"]);
                string digest = asset.ContainsKey("digest") ? Convert.ToString(asset["digest"]) : "";
                if (!url.StartsWith("https://github.com/ZGHU26/cursor-studio/releases/download/", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("更新地址不属于本项目。");
                long size = Convert.ToInt64(asset["size"], CultureInfo.InvariantCulture);
                if (size < 100 || size > MaxArchive || !digest.StartsWith("sha256:") || !ValidHash(digest.Substring(7))) throw new InvalidDataException("新版本尚未提供可校验的完整更新包。");
                return new UpdateRelease { Version = tag, DownloadUrl = url, Sha256 = digest.Substring(7).ToLowerInvariant(), Size = size, ReleaseUrl = Convert.ToString(root["html_url"]) };
            }
            throw new InvalidDataException("新版本的 Windows 更新包尚未就绪，请稍后重试。");
        }

        static bool ValidHash(string hash)
        {
            if (hash == null || hash.Length != 64) return false;
            foreach (char c in hash) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        static HttpWebRequest Request(string url)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.UserAgent = "CursorStudio/" + CurrentVersion;
            request.Accept = "application/vnd.github+json";
            request.Timeout = 15000;
            request.ReadWriteTimeout = 30000;
            return request;
        }

        public static Task<UpdateRelease> CheckAsync(CancellationToken cancel)
        {
            return Task.Run(delegate
            {
                var request = Request(LatestUrl);
                using (cancel.Register(request.Abort))
                using (var response = request.GetResponse())
                using (var stream = response.GetResponseStream())
                using (var buffer = new MemoryStream())
                {
                    byte[] bytes = new byte[8192];
                    int count;
                    while ((count = stream.Read(bytes, 0, bytes.Length)) > 0)
                    {
                        cancel.ThrowIfCancellationRequested();
                        if (buffer.Length + count > 2 * 1024 * 1024) throw new InvalidDataException("版本信息过大。");
                        buffer.Write(bytes, 0, count);
                    }
                    return ParseRelease(Encoding.UTF8.GetString(buffer.ToArray()), CurrentVersion);
                }
            }, cancel);
        }

        public static Task<string> DownloadAsync(UpdateRelease release, IProgress<int> progress, CancellationToken cancel)
        {
            return Task.Run(delegate
            {
                string folder = Path.Combine(Path.GetTempPath(), "CursorStudio-update-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(folder);
                string archive = Path.Combine(folder, "update.zip");
                try
                {
                    var request = Request(release.DownloadUrl);
                    using (cancel.Register(request.Abort))
                    using (var response = request.GetResponse())
                    using (var input = response.GetResponseStream())
                    using (var output = File.Create(archive))
                    {
                        byte[] bytes = new byte[65536];
                        long total = 0;
                        int count;
                        while ((count = input.Read(bytes, 0, bytes.Length)) > 0)
                        {
                            cancel.ThrowIfCancellationRequested();
                            total += count;
                            if (total > release.Size || total > MaxArchive) throw new InvalidDataException("下载内容大小不符。");
                            output.Write(bytes, 0, count);
                            if (progress != null) progress.Report((int)(total * 100 / release.Size));
                        }
                        output.Flush(true);
                        if (total != release.Size) throw new InvalidDataException("更新包未完整下载。");
                    }
                    if (!Hash(archive).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("更新包校验失败，未修改程序。");
                    Extract(archive, Path.Combine(folder, "stage"), release.Version);
                    return folder;
                }
                catch { CleanTemporary(folder); throw; }
            }, cancel);
        }

        internal static string Hash(string file)
        {
            using (var input = File.OpenRead(file))
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(input)).Replace("-", "").ToLowerInvariant();
        }

        internal static void Extract(string archive, string stage, string version)
        {
            Directory.CreateDirectory(stage);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            using (var zip = ZipFile.OpenRead(archive))
            {
                if (zip.Entries.Count > 100) throw new InvalidDataException("更新包包含过多文件。");
                foreach (var entry in zip.Entries)
                {
                    string path = entry.FullName.Replace('\\', '/');
                    foreach (string part in path.Split('/')) if (part == ".." || part == "." || part.Contains(":")) throw new InvalidDataException("更新包路径无效。");
                    if (!path.StartsWith("CursorStudio/", StringComparison.Ordinal) || path.StartsWith("/")) throw new InvalidDataException("更新包目录不受支持。");
                    if ((entry.ExternalAttributes >> 16 & 0xF000) == 0xA000) throw new InvalidDataException("更新包不能包含符号链接。");
                    string name = path.Substring("CursorStudio/".Length);
                    if (name.Length == 0 && path.EndsWith("/")) continue;
                    if (Array.IndexOf(AllowedFiles, name) < 0 || !names.Add(name)) throw new InvalidDataException("更新包包含重复或未允许的文件：" + name);
                    total += entry.Length;
                    if (entry.Length > MaxArchive || total > 64 * 1024 * 1024) throw new InvalidDataException("更新包展开大小超出限制。");
                    entry.ExtractToFile(Path.Combine(stage, name), true);
                }
            }
            if (!names.Contains("MouseStudio.exe") || !names.Contains("MouseStudio.exe.config")) throw new InvalidDataException("更新包缺少程序文件。");
            Version actual = new Version(FileVersionInfo.GetVersionInfo(Path.Combine(stage, "MouseStudio.exe")).FileVersion);
            Version expected = new Version(version);
            if (actual.Major != expected.Major || actual.Minor != expected.Minor || actual.Build != Math.Max(0, expected.Build)) throw new InvalidDataException("程序版本与发布版本不符。");
        }

        public static Process StartInstaller(string folder, UpdateRelease release, int guard)
        {
            string helper = Path.Combine(folder, "CursorStudioUpdate.exe");
            File.Copy(System.Windows.Forms.Application.ExecutablePath, helper, true);
            File.Copy(System.Windows.Forms.Application.ExecutablePath + ".config", helper + ".config", true);
            var parent = Process.GetCurrentProcess();
            var job = new UpdateJob { Target = Storage.Root.TrimEnd(Path.DirectorySeparatorChar), Archive = Path.Combine(folder, "update.zip"), Sha256 = release.Sha256, Version = release.Version, ParentId = parent.Id, ParentStarted = parent.StartTime.ToUniversalTime().Ticks, GuardId = guard };
            string jobFile = Path.Combine(folder, "job.json");
            File.WriteAllText(jobFile, Json.Serialize(job), Encoding.UTF8);
            return Process.Start(new ProcessStartInfo(helper, "--install-update \"" + jobFile + "\"") { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
        }

        internal static void ReplaceFiles(string stage, string target, string backup, int failAfter)
        {
            string root = Path.GetFullPath(target).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!File.Exists(Path.Combine(root, "MouseStudio.exe"))) throw new InvalidDataException("目标目录没有 Cursor Studio。");
            if ((File.GetAttributes(root) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("更新目录不能是链接。");
            Directory.CreateDirectory(backup);
            var touched = new List<string>();
            var existed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                foreach (string name in AllowedFiles)
                {
                    string source = Path.Combine(stage, name), destination = Path.Combine(root, name);
                    if (!File.Exists(source)) continue;
                    if (File.Exists(destination))
                    {
                        if ((File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0) throw new InvalidDataException("程序文件不能是链接。");
                        File.Copy(destination, Path.Combine(backup, name), true);
                        existed.Add(name);
                    }
                    touched.Add(name);
                    AtomicCopy(source, destination);
                    if (failAfter > 0 && touched.Count == failAfter) throw new IOException("模拟更新失败。");
                }
            }
            catch (Exception original)
            {
                var errors = new List<Exception>();
                for (int i = touched.Count - 1; i >= 0; i--)
                {
                    string name = touched[i], destination = Path.Combine(root, name);
                    try
                    {
                        if (existed.Contains(name))
                        {
                            string prior = Path.Combine(backup, name);
                            if (!File.Exists(destination) || Hash(destination) != Hash(prior)) AtomicCopy(prior, destination);
                        }
                        else if (File.Exists(destination)) File.Delete(destination);
                    }
                    catch (Exception restore) { errors.Add(restore); }
                }
                if (errors.Count > 0) { errors.Insert(0, original); throw new AggregateException("更新失败，部分文件还原失败，请查看更新备份。", errors); }
                throw;
            }
        }

        static void AtomicCopy(string source, string destination)
        {
            string temporary = destination + ".update-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, temporary, false);
                if (File.Exists(destination)) File.Replace(temporary, destination, null);
                else File.Move(temporary, destination);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }

        public static int Install(string jobFile)
        {
            return InstallUnderMutex(jobFile, "Local\\CursorStudioV2_Main");
        }

        internal static int InstallUnderMutex(string jobFile, string mutexName)
        {
            UpdateJob job = null;
            bool parentStopped = false;
            try
            {
                job = Json.Deserialize<UpdateJob>(File.ReadAllText(jobFile));
                string folder = Path.GetDirectoryName(Path.GetFullPath(jobFile));
                if (!IsTemporary(folder) || Path.GetFullPath(job.Archive) != Path.Combine(folder, "update.zip") || !ValidHash(job.Sha256)) throw new InvalidDataException("更新任务无效。");
                if (!Hash(job.Archive).Equals(job.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("安装前校验失败。");
                string stage = Path.Combine(folder, "install-stage");
                Extract(job.Archive, stage, job.Version);
                try
                {
                    using (var parent = Process.GetProcessById(job.ParentId))
                    {
                        if (parent.StartTime.ToUniversalTime().Ticks != job.ParentStarted) throw new InvalidDataException("更新任务所属进程不符。");
                        if (!parent.WaitForExit(60000)) throw new IOException("程序尚未退出，更新已取消。");
                    }
                }
                catch (ArgumentException) { }
                parentStopped = true;
                if (job.GuardId > 0) try { using (var guard = Process.GetProcessById(job.GuardId)) if (!guard.WaitForExit(10000)) throw new IOException("恢复进程尚未结束。"); } catch (ArgumentException) { }
                using (var mutex = new Mutex(false, mutexName))
                {
                    bool owned;
                    try { owned = mutex.WaitOne(15000); } catch (AbandonedMutexException) { owned = true; }
                    if (!owned) throw new IOException("另一个实例已启动，更新已取消。");
                    try
                    {
                        string backup = Path.Combine(job.Target, "数据", "更新备份", DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N").Substring(0, 6));
                        ReplaceFiles(stage, job.Target, backup, 0);
                        WriteResult(job.Target, "success", "已更新到 " + job.Version);
                    }
                    finally { mutex.ReleaseMutex(); }
                }
                Restart(job.Target);
                return 0;
            }
            catch (Exception ex)
            {
                if (job != null && parentStopped)
                {
                    try { WriteResult(job.Target, "failed", ex.Message); Restart(job.Target); } catch { }
                }
                return 1;
            }
        }

        static void Restart(string target) { Process.Start(new ProcessStartInfo(Path.Combine(target, "MouseStudio.exe")) { UseShellExecute = false }); }
        static void WriteResult(string target, string state, string message)
        {
            string data = Path.Combine(target, "数据");
            Directory.CreateDirectory(data);
            File.WriteAllText(Path.Combine(data, "更新结果.json"), Json.Serialize(new { state = state, message = message }), Encoding.UTF8);
            File.AppendAllText(Path.Combine(data, "更新日志.txt"), DateTime.UtcNow.ToString("s") + " " + state + " " + message + Environment.NewLine, Encoding.UTF8);
        }
        static bool IsTemporary(string folder)
        {
            string root = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            return Path.GetFullPath(folder).StartsWith(root, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(folder).StartsWith("CursorStudio-update-", StringComparison.Ordinal);
        }
        internal static void CleanTemporary(string folder) { if (IsTemporary(folder) && Directory.Exists(folder)) Directory.Delete(folder, true); }
    }
}
