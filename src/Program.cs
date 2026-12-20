using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace KrupnyShrift
{
    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args.Length >= 3 && args[0] == "/apply-update")
            {
                Updater.ApplyUpdate(args[1], args[2]);
                return;
            }

            if (args.Length >= 1 && args[0] == "/update")
            {
                // Обновиться без окна (для проверки схемы обновления).
                Updater.Info info = Updater.Check();
                if (info != null) Updater.Install(Updater.Download(info));
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            if (args.Length >= 2 && args[0] == "/selftest")
            {
                SelfTest(args[1]);
                return;
            }
            Updater.CleanupAsync();
            Application.Run(new MainForm());
        }

        static string Describe(string name, LOGFONT f)
        {
            return name + ": " + f.lfFaceName + " h=" + f.lfHeight + " (" + NativeFonts.HeightToPt(f.lfHeight) + "pt) w=" + f.lfWeight + " cs=" + f.lfCharSet;
        }

        /// <summary>Проверка без изменения системы: читает шрифты, считает стандарт, рисует окно в PNG.</summary>
        static void SelfTest(string outDir)
        {
            Directory.CreateDirectory(outDir);
            var sb = new StringBuilder();
            sb.AppendLine("version=" + AppInfo.Version + " parsed=" + Updater.Current);
            sb.AppendLine("dpi=" + NativeFonts.Dpi);
            sb.AppendLine("sizeof NCM=" + System.Runtime.InteropServices.Marshal.SizeOf(typeof(NONCLIENTMETRICS)) +
                          " LOGFONT=" + System.Runtime.InteropServices.Marshal.SizeOf(typeof(LOGFONT)));
            var m = NativeFonts.GetMetrics();
            var icon = NativeFonts.GetIconFont();
            sb.AppendLine("captionH=" + m.iCaptionHeight + " captionW=" + m.iCaptionWidth + " smH=" + m.iSmCaptionHeight +
                          " menuH=" + m.iMenuHeight + " menuW=" + m.iMenuWidth + " scroll=" + m.iScrollWidth);
            sb.AppendLine(Describe("caption", m.lfCaptionFont));
            sb.AppendLine(Describe("smcaption", m.lfSmCaptionFont));
            sb.AppendLine(Describe("menu", m.lfMenuFont));
            sb.AppendLine(Describe("status", m.lfStatusFont));
            sb.AppendLine(Describe("message", m.lfMessageFont));
            sb.AppendLine(Describe("icon", icon));

            byte[] b1 = NativeFonts.ToBytes(m);
            byte[] b2 = NativeFonts.ToBytes(NativeFonts.FromBytes<NONCLIENTMETRICS>(b1));
            sb.AppendLine("roundtrip=" + (Convert.ToBase64String(b1) == Convert.ToBase64String(b2)));

            var std = m; var stdIcon = icon;
            NativeFonts.Compute(FontChoice.WindowsDefault(), ref std, ref stdIcon);
            sb.AppendLine("standard: captionH=" + std.iCaptionHeight + " menuH=" + std.iMenuHeight + " " + Describe("icon", stdIcon));

            var big = m; var bigIcon = icon;
            var c = new FontChoice(); c.Pt = 16; c.Face = "Verdana"; c.Bold = true;
            NativeFonts.Compute(c, ref big, ref bigIcon);
            var im = NativeFonts.GetIconMetrics();
            int sh, sv, bh, bv;
            NativeFonts.Spacing(stdIcon.lfHeight, out sh, out sv);
            NativeFonts.Spacing(NativeFonts.PtToPx(16), out bh, out bv);
            sb.AppendLine("spacing now=" + im.iHorzSpacing + "x" + im.iVertSpacing + " wrap=" + im.iTitleWrap +
                          " standard=" + sh + "x" + sv + " 16pt=" + bh + "x" + bv);
            sb.AppendLine("16pt: captionH=" + big.iCaptionHeight + " menuH=" + big.iMenuHeight + " " + Describe("menu", big.lfMenuFont));

            sb.AppendLine("parse v1.2=" + Updater.ParseVersion("v1.2") + " 1.10>1.9=" + (Updater.ParseVersion("1.10") > Updater.ParseVersion("1.9")));

            using (var form = new MainForm())
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(-5000, -5000);
                form.ShowInTaskbar = false;
                form.Show();
                Application.DoEvents();
                using (Bitmap bmp = form.RenderAll()) bmp.Save(Path.Combine(outDir, "form.png"), ImageFormat.Png);
                sb.AppendLine("form client=" + form.ClientSize);
                form.Close();
            }
            File.WriteAllText(Path.Combine(outDir, "report.txt"), sb.ToString(), Encoding.UTF8);
        }
    }
}
