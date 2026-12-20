using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace KrupnyShrift
{
    /// <summary>Самообновление через GitHub Releases: сверка с releases/latest, скачивание ZIP, замена файлов, перезапуск.</summary>
    public static class Updater
    {
        public const string Repo = "OlegChe77/krupny-shrift";
        const string ExeName = "KrupnyShrift.exe";

        public class Info
        {
            public Version Version;
            public string Tag;
            public string ZipUrl;
        }

        public static Version ParseVersion(string s)
        {
            Match m = Regex.Match(s ?? "", @"(\d+)(?:\.(\d+))?(?:\.(\d+))?");
            if (!m.Success) return null;
            return new Version(int.Parse(m.Groups[1].Value),
                m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : 0,
                m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 0);
        }

        public static Version Current { get { return ParseVersion(AppInfo.Version); } }

        /// <summary>Возвращает сведения о новой версии или null, если обновляться не нужно.</summary>
        public static Info Check()
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
            var req = (HttpWebRequest)WebRequest.Create("https://api.github.com/repos/" + Repo + "/releases/latest");
            req.UserAgent = "KrupnyShrift-Updater";
            req.Accept = "application/vnd.github+json";
            req.Timeout = 15000;
            string json;
            using (var resp = req.GetResponse())
            using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                json = sr.ReadToEnd();

            string tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"").Groups[1].Value;
            Version v = ParseVersion(tag);
            if (v == null || v <= Current) return null;
            Match zip = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+\\.zip)\"");
            if (!zip.Success) return null;
            var info = new Info();
            info.Version = v; info.Tag = tag; info.ZipUrl = zip.Groups[1].Value;
            return info;
        }

        static string AppDir { get { return Path.GetDirectoryName(Application.ExecutablePath); } }
        static string UpdateDir { get { return Path.Combine(AppDir, "update"); } }
        static string OldExe { get { return Application.ExecutablePath + ".old"; } }

        /// <summary>
        /// Скачивает и распаковывает обновление в папку update рядом с программой (не во временную папку:
        /// запуск .exe из %TEMP% антивирусы считают признаком вируса). Возвращает путь к новой программе.
        /// </summary>
        public static string Download(Info info)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            string tmp = UpdateDir;
            if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Directory.CreateDirectory(tmp);
            string zip = Path.Combine(tmp, "update.zip");
            using (var wc = new WebClient())
            {
                wc.Headers.Add("User-Agent", "KrupnyShrift-Updater");
                wc.DownloadFile(info.ZipUrl, zip);
            }
            string dir = Path.Combine(tmp, "files");
            ZipFile.ExtractToDirectory(zip, dir);
            string[] found = Directory.GetFiles(dir, ExeName, SearchOption.AllDirectories);
            if (found.Length == 0) throw new Exception("в архиве обновления нет программы");
            return found[0];
        }

        /// <summary>
        /// Ставит обновление сама (без запуска второй копии и без перезаписи чужого процесса):
        /// переименовывает свой .exe в .old (Windows это разрешает и для запущенного файла),
        /// кладёт на его место новые файлы и запускает новую версию. Вызывающий после этого закрывает программу.
        /// </summary>
        public static void Install(string newExe)
        {
            string self = Application.ExecutablePath;
            string old = OldExe;
            if (File.Exists(old)) File.Delete(old);
            File.Move(self, old);
            try
            {
                CopyDir(Path.GetDirectoryName(newExe), AppDir, self);
            }
            catch (Exception)
            {
                if (!File.Exists(self)) File.Move(old, self);
                throw;
            }
            var psi = new ProcessStartInfo(self);
            psi.UseShellExecute = false;
            psi.WorkingDirectory = AppDir;
            Process.Start(psi);
        }

        /// <summary>При запуске: убирает старый .exe и скачанный архив после обновления.</summary>
        public static void CleanupAsync()
        {
            if (!File.Exists(OldExe) && !Directory.Exists(UpdateDir)) return;
            var t = new Thread(delegate ()
            {
                for (int i = 0; i < 30; i++) // старая копия может ещё закрываться
                {
                    try
                    {
                        if (File.Exists(OldExe)) File.Delete(OldExe);
                        if (Directory.Exists(UpdateDir)) Directory.Delete(UpdateDir, true);
                        return;
                    }
                    catch (Exception) { Thread.Sleep(1000); }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        /// <summary>
        /// Старая схема версии 1.0: она запускает новую версию из временной папки с /apply-update.
        /// Оставлено, чтобы 1.0 могла обновиться; сами новые версии так больше не делают.
        /// </summary>
        public static void ApplyUpdate(string oldExe, string pid)
        {
            try
            {
                try { Process.GetProcessById(int.Parse(pid)).WaitForExit(30000); }
                catch (Exception) { }

                string srcDir = Path.GetDirectoryName(Application.ExecutablePath);
                string dstDir = Path.GetDirectoryName(oldExe);
                if (string.Equals(Path.GetFullPath(srcDir).TrimEnd('\\'), Path.GetFullPath(dstDir).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                    return;
                CopyDir(srcDir, dstDir, oldExe);
                Process.Start(oldExe);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось установить обновление:\n" + ex.Message +
                    "\n\nСкачайте новую версию вручную со страницы программы на GitHub.",
                    "Крупный шрифт", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        static void CopyDir(string src, string dst, string oldExe)
        {
            Directory.CreateDirectory(dst);
            foreach (string f in Directory.GetFiles(src))
            {
                string name = Path.GetFileName(f);
                if (name.StartsWith("backup", StringComparison.OrdinalIgnoreCase)) continue; // данные пользователя
                if (name.EndsWith(".old", StringComparison.OrdinalIgnoreCase)) continue;
                string target = string.Equals(name, ExeName, StringComparison.OrdinalIgnoreCase)
                    ? oldExe : Path.Combine(dst, name);
                for (int i = 0; ; i++)
                {
                    try { File.Copy(f, target, true); break; }
                    catch (IOException) { if (i >= 20) throw; Thread.Sleep(500); }
                    catch (UnauthorizedAccessException) { if (i >= 20) throw; Thread.Sleep(500); }
                }
            }
            foreach (string d in Directory.GetDirectories(src))
                if (!string.Equals(Path.GetFileName(d), "update", StringComparison.OrdinalIgnoreCase))
                    CopyDir(d, Path.Combine(dst, Path.GetFileName(d)), oldExe);
        }
    }
}
