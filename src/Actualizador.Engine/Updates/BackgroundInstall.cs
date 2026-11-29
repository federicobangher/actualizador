// 2.0.51 (diagnóstico del usuario, 28/11/2026 21:58, Pc1): Logi Options+ 2.9 → 3.0 con su instalador oficial verificado.
//   21:57:44  logioptionsplus_installer.exe /quiet /analytics no  → terminó en 2,4 s con código 0, y el registro seguía en la 2.9
//             («el instalador terminó sin error, pero no cambió nada»);
//   21:57:59  la segunda pasada de «todo de una vez» lo volvió a ejecutar → código 32 (el primero seguía trabajando).
// El instalador de Logitech arranca la instalación y termina enseguida: la instalación sigue en segundo plano con otros procesos, fuera
// de la carpeta privada de la descarga (por eso no la esperaba ProcessRunner.WaitForFolderProcesses). Se comprobaba la versión antes de
// que terminara, y la segunda pasada chocaba con la primera.
using System;
using System.Collections.Generic;
using System.IO;
using Actualizador.Core;

namespace Actualizador.Updates
{
    public static class BackgroundInstall
    {
        /// <summary>Hasta cuánto se espera una instalación que sigue en segundo plano.</summary>
        public const int MaxWaitMs = 15 * 60 * 1000;
        /// <summary>Sin ningún proceso de instalación a la vista, cuánto más se le da al registro para cambiar de versión.</summary>
        public const int GraceMs = 60 * 1000;

        /// <summary>Sólo para las pruebas.</summary>
        internal static Func<List<ProcessEntry>> ProcessesForTests;
        internal static int PollMsForTests;
        internal static Func<long> ClockForTests;

        static readonly string[] InstallerWords = { "install", "setup", "updater" };

        /// <summary>Carpeta de Windows (los procesos de ahí, como TrustedInstaller.exe, no son del instalador). Las pruebas la cambian.</summary>
        internal static string WindowsDirForTests;

        /// <summary>
        /// Procesos que siguen instalando: los que se llaman igual que el instalador (cualquier carpeta) y los que arrancaron después que
        /// él con un nombre de instalador («…installer…», «…setup…», «…updater…»). No cuenta el programa en sí (su agente o su ventana).
        /// </summary>
        public static List<string> StillInstalling(string installerFile, DateTime startedUtc)
        {
            var list = new List<string>();
            string own = FileName(installerFile);
            List<ProcessEntry> procs;
            try { procs = ProcessesForTests != null ? ProcessesForTests() : ProcessList.Snapshot(true); }
            catch (Exception ex) { Log.Info("Procesos de instalación: " + ex.Message); return list; }
            int self = -1;
            try { using (var me = System.Diagnostics.Process.GetCurrentProcess()) self = me.Id; } catch { }
            foreach (var p in procs)
            {
                if (p == null || p.Pid <= 0 || p.Pid == self || string.IsNullOrEmpty(p.Name)) continue;
                bool sameName = own.Length > 0 && p.Name.Equals(own, StringComparison.OrdinalIgnoreCase);
                bool newInstaller = false;
                if (!sameName && p.Created.HasValue && p.Created.Value.ToUniversalTime() >= startedUtc.AddSeconds(-2) && !IsWindowsProcess(p.Path))
                {
                    string n = p.Name.ToLowerInvariant();
                    if (n.EndsWith(".exe", StringComparison.Ordinal) && n != "msiexec.exe")
                        foreach (string w in InstallerWords) if (n.Contains(w)) { newInstaller = true; break; }
                }
                if ((sameName || newInstaller) && !list.Contains(p.Name)) list.Add(p.Name);
            }
            return list;
        }

        /// <summary>El nombre del archivo, con separadores de Windows en cualquier sistema (las pruebas corren también en Linux).</summary>
        static string FileName(string path)
        {
            string s = path ?? "";
            int i = s.LastIndexOfAny(new[] { '\\', '/' });
            return i >= 0 ? s.Substring(i + 1) : s;
        }

        static bool IsWindowsProcess(string path)
        {
            if (string.IsNullOrEmpty(path)) return true;     // sin ruta no se sabe de quién es: no se lo espera
            string win = WindowsDirForTests;
            if (win == null) { try { win = SafePaths.Windows; } catch { win = ""; } }
            if (string.IsNullOrEmpty(win)) return false;
            return path.StartsWith(win.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Antes de ejecutar el instalador: si sigue trabajando uno anterior con el mismo nombre (una pasada anterior que siguió en segundo
        /// plano), se lo espera. Si se lanzaba encima, el de Logitech devolvía 32. Devuelve false si se canceló o no terminó a tiempo.
        /// </summary>
        public static bool WaitForPrevious(UpdateContext ctx, UpdateCandidate c, Action<UpdateCandidate> changed, string installerFile)
        {
            int poll = PollMsForTests > 0 ? PollMsForTests : 3000;
            long start = Now();
            bool announced = false;
            DateTime never = DateTime.MaxValue;
            while (true)
            {
                var busy = StillInstalling(installerFile, never);
                if (busy.Count == 0) return true;
                if (ctx != null && ctx.CancelRequested) return false;
                if (Now() - start > MaxWaitMs) { Log.Info(c.Name + ": la instalación anterior sigue corriendo después de " + MaxWaitMs / 60000 + " minutos"); return false; }
                if (!announced)
                {
                    announced = true;
                    Log.Info(c.Name + ": todavía está trabajando una instalación anterior (" + string.Join(", ", busy.ToArray()) + "); se espera a que termine antes de empezar…");
                    InstallerSupport.Progress(c, changed, "Esperando que termine una instalación anterior…");
                }
                Sleep(poll);
            }
        }

        /// <summary>
        /// Después de que el instalador terminó: espera mientras la versión registrada no llega a <paramref name="target"/> y quedan procesos
        /// de instalación (más <see cref="GraceMs"/> sin ninguno). Devuelve la versión registrada al final ("" si no se supo).
        /// </summary>
        public static string WaitForVersion(UpdateContext ctx, UpdateCandidate c, Action<UpdateCandidate> changed, string installerFile, DateTime startedUtc,
                                            string target, Func<string> versionNow)
        {
            int poll = PollMsForTests > 0 ? PollMsForTests : 3000;
            long start = Now();
            long idleSince = -1;
            bool announced = false;
            string now = versionNow();
            while (true)
            {
                if (VersionUtil.Parse(now) != null && !VersionUtil.IsNewer(target, now)) return now;     // llegó
                if (ctx != null && ctx.CancelRequested) return now;
                long t = Now();
                if (t - start > MaxWaitMs) { Log.Info(c.Name + ": la instalación en segundo plano no terminó en " + MaxWaitMs / 60000 + " minutos"); return now; }
                var busy = StillInstalling(installerFile, startedUtc);
                if (busy.Count > 0)
                {
                    idleSince = -1;
                    if (!announced)
                    {
                        announced = true;
                        Log.Info(c.Name + ": el instalador terminó, pero la instalación sigue en segundo plano (" + string.Join(", ", busy.ToArray()) + "); se espera a que termine…");
                        if (ctx != null) ctx.Report(c.Name + ": la instalación sigue en segundo plano; se espera a que termine…");
                        InstallerSupport.Progress(c, changed, "La instalación sigue en segundo plano; esperando que termine…");
                    }
                }
                else
                {
                    if (idleSince < 0) idleSince = t;
                    if (t - idleSince > GraceMs) return now;
                }
                Sleep(poll);
                now = versionNow();
            }
        }

        static long Now()
        {
            return ClockForTests != null ? ClockForTests() : Environment.TickCount & int.MaxValue;
        }

        static void Sleep(int ms)
        {
            if (PollMsForTests > 0 && ClockForTests != null) return;    // en las pruebas el reloj lo avanza la prueba
            System.Threading.Thread.Sleep(ms);
        }

        // ------------------------------------------------------------------ registro propio de algunos instaladores

        /// <summary>
        /// Instaladores que dejan su propio registro si se les pide (Logitech documenta «/log &lt;carpeta&gt;»). Devuelve los argumentos que
        /// hay que agregar ("" si no es uno conocido) y la carpeta donde lo deja.
        /// </summary>
        public static string LogArgs(string installerFile, string privateDir, out string logDir)
        {
            logDir = null;
            string name = FileName(installerFile);
            if (!name.Equals("logioptionsplus_installer.exe", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(privateDir)) return "";
            logDir = Path.Combine(privateDir, "registro-instalador");
            try { Directory.CreateDirectory(logDir); } catch { logDir = null; return ""; }
            return " /log " + ProcessRunner.QuoteArg(logDir);
        }

        /// <summary>Copia lo que dejó el instalador a la carpeta de registros («instalador-ID.log»): así entra en el diagnóstico.</summary>
        public static void KeepLog(string logDir, string id)
        {
            if (string.IsNullOrEmpty(logDir) || !Directory.Exists(logDir)) return;
            try
            {
                var sb = new System.Text.StringBuilder();
                var files = new List<string>(Directory.GetFiles(logDir, "*", SearchOption.AllDirectories));
                files.Sort(StringComparer.OrdinalIgnoreCase);
                foreach (string f in files)
                {
                    if ((File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0) continue;
                    string text = MsiLogAnalyzer.ReadTail(f, 512 * 1024);
                    if (text == null) continue;
                    sb.Append("===== ").Append(Path.GetFileName(f)).Append(" =====\r\n").Append(text).Append("\r\n");
                }
                if (sb.Length == 0) return;
                if (!SafePaths.EnsureDataDirectory(AppInfo.LogDirectory)) return;
                string name = Fmt.SafeFileName("instalador-" + (id ?? "") + ".log").Replace('/', '_').Replace('\\', '_');
                File.WriteAllText(Path.Combine(AppInfo.LogDirectory, name), sb.ToString(), new System.Text.UTF8Encoding(false));
                Log.Info("Registro del instalador guardado: " + name);
            }
            catch (Exception ex) { Log.Info("Registro del instalador: " + ex.Message); }
        }
    }
}
