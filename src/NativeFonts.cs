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
        const uint SPIF_UPDATEINIFILE = 0x01, SPIF_SENDCHANGE = 0x02;

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        static extern bool SpiMetrics(uint action, uint param, ref NONCLIENTMETRICS v, uint flags);
        [DllImport("user32.dll", EntryPoint = "SystemParametersInfoW", SetLastError = true)]
        static extern bool SpiFont(uint action, uint param, ref LOGFONT v, uint flags);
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

        static void SetMetrics(NONCLIENTMETRICS m)
        {
            m.cbSize = Marshal.SizeOf(typeof(NONCLIENTMETRICS));
            if (!SpiMetrics(SPI_SETNONCLIENTMETRICS, (uint)m.cbSize, ref m, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE)) throw new Win32Exception();
        }

        static void SetIconFont(LOGFONT lf)
        {
            if (!SpiFont(SPI_SETICONTITLELOGFONT, (uint)Marshal.SizeOf(typeof(LOGFONT)), ref lf, SPIF_UPDATEINIFILE | SPIF_SENDCHANGE)) throw new Win32Exception();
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

        public static void Apply(FontChoice c)
        {
            var m = GetMetrics();
            var icon = GetIconFont();
            Compute(c, ref m, ref icon);
            if (c.AnyMetrics) SetMetrics(m);
            if (c.Icons) SetIconFont(icon);
        }

        // ---------- Резервная копия «как было до программы» ----------

        public static string DataDir
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "KrupnyShrift"); }
        }
        static string NcmFile { get { return Path.Combine(DataDir, "backup_metrics.bin"); } }
        static string IconFile { get { return Path.Combine(DataDir, "backup_icon.bin"); } }
        static string DpiFile { get { return Path.Combine(DataDir, "backup_dpi.txt"); } }

        public static bool HasBackup { get { return File.Exists(NcmFile) && File.Exists(IconFile); } }

        /// <summary>Сохраняет текущие шрифты один раз — до первого изменения.</summary>
        public static void EnsureBackup()
        {
            if (HasBackup) return;
            Directory.CreateDirectory(DataDir);
            File.WriteAllBytes(NcmFile, ToBytes(GetMetrics()));
            File.WriteAllBytes(IconFile, ToBytes(GetIconFont()));
            File.WriteAllText(DpiFile, Dpi.ToString(CultureInfo.InvariantCulture));
        }

        public static void RestoreBackup()
        {
            var m = FromBytes<NONCLIENTMETRICS>(File.ReadAllBytes(NcmFile));
            var icon = FromBytes<LOGFONT>(File.ReadAllBytes(IconFile));
            int savedDpi;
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
            SetMetrics(m);
            SetIconFont(icon);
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
