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

        /// <summary>Скачивает и распаковывает обновление. Возвращает путь к новой программе.</summary>
        public static string Download(Info info)
        {
            ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;
            string tmp = Path.Combine(Path.GetTempPath(), "KrupnyShrift_update_" + DateTime.Now.Ticks);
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

        /// <summary>Запускает новую версию, которая заменит старую, и закрывает эту.</summary>
        public static void StartInstall(string newExe)
        {
            string oldExe = Application.ExecutablePath;
            var psi = new ProcessStartInfo(newExe, "/apply-update \"" + oldExe + "\" " + Process.GetCurrentProcess().Id);
            psi.UseShellExecute = false;
            Process.Start(psi);
        }

        /// <summary>Выполняется уже новой версией (из временной папки): ждёт закрытия старой, копирует файлы, запускает.</summary>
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
                CopyDir(d, Path.Combine(dst, Path.GetFileName(d)), oldExe);
        }
    }
}
