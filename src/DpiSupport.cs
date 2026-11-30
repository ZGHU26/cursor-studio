using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Windows.Forms;

namespace MouseStudioV2
{
    static class DpiSupport
    {
        [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point, uint flags);
        [DllImport("shcore.dll")] static extern int GetScaleFactorForMonitor(IntPtr monitor, out int scale);
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr window);

        public static void Initialize()
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { Native.SetProcessDPIAware(); }
        }

        public static float PointerScale()
        {
            try
            {
                int percentage;
                if (GetScaleFactorForMonitor(MonitorFromPoint(Cursor.Position, 2), out percentage) == 0)
                    return Math.Max(1f, Math.Min(4f, percentage / 100f));
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
            return 1f;
        }

        public static int CursorPixels(StudioSettings settings)
        {
            return Math.Min(384, Math.Max(24, (int)Math.Round(settings.Size * (settings.AutoDpi ? PointerScale() : 1f))));
        }

        public static float ForControl(Control control)
        {
            try { if (control.IsHandleCreated) return Math.Max(1f, GetDpiForWindow(control.Handle) / 96f); }
            catch (EntryPointNotFoundException) { }
            return 1f;
        }

        public static void ScaleForm(Form form)
        {
            float dpi;
            using (Graphics graphics = form.CreateGraphics()) dpi = graphics.DpiX;
            float factor = Math.Max(1f, dpi / 96f);
            var fonts = new Dictionary<Control, Font>();
            CaptureFonts(form, fonts);
            form.Scale(new SizeF(factor, factor));
            foreach (var pair in fonts)
                pair.Key.Font = new Font(pair.Value.FontFamily, pair.Value.Size * factor, pair.Value.Style, pair.Value.Unit);
            form.AutoScaleDimensions = new SizeF(dpi, dpi);
            form.AutoScaleMode = AutoScaleMode.Dpi;
            Rectangle work = Screen.FromControl(form).WorkingArea;
            form.MinimumSize = new Size(Math.Min(form.MinimumSize.Width, work.Width - 24), Math.Min(form.MinimumSize.Height, work.Height - 24));
            form.Size = new Size(Math.Min(form.Width, work.Width - 24), Math.Min(form.Height, work.Height - 24));
        }

        static void CaptureFonts(Control control, Dictionary<Control, Font> fonts)
        {
            fonts.Add(control, control.Font);
            foreach (Control child in control.Controls) CaptureFonts(child, fonts);
        }
    }
}
