using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MouseStudioV2
{
    sealed class RefreshButton : SoftButton
    {
        protected override Rectangle TextBounds { get { int inset=(int)(40*DpiSupport.ForControl(this));return new Rectangle(inset,0,Width-inset-8,Height); } }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            float scale=DpiSupport.ForControl(this),x=24*scale,y=Height/2f,r=8*scale;
            Color color=Primary?Palette.Bg:Palette.Accent;
            e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
            using(Pen pen=new Pen(color,2*scale))e.Graphics.DrawArc(pen,x-r,y-r,r*2,r*2,35,290);
            using(SolidBrush brush=new SolidBrush(color))e.Graphics.FillPolygon(brush,new PointF[]{new PointF(x+r+2*scale,y-6*scale),new PointF(x+r+2*scale,y+1*scale),new PointF(x+r-5*scale,y-2*scale)});
        }
    }

    sealed partial class StudioForm
    {
        readonly CancellationTokenSource updateCancel = new CancellationTokenSource();
        readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();
        readonly ToolTip updateTip = new ToolTip();
        SoftButton updateButton;
        CheckBox checkUpdates;
        UpdateRelease availableUpdate;
        bool checkingUpdate;
        bool downloadingUpdate;

        void InitializeUpdateUi(Control footer)
        {
            updateButton = new RefreshButton { Text="检查更新",Bounds=new Rectangle(548,4,290,44),Font=Font };
            footer.Controls.Add(updateButton);
            updateButton.AccessibleName = "检查或安装更新";
            updateButton.Click += async delegate
            {
                if (checkingUpdate || downloadingUpdate) return;
                if (availableUpdate == null) await CheckUpdateAsync(true);
                else await InstallUpdateAsync();
            };
            updateTip.SetToolTip(updateButton, "检查新版本；发现新版后点击此处一键更新。个人设置保持不变。");
            updateTimer.Interval = 6 * 60 * 60 * 1000;
            updateTimer.Tick += async delegate { if (preferences.CheckUpdates) await CheckUpdateAsync(false); };
        }

        async void StartUpdateChecks()
        {
            try
            {
                await Task.Delay(1800, updateCancel.Token);
                if (cleaned) return;
                updateTimer.Start();
                string result = Path.Combine(Storage.Data, "更新结果.json");
                if (File.Exists(result))
                {
                    string text = File.ReadAllText(result);
                    File.Delete(result);
                    if (text.Contains("\"state\":\"failed\""))
                    {
                        SetStatus("上次更新没有完成，旧版已保留；可再次检查更新");
                        updateTip.SetToolTip(updateButton, "上次更新失败，详情：" + text);
                    }
                    else SetStatus("程序已更新，个人方案和设置已保留");
                }
                if (preferences.CheckUpdates) await CheckUpdateAsync(false);
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { if (!cleaned) Storage.Log(ex); }
        }

        async Task CheckUpdateAsync(bool manual)
        {
            if (checkingUpdate || downloadingUpdate || cleaned) return;
            checkingUpdate = true;
            updateButton.Text = "正在检查…";
            updateButton.Invalidate();
            try
            {
                UpdateRelease release = await Updates.CheckAsync(updateCancel.Token);
                if (cleaned) return;
                availableUpdate = release;
                updateButton.Primary = release != null;
                updateButton.Text = release == null ? "已是最新版 · 检查更新" : "更新到 " + release.Version;
                updateTip.SetToolTip(updateButton, release == null ? "当前版本 " + Updates.CurrentVersion.ToString(3) : "发现新版本，点击下载、校验并自动更新；保留个人数据。");
                if (release != null)
                {
                    SetStatus("发现新版本 " + release.Version + "，点击右侧 ↻ 更新");
                    if (!Visible) tray.ShowBalloonTip(4000, "Cursor Studio 有新版本", "发现 " + release.Version + "，打开窗口点击 ↻ 即可更新。", ToolTipIcon.Info);
                }
                else if (manual) SetStatus("当前已是最新版 " + Updates.CurrentVersion.ToString(3));
            }
            catch (Exception ex)
            {
                if (!cleaned)
                {
                    updateButton.Text = availableUpdate == null ? "检查失败 · 重试" : "更新到 " + availableUpdate.Version;
                    updateTip.SetToolTip(updateButton, "暂时无法检查更新：" + ex.Message);
                    if (manual) SetStatus("暂时无法检查更新，请检查网络后重试");
                }
            }
            finally { checkingUpdate = false; if (!cleaned) updateButton.Invalidate(); }
        }

        async Task InstallUpdateAsync()
        {
            if (availableUpdate == null || downloadingUpdate || cleaned) return;
            downloadingUpdate = true;
            string folder = null;
            UpdateRelease release = availableUpdate;
            updateButton.Text = "↓ 正在下载 0%";
            try
            {
                var progress = new Progress<int>(delegate(int value)
                {
                    if (!cleaned) { updateButton.Text = "↓ 下载更新 " + value + "%"; updateButton.Invalidate(); }
                });
                folder = await Updates.DownloadAsync(release, progress, updateCancel.Token);
                if (cleaned) return;
                updateButton.Text = "校验通过 · 准备更新";
                FlushSettings();
                if (!RestoreSettings(true)) throw new IOException("鼠标设置还未完整恢复，本次没有更新程序。");
                int guard = controller.GuardProcessId;
                using (Process helper = Updates.StartInstaller(folder, release, guard))
                {
                    if (helper == null) throw new IOException("无法启动更新助手。");
                }
                folder = null; // The helper now owns this staging directory.
                RequestExit(true);
            }
            catch (Exception ex)
            {
                if (!cleaned)
                {
                    SetStatus("更新未完成，原程序保留，可点击重试");
                    updateTip.SetToolTip(updateButton, ex.Message);
                    updateButton.Text = "更新失败 · 重试 " + release.Version;
                    Storage.Log(ex);
                }
            }
            finally
            {
                if (folder != null) try { Updates.CleanTemporary(folder); } catch { }
                downloadingUpdate = false;
                if (!cleaned) updateButton.Invalidate();
            }
        }

        void StopUpdateChecks()
        {
            updateCancel.Cancel();
            updateTimer.Dispose();
            updateTip.Dispose();
            updateCancel.Dispose();
        }
    }
}

