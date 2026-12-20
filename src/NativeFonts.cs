using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;

namespace KrupnyShrift
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct LOGFONT
    {
        public int lfHeight, lfWidth, lfEscapement, lfOrientation, lfWeight;
        public byte lfItalic, lfUnderline, lfStrikeOut, lfCharSet, lfOutPrecision, lfClipPrecision, lfQuality, lfPitchAndFamily;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string lfFaceName;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct NONCLIENTMETRICS
    {
        public int cbSize, iBorderWidth, iScrollWidth, iScrollHeight, iCaptionWidth, iCaptionHeight;
        public LOGFONT lfCaptionFont;
        public int iSmCaptionWidth, iSmCaptionHeight;
        public LOGFONT lfSmCaptionFont;
        public int iMenuWidth, iMenuHeight;
        public LOGFONT lfMenuFont, lfStatusFont, lfMessageFont;
        public int iPaddedBorderWidth;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct ICONMETRICS
    {
        public int cbSize, iHorzSpacing, iVertSpacing, iTitleWrap;
        public LOGFONT lfFont;
    }

    /// <summary>Что и как менять.</summary>
    public class FontChoice
    {
        public string Face = "Segoe UI";
        public int Pt = 9;
        public bool Bold;
        public bool Icons = true, Menus = true, Captions = true, Messages = true, Status = true;

        public bool AnyMetrics { get { return Menus || Captions || Messages || Status; } }

        public static FontChoice WindowsDefault()
        {
            return new FontChoice();
        }
    }

    /// <summary>Чтение и запись системных шрифтов Windows (те, что раньше были в «Дополнительном оформлении»).</summary>
    public static class NativeFonts
    {
        const uint SPI_GETICONTITLELOGFONT = 0x001F, SPI_SETICONTITLELOGFONT = 0x0022;
        const uint SPI_GETNONCLIENTMETRICS = 0x0029, SPI_SETNONCLIENTMETRICS = 0x002A;
        const uint SPI_GETICONMETRICS = 0x002D, SPI_SETICONMETRICS = 0x002E;
        const uint SPIF_UPDATEINIFILE = 0x01;
        const uint WM_SETTINGCHANGE = 0x001A, SMTO_ABORTIFHUNG = 0x0002;
        static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        static extern bool SpiMetrics(uint action, uint param, ref NONCLIENTMETRICS v, uint flags);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        static extern bool SpiFont(uint action, uint param, ref LOGFONT v, uint flags);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        static extern bool SpiIcons(uint action, uint param, ref ICONMETRICS v, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint msg, IntPtr wParam, string lParam, uint flags, uint timeout, out IntPtr result);
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
        [DllImport("gdi32.dll")] static extern int GetDeviceCaps(IntPtr dc, int index);

        static int dpi;
        public static int Dpi
        {
            get
            {
                if (dpi == 0)
                {
                    IntPtr dc = GetDC(IntPtr.Zero);
                    try { dpi = GetDeviceCaps(dc, 90 /* LOGPIXELSY */); }
                    finally { ReleaseDC(IntPtr.Zero, dc); }
                    if (dpi <= 0) dpi = 96;
                }
                return dpi;
            }
        }

        public static int PtToPx(int pt) { return (int)Math.Round(pt * Dpi / 72.0); }
        public static int HeightToPt(int lfHeight) { return (int)Math.Round(Math.Abs(lfHeight) * 72.0 / Dpi); }

        public static NONCLIENTMETRICS GetMetrics()
        {
            var m = new NONCLIENTMETRICS();
            m.cbSize = Marshal.SizeOf(typeof(NONCLIENTMETRICS));
            if (!SpiMetrics(SPI_GETNONCLIENTMETRICS, (uint)m.cbSize, ref m, 0)) throw new Win32Exception();
            return m;
        }

        public static LOGFONT GetIconFont()
        {
            var lf = new LOGFONT();
            if (!SpiFont(SPI_GETICONTITLELOGFONT, (uint)Marshal.SizeOf(typeof(LOGFONT)), ref lf, 0)) throw new Win32Exception();
            return lf;
        }

        public static ICONMETRICS GetIconMetrics()
        {
            var im = new ICONMETRICS();
            im.cbSize = Marshal.SizeOf(typeof(ICONMETRICS));
            if (!SpiIcons(SPI_GETICONMETRICS, (uint)im.cbSize, ref im, 0)) throw new Win32Exception();
            return im;
        }

        /// <summary>Шрифт значков вместе с расстоянием между значками рабочего стола.</summary>
        static void SetIconMetrics(ICONMETRICS im)
        {
            im.cbSize = Marshal.SizeOf(typeof(ICONMETRICS));
            if (!SpiIcons(SPI_SETICONMETRICS, (uint)im.cbSize, ref im, SPIF_UPDATEINIFILE)) throw new Win32Exception();
        }

        /// <summary>
        /// Расстояние между значками под размер шрифта подписей. При 9 пт — стандарт Windows (75 x 75 при 96 dpi),
        /// крупнее — шире (длинные имена) и выше (две строки подписи), чтобы подписи не наезжали.
        /// </summary>
        public static void Spacing(int iconLfHeight, out int horz, out int vert)
        {
            int px = Math.Abs(iconLfHeight);
            if (px == 0) px = PtToPx(9);
            horz = Math.Max(Scale96(75), (int)Math.Round(Scale96(75) * px / (double)PtToPx(9)));
            vert = Scale96(75) + Math.Max(0, (int)Math.Round((px - PtToPx(9)) * 2.7)); // две строки подписи
        }

        static void SetMetrics(NONCLIENTMETRICS m)
        {
            m.cbSize = Marshal.SizeOf(typeof(NONCLIENTMETRICS));
            if (!SpiMetrics(SPI_SETNONCLIENTMETRICS, (uint)m.cbSize, ref m, SPIF_UPDATEINIFILE)) throw new Win32Exception();
        }

        /// <summary>
        /// Сообщает окнам, что шрифты поменялись. Не через SPIF_SENDCHANGE: тот ждёт каждое окно без
        /// ограничения и навсегда виснет на любом зависшем (например, приостановленные «Параметры»).
        /// Здесь зависшие окна пропускаются, на остальные — не больше 2 с, а всего ждём не дольше 15 с.
        /// </summary>
        static void Notify(bool metrics, bool icons)
        {
            var t = new System.Threading.Thread(delegate ()
            {
                IntPtr r;
                if (icons) SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, new IntPtr(SPI_SETICONTITLELOGFONT), "WindowMetrics", SMTO_ABORTIFHUNG, 2000, out r);
                if (metrics) SendMessageTimeout(HWND_BROADCAST, WM_SETTINGCHANGE, new IntPtr(SPI_SETNONCLIENTMETRICS), "WindowMetrics", SMTO_ABORTIFHUNG, 2000, out r);
            });
            t.IsBackground = true;
            t.Start();
            t.Join(15000);
        }

        /// <summary>
        /// Выполняет шаг не дольше ms. SystemParametersInfo для шрифтов сама перерисовывает все окна и может
        /// бесконечно ждать зависшее чужое окно — тогда не ждём: значения к этому времени уже записаны.
        /// </summary>
        static bool Step(string what, Action a, int ms, System.Text.StringBuilder log)
        {
            Exception err = null;
            var t = new System.Threading.Thread(delegate ()
            {
                try { a(); } catch (Exception ex) { err = ex; }
            });
            t.IsBackground = true;
            var sw = System.Diagnostics.Stopwatch.StartNew();
            t.Start();
            bool done = t.Join(ms);
            log.AppendLine(what + ": " + (done ? "ok" : "timeout") + " " + sw.ElapsedMilliseconds + " ms" + (err != null ? " " + err.Message : ""));
            if (err != null) throw err;
            return done;
        }

        static void SaveLog(System.Text.StringBuilder log)
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                File.WriteAllText(Path.Combine(DataDir, "log.txt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + Environment.NewLine + log);
            }
            catch { }
        }

        /// <summary>Записывает и рассылает. false — какое-то окно не ответило вовремя (не ждали его).</summary>
        static bool Write(ICONMETRICS? icons, NONCLIENTMETRICS? metrics)
        {
            var log = new System.Text.StringBuilder();
            bool ok = true;
            try
            {
                if (icons.HasValue) { var im = icons.Value; ok &= Step("icons", delegate { SetIconMetrics(im); }, 10000, log); }
                if (metrics.HasValue) { var m = metrics.Value; ok &= Step("metrics", delegate { SetMetrics(m); }, 15000, log); }
                ok &= Step("notify", delegate { Notify(metrics.HasValue, icons.HasValue); }, 16000, log);
            }
            finally { SaveLog(log); }
            return ok;
        }

        static LOGFONT Make(LOGFONT lf, FontChoice c, int px)
        {
            lf.lfHeight = -px;
            lf.lfWidth = 0;
            lf.lfWeight = c.Bold ? 700 : 400;
            lf.lfItalic = 0; lf.lfUnderline = 0; lf.lfStrikeOut = 0;
            lf.lfCharSet = 1; // DEFAULT_CHARSET — кириллица в любом шрифте
            lf.lfFaceName = c.Face;
            return lf;
        }

        static int Scale96(int v) { return (int)Math.Round(v * Dpi / 96.0); }

        /// <summary>Считает новые значения, ничего не записывая. При 9 пт Segoe UI даёт ровно стандарт Windows 10.</summary>
        public static void Compute(FontChoice c, ref NONCLIENTMETRICS m, ref LOGFONT icon)
        {
            int px = PtToPx(c.Pt);
            if (c.Captions)
            {
                m.lfCaptionFont = Make(m.lfCaptionFont, c, px);
                m.lfSmCaptionFont = Make(m.lfSmCaptionFont, c, px);
                int h = Math.Max(Scale96(22), (int)Math.Round(px * 1.85));
                m.iCaptionHeight = h; m.iCaptionWidth = h;
                m.iSmCaptionHeight = h; m.iSmCaptionWidth = h;
            }
            if (c.Menus)
            {
                m.lfMenuFont = Make(m.lfMenuFont, c, px);
                int h = Math.Max(Scale96(19), (int)Math.Round(px * 1.6));
                m.iMenuHeight = h; m.iMenuWidth = h;
            }
            if (c.Messages) m.lfMessageFont = Make(m.lfMessageFont, c, px);
            if (c.Status) m.lfStatusFont = Make(m.lfStatusFont, c, px);
            if (c.Icons) icon = Make(icon, c, px);
        }

        public static bool Apply(FontChoice c)
        {
            var m = GetMetrics();
            var im = GetIconMetrics();
            var icon = im.lfFont;
            Compute(c, ref m, ref icon);
            im.lfFont = icon;
            Spacing(icon.lfHeight, out im.iHorzSpacing, out im.iVertSpacing);
            return Write(c.Icons ? im : (ICONMETRICS?)null, c.AnyMetrics ? m : (NONCLIENTMETRICS?)null);
        }

        // ---------- Резервная копия «как было до программы» ----------

        public static string DataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KrupnyShrift"); }
        }
        static string NcmFile { get { return Path.Combine(DataDir, "backup_metrics.bin"); } }
        static string IconFile { get { return Path.Combine(DataDir, "backup_icon.bin"); } }
        static string DpiFile { get { return Path.Combine(DataDir, "backup_dpi.txt"); } }
        static string SpacingFile { get { return Path.Combine(DataDir, "backup_spacing.txt"); } }

        public static bool HasBackup { get { return File.Exists(NcmFile) && File.Exists(IconFile); } }

        /// <summary>Сохраняет текущие шрифты один раз — до первого изменения.</summary>
        public static void EnsureBackup()
        {
            if (HasBackup) return;
            Directory.CreateDirectory(DataDir);
            File.WriteAllBytes(NcmFile, ToBytes(GetMetrics()));
            File.WriteAllBytes(IconFile, ToBytes(GetIconFont()));
            File.WriteAllText(DpiFile, Dpi.ToString(CultureInfo.InvariantCulture));
            var im = GetIconMetrics();
            File.WriteAllText(SpacingFile, im.iHorzSpacing.ToString(CultureInfo.InvariantCulture) + " " + im.iVertSpacing.ToString(CultureInfo.InvariantCulture));
        }

        public static bool RestoreBackup()
        {
            var m = FromBytes<NONCLIENTMETRICS>(File.ReadAllBytes(NcmFile));
            var icon = FromBytes<LOGFONT>(File.ReadAllBytes(IconFile));
            int savedDpi = 0;
            if (File.Exists(DpiFile) && int.TryParse(File.ReadAllText(DpiFile).Trim(), out savedDpi) && savedDpi > 0 && savedDpi != Dpi)
            {
                // Масштаб экрана поменяли после сохранения — пересчитываем под текущий.
                double k = (double)Dpi / savedDpi;
                m.iCaptionHeight = Sc(m.iCaptionHeight, k); m.iCaptionWidth = Sc(m.iCaptionWidth, k);
                m.iSmCaptionHeight = Sc(m.iSmCaptionHeight, k); m.iSmCaptionWidth = Sc(m.iSmCaptionWidth, k);
                m.iMenuHeight = Sc(m.iMenuHeight, k); m.iMenuWidth = Sc(m.iMenuWidth, k);
                m.iScrollWidth = Sc(m.iScrollWidth, k); m.iScrollHeight = Sc(m.iScrollHeight, k);
                m.lfCaptionFont.lfHeight = Sc(m.lfCaptionFont.lfHeight, k);
                m.lfSmCaptionFont.lfHeight = Sc(m.lfSmCaptionFont.lfHeight, k);
                m.lfMenuFont.lfHeight = Sc(m.lfMenuFont.lfHeight, k);
                m.lfStatusFont.lfHeight = Sc(m.lfStatusFont.lfHeight, k);
                m.lfMessageFont.lfHeight = Sc(m.lfMessageFont.lfHeight, k);
                icon.lfHeight = Sc(icon.lfHeight, k);
            }
            var im = GetIconMetrics();
            im.lfFont = icon;
            // Резервные копии до 1.0.3 без расстояний — считаем их по шрифту.
            Spacing(icon.lfHeight, out im.iHorzSpacing, out im.iVertSpacing);
            if (File.Exists(SpacingFile))
            {
                string[] p = File.ReadAllText(SpacingFile).Trim().Split(' ');
                int h, v;
                if (p.Length == 2 && int.TryParse(p[0], out h) && int.TryParse(p[1], out v) && h > 0 && v > 0 && (savedDpi <= 0 || savedDpi == Dpi))
                { im.iHorzSpacing = h; im.iVertSpacing = v; }
            }
            return Write(im, m);
        }

        static int Sc(int v, double k) { return (int)Math.Round(v * k); }

        public static byte[] ToBytes(object s)
        {
            int n = Marshal.SizeOf(s);
            var buf = new byte[n];
            IntPtr p = Marshal.AllocHGlobal(n);
            try { Marshal.StructureToPtr(s, p, false); Marshal.Copy(p, buf, 0, n); }
            finally { Marshal.FreeHGlobal(p); }
            return buf;
        }

        public static T FromBytes<T>(byte[] buf) where T : struct
        {
            int n = Marshal.SizeOf(typeof(T));
            if (buf.Length != n) throw new InvalidDataException("Резервная копия повреждена.");
            IntPtr p = Marshal.AllocHGlobal(n);
            try { Marshal.Copy(buf, 0, p, n); return (T)Marshal.PtrToStructure(p, typeof(T)); }
            finally { Marshal.FreeHGlobal(p); }
        }
    }
}
