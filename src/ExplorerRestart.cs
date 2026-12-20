using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace KrupnyShrift
{
    /// <summary>
    /// Перезапуск Проводника. Открытые окна папок не пересчитывают высоту строк под новый шрифт —
    /// подписи наезжают друг на друга, пока окно не откроют заново. Через Restart Manager, как
    /// это делают установщики: Проводник сам снова открывает папки, которые были открыты.
    /// </summary>
    public static class ExplorerRestart
    {
        [StructLayout(LayoutKind.Sequential)]
        struct RM_UNIQUE_PROCESS { public int dwProcessId; public long ProcessStartTime; }

        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmStartSession(out uint handle, int flags, StringBuilder key);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        static extern int RmRegisterResources(uint handle, uint nFiles, string[] files, uint nApps, RM_UNIQUE_PROCESS[] apps, uint nServices, string[] services);
        [DllImport("rstrtmgr.dll")]
        static extern int RmShutdown(uint handle, int flags, IntPtr callback);
        [DllImport("rstrtmgr.dll")]
        static extern int RmRestart(uint handle, int flags, IntPtr callback);
        [DllImport("rstrtmgr.dll")]
        static extern int RmEndSession(uint handle);

        const int RmForceShutdown = 1;

        public static void Run()
        {
            string exe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
            uint h;
            var key = new StringBuilder(64);
            if (RmStartSession(out h, 0, key) == 0)
            {
                try
                {
                    if (RmRegisterResources(h, 1, new[] { exe }, 0, null, 0, null) == 0 &&
                        RmShutdown(h, RmForceShutdown, IntPtr.Zero) == 0)
                    {
                        RmRestart(h, 0, IntPtr.Zero);
                        for (int i = 0; i < 20; i++)
                        {
                            if (Process.GetProcessesByName("explorer").Length > 0) return;
                            System.Threading.Thread.Sleep(250);
                        }
                    }
                }
                finally { RmEndSession(h); }
            }
            // Запасной путь: Проводник не запустился (или Restart Manager не сработал).
            foreach (var p in Process.GetProcessesByName("explorer"))
                try { p.Kill(); p.WaitForExit(5000); } catch { }
            Process.Start(exe);
        }
    }
}
