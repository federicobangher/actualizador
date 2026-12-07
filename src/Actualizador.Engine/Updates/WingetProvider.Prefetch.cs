// 2.0.52 (usuario, 01/12/2026: «optimizá para que haga las instalaciones más rápido; en equipos con 40 actualizaciones pendientes
// tardó casi 2 horas»): mientras winget instala un programa, se bajan los instaladores de los siguientes.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Actualizador.Core;
using Actualizador.Inventory;

namespace Actualizador.Updates
{
    /// <summary>
    /// Descarga anticipada de los instaladores de winget. Antes cada programa se bajaba recién en su turno: con 40 actualizaciones,
    /// la tanda era descargar, instalar, descargar, instalar… y la red quedaba quieta mientras se instalaba (y el disco, mientras se
    /// bajaba). Ahora, mientras se instala uno, se bajan los siguientes (2 a la vez; 1 en modo liviano; como mucho
    /// <see cref="Lookahead"/> adelante, para no llenar el disco; 2.0.58: de a 4 —2 en modo liviano— y hasta 8 adelante —4—, mientras se
    /// instala de a uno) con «winget download» de la MISMA versión que se va a instalar.
    ///
    /// Cada archivo bajado se deja donde winget busca, antes de descargar, una descarga anterior del mismo instalador:
    /// %TEMP%\WinGet\&lt;Id&gt;.&lt;Versión&gt;\&lt;SHA-256&gt;. winget calcula el SHA-256 de ese archivo y lo compara con el de su catálogo; sólo
    /// lo usa si coincide (si no, lo borra y descarga como siempre). La verificación es la de winget, igual que con sus propias
    /// descargas: no se agrega ningún camino nuevo para ejecutar algo. Si la descarga anticipada falla o es de otro instalador (otra
    /// arquitectura o alcance), no pasa nada: winget lo baja en su turno, como antes. Al terminar la tanda se borra lo que no se usó.
    /// </summary>
    public sealed partial class WingetProvider
    {
        /// <summary>Descargas anticipadas activadas (las pruebas y el modo diagnóstico la pueden apagar).</summary>
        public static bool PrefetchEnabled = true;

        /// <summary>Cuántos programas adelante del que se instala se bajan, como mucho (2.0.57: más uno por cada instalación a la vez).</summary>
        public const int Lookahead = 3;

        /// <summary>2.0.58: descargas anticipadas a la vez: 4 (2 en modo liviano), se instale de a una o de a varias.</summary>
        public static int DownloadsAtOnce(bool light) { return light ? 2 : 4; }

        /// <summary>Sólo para las pruebas: reemplaza «winget download» (recibe los argumentos y la carpeta; devuelve el resultado).</summary>
        internal Func<string, string, ProcResult> DownloadForTests;

        /// <summary>Sólo para las pruebas: la carpeta temporal de winget (%TEMP%\WinGet).</summary>
        internal static string WingetTempForTests;

        /// <summary>Carpeta temporal de winget para la cuenta que lo ejecuta (la misma TEMP que hereda el proceso de winget).</summary>
        public static string WingetTempDir
        {
            get { return WingetTempForTests ?? Path.Combine(Path.GetTempPath(), "WinGet"); }
        }

        /// <summary>
        /// Dónde busca winget un instalador ya bajado: &lt;temp&gt;\&lt;Id&gt;.&lt;Versión&gt;\&lt;sha256&gt; (DownloadFlow.cpp, CheckForExistingInstaller:
        /// GetInstallerBaseDownloadPath + GetInstallerPreHashValidationFileName). null si el Id o la versión no sirven como nombre de carpeta.
        /// </summary>
        public static string ReusePath(string wingetTemp, string id, string manifestVersion, string sha256)
        {
            if (string.IsNullOrEmpty(wingetTemp) || !IsSafeId(id) || string.IsNullOrEmpty(manifestVersion) || string.IsNullOrEmpty(sha256)) return null;
            if (!Regex.IsMatch(sha256, "^[0-9a-fA-F]{64}$")) return null;
            if (!Regex.IsMatch(manifestVersion, @"^[\p{L}\p{N}._+\-]{1,64}$") || manifestVersion.Contains("..")) return null;
            return Path.Combine(wingetTemp, id + "." + manifestVersion, sha256.ToLowerInvariant());
        }

        /// <summary>
        /// ¿Se baja por adelantado? Sólo un paquete común del repositorio winget con la versión fijada: no la Store (no hay archivo), ni lo
        /// aprovisionado para todos los usuarios, ni Roblox, ni App Installer (winget mismo), ni una copia portable, ni lo que se reinstala.
        /// </summary>
        public static bool PrefetchEligible(UpdateCandidate c)
        {
            if (c == null || !CanInstallRow(c)) return false;
            var w = c.ProviderTag as WingetRow;
            if (w == null || w.IdTruncated || !IsSafeId(w.Id)) return false;
            if (w.Source.Length > 0 && !w.Source.Equals("winget", StringComparison.OrdinalIgnoreCase)) return false;
            if (w.MachineScope || w.PortableCopy || IsWingetItself(w.Id) || RobloxPlayer.Handles(w)) return false;
            return PinnedVersion(w) != null;
        }

        static bool CanInstallRow(UpdateCandidate c)
        {
            return c.Installable && (c.Status == UpdateStatus.Disponible || c.Status == UpdateStatus.Pendiente || c.Status == UpdateStatus.Fallida);
        }

        /// <summary>«winget download» de la versión fijada, en una carpeta propia; con la arquitectura y el alcance de lo instalado si se saben.</summary>
        internal string PrefetchArgs(WingetRow w, string version, string folder, string arch, string scope)
        {
            string args = DownloadArgs(w, version, folder);
            if (!string.IsNullOrEmpty(arch)) args += " --architecture " + ProcessRunner.QuoteArg(arch);
            if (scope == "user" || scope == "machine") args += " --scope " + scope;
            return args;
        }

        /// <summary>El archivo del instalador que dejó «winget download» en la carpeta (no el manifiesto .yaml), o null si no hay uno solo.</summary>
        public static string DownloadedInstaller(string folder)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return null;
                string found = null;
                foreach (string f in Directory.GetFiles(folder))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext == ".yaml" || ext == ".yml" || ext == ".json") continue;
                    if (found != null) return null;
                    found = f;
                }
                return found;
            }
            catch (Exception ex) { Log.Quiet("Descarga anticipada: carpeta", ex); return null; }
        }

        /// <summary>La versión del manifiesto que eligió winget («Encontrado X [Id] Versión 5.40.2731»), o null.</summary>
        public static string FoundVersion(string output, string id)
        {
            foreach (string raw in (output ?? "").Replace("\r\n", "\n").Split('\n'))
            {
                var m = FoundLine.Match(WingetTable.CleanLine(raw));
                if (m.Success && m.Groups["id"].Value.Equals(id ?? "", StringComparison.OrdinalIgnoreCase)) return m.Groups["v"].Value;
            }
            return null;
        }

        static readonly Regex DownloadingLine = new Regex(@"^\s*(?:Downloading|Descargando|Baixando)\s+https?://", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.Compiled);

        /// <summary>¿winget bajó el instalador en esta ejecución? (si usó uno ya bajado, no muestra «Descargando https://…»)</summary>
        public static bool DownloadedNow(string output) { return DownloadingLine.IsMatch(output ?? ""); }

        static string Sha256Of(string path)
        {
            using (var sha = SHA256.Create())
            using (var s = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16))
                return BitConverter.ToString(sha.ComputeHash(s)).Replace("-", "").ToLowerInvariant();
        }

        /// <summary>Una tanda de descargas anticipadas (una por <see cref="Install"/>).</summary>
        internal sealed class Prefetcher
        {
            enum State { Queued, Running, Ready, Failed, Skipped }

            sealed class Item
            {
                public UpdateCandidate Row;
                public WingetRow W;
                public string Version;
                public string Arch, Scope;
                public State State;
                public string Folder;
                public string Placed;      // dónde quedó para que winget lo use
                public string Why;
                public long Bytes;
            }

            readonly WingetProvider owner;
            readonly UpdateContext ctx;
            readonly List<Item> items = new List<Item>();
            readonly List<Thread> workers = new List<Thread>();
            readonly object gate = new object();
            readonly string root;
            int current = -1;          // 2.0.57: la más adelantada de la lista que ya empezó a instalarse
            int window = Lookahead;    // cuántas adelante de ésa se bajan
            volatile bool stopping;
            readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
            int used, ready;

            Prefetcher(WingetProvider owner, UpdateContext ctx, string root)
            {
                this.owner = owner;
                this.ctx = ctx;
                this.root = root;
            }

            /// <summary>Arranca las descargas para <paramref name="ordered"/> (en el orden en que se van a instalar), o null si no corresponde.</summary>
            public static Prefetcher Start(WingetProvider owner, UpdateContext ctx, List<UpdateCandidate> ordered, string native)
            {
                return Start(owner, ctx, ordered, native, 1);
            }

            /// <summary>
            /// 2.0.57: con <paramref name="installsAtOnce"/> instalaciones a la vez, se bajan de a 4 (2 en modo liviano) y más adelante
            /// (las que se van a necesitar enseguida).
            /// </summary>
            public static Prefetcher Start(WingetProvider owner, UpdateContext ctx, List<UpdateCandidate> ordered, string native, int installsAtOnce)
            {
                if (!PrefetchEnabled || ordered == null || ctx == null) return null;
                if (owner.RunForTests != null && owner.DownloadForTests == null) return null;              // pruebas de instalación: como siempre
                if (owner.DownloadForTests == null && VersionUtil.Compare(owner.version, "1.6") < 0) return null;   // «winget download» es de la 1.6
                var root = Path.Combine(Path.GetTempPath(), "Actualizador-anticipadas", Guid.NewGuid().ToString("N").Substring(0, 12));
                var p = new Prefetcher(owner, ctx, root);
                foreach (var c in ordered)
                {
                    var it = new Item { Row = c, W = c != null ? c.ProviderTag as WingetRow : null };
                    if (!PrefetchEligible(c)) it.State = State.Skipped;
                    else it.Version = PinnedVersion(it.W);
                    p.items.Add(it);
                }
                int eligible = p.items.FindAll(delegate(Item i) { return i.State == State.Queued; }).Count;
                if (eligible < 2) return null;   // con uno solo no hay nada que adelantar
                // 2.0.58: siempre de a 4 (2 en modo liviano) y hasta 8 adelante (4): mientras se instala uno, ya se están bajando los
                // que siguen, y cuando les toca, su instalador está listo.
                int n = DownloadsAtOnce(Performance.Light);
                p.window = Math.Max(Lookahead, 2 * n) + Math.Max(0, installsAtOnce - 1);
                Log.Info("winget: descarga anticipada de " + eligible + " instaladores (" + n + " a la vez, hasta " + p.window + " adelante)");
                for (int i = 0; i < n; i++)
                {
                    var t = new Thread(p.Work);
                    t.IsBackground = true;
                    t.Priority = ThreadPriority.BelowNormal;
                    t.Name = "winget-anticipada-" + i;
                    p.workers.Add(t);
                    t.Start();
                }
                return p;
            }

            int IndexOf(UpdateCandidate c)
            {
                for (int i = 0; i < items.Count; i++) if (ReferenceEquals(items[i].Row, c)) return i;
                return -1;
            }

            /// <summary>
            /// Le toca instalarse a <paramref name="c"/>: si su descarga no empezó, ya no se hace (winget lo baja en su turno). 2.0.57: sólo
            /// ésa; con varias a la vez, las anteriores que esperan su turno (Windows Installer, de a una) se siguen bajando.
            /// </summary>
            public void Reached(UpdateCandidate c)
            {
                lock (gate)
                {
                    int i = IndexOf(c);
                    if (i < 0) return;
                    if (i > current) current = i;
                    if (items[i].State == State.Queued) items[i].State = State.Skipped;
                    Monitor.PulseAll(gate);
                }
            }

            /// <summary>
            /// Justo antes de que winget instale <paramref name="c"/>: si su descarga anticipada está en curso, se la espera (es la misma
            /// descarga que haría winget; bajarlo dos veces sería más lento). true si quedó lista para que winget la use.
            /// </summary>
            public bool WaitFor(UpdateCandidate c, Action<UpdateCandidate> changed)
            {
                Item it;
                bool running;
                lock (gate)
                {
                    int i = IndexOf(c);
                    if (i < 0) return false;
                    it = items[i];
                    if (it.State == State.Queued) { it.State = State.Skipped; return false; }
                    running = it.State == State.Running;
                }
                if (running) InstallerSupport.Progress(c, changed, "Terminando de descargar…");
                lock (gate)
                {
                    while (it.State == State.Running && !stopping && !ctx.CancelRequested) Monitor.Wait(gate, 500);
                    if (it.State != State.Ready) return false;
                }
                Log.Info(c.Name + ": su instalador ya se bajó por adelantado (" + Fmt.Bytes(it.Bytes) + "); winget lo verifica y lo usa");
                return true;
            }

            /// <summary>winget terminó con <paramref name="c"/>: se anota si usó la descarga anticipada (para el registro).</summary>
            public void Finished(UpdateCandidate c, string wingetOutput)
            {
                lock (gate)
                {
                    int i = IndexOf(c);
                    if (i < 0 || items[i].State != State.Ready) return;
                    if (!DownloadedNow(wingetOutput)) { used++; Log.Info(c.Name + ": winget usó la descarga anticipada"); }
                    else Log.Info(c.Name + ": winget volvió a bajar el instalador (la descarga anticipada era de otro instalador del paquete)");
                }
            }

            void Work()
            {
                ProcessRunner.LowPriorityForThisThread = true;
                while (true)
                {
                    Item it = null;
                    lock (gate)
                    {
                        while (it == null)
                        {
                            if (stopping || ctx.CancelRequested) return;
                            bool pending = false;
                            for (int k = 0; k < items.Count; k++)
                            {
                                if (items[k].State != State.Queued) continue;
                                pending = true;
                                if (k > current + window) break;
                                it = items[k];
                                it.State = State.Running;
                                break;
                            }
                            if (it == null)
                            {
                                if (!pending) return;
                                Monitor.Wait(gate, 1000);
                            }
                        }
                    }
                    Fetch(it);
                    lock (gate)
                    {
                        if (it.State == State.Running) it.State = it.Placed != null ? State.Ready : State.Failed;
                        if (it.State == State.Ready) ready++;
                        Monitor.PulseAll(gate);
                    }
                }
            }

            void Fetch(Item it)
            {
                var sw = System.Diagnostics.Stopwatch.StartNew();
                try
                {
                    var prog = FindProgram(ctx.Programs, it.W.Name, it.W.Version);
                    string native = ctx.Os != null ? ctx.Os.NativeArchitecture : "";
                    if (owner.Modern && prog != null) it.Arch = ProgramRules.WingetArchitecture(ProgramRules.DetectArchitecture(prog, native, BrowserProvider.PeArch), native);
                    it.Scope = it.W.Scope == "user" || it.W.Scope == "machine" ? it.W.Scope
                             : prog == null ? "" : (prog.Scope ?? "").StartsWith("Usuario", StringComparison.OrdinalIgnoreCase) ? "user" : "machine";
                    it.Folder = Path.Combine(root, Guid.NewGuid().ToString("N").Substring(0, 8));
                    Directory.CreateDirectory(it.Folder);
                    ProcResult r = Download(it, it.Scope);
                    // El manifiesto no declara el alcance: sin «--scope» elige el que elegiría winget al actualizar.
                    if (r.Started && !r.TimedOut && !r.Aborted && it.Scope.Length > 0 && IsNotApplicable(unchecked((uint)r.ExitCode)) && !stopping)
                    {
                        Clean(it.Folder);
                        Directory.CreateDirectory(it.Folder);
                        r = Download(it, "");
                    }
                    if (!r.Started || r.TimedOut || r.Aborted || !r.Ok) { it.Why = r.Aborted ? "se detuvo" : r.Describe(); return; }
                    string file = DownloadedInstaller(it.Folder);
                    if (file == null) { it.Why = "no se encontró el archivo bajado"; return; }
                    string version = FoundVersion(r.Out, it.W.Id) ?? it.Version;
                    string sha = Sha256Of(file);
                    string target = ReusePath(WingetTempDir, it.W.Id, version, sha);
                    if (target == null) { it.Why = "la versión no sirve como nombre de carpeta (" + version + ")"; return; }
                    // La tanda ya terminó (o se canceló): no se deja nada en la carpeta de winget.
                    lock (gate) { if (stopping || ctx.CancelRequested) { it.Why = "la tanda ya terminó"; return; } }
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    if (File.Exists(target)) File.Delete(target);
                    File.Move(file, target);
                    it.Bytes = new FileInfo(target).Length;
                    it.Placed = target;
                    Log.Info("Descarga anticipada: " + it.W.Name + " " + version + " (" + Fmt.Bytes(it.Bytes) + ") en " + Fmt.Elapsed(sw.Elapsed));
                }
                catch (Exception ex) { it.Why = ex.Message; }
                finally
                {
                    if (it.Folder != null) Clean(it.Folder);
                    if (it.Placed == null && it.Why != null) Log.Info("Descarga anticipada de " + it.W.Name + ": no se pudo (" + it.Why + "); winget la baja en su turno");
                }
            }

            ProcResult Download(Item it, string scope)
            {
                string args = owner.PrefetchArgs(it.W, it.Version, it.Folder, it.Arch, scope);
                if (owner.DownloadForTests != null) { Log.Info("winget " + args); return owner.DownloadForTests(args, it.Folder) ?? new ProcResult(); }
                return owner.RunWinget(args, 45 * 60 * 1000, null, delegate(string line) { return stopping || ctx.CancelRequested ? "se canceló la tanda" : null; });
            }

            static void Clean(string folder)
            {
                try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
                catch (Exception ex) { Log.Quiet("Descarga anticipada: borrar carpeta", ex); }
            }

            /// <summary>Fin de la tanda: se cortan las descargas que siguen y se borra lo bajado que winget no usó.</summary>
            public void Stop()
            {
                lock (gate) { stopping = true; Monitor.PulseAll(gate); }
                foreach (var t in workers) { try { t.Join(15000); } catch { } }
                foreach (var it in items)
                {
                    if (it.Placed == null) continue;
                    try
                    {
                        if (File.Exists(it.Placed)) File.Delete(it.Placed);
                        string dir = Path.GetDirectoryName(it.Placed);
                        if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir);
                    }
                    catch (Exception ex) { Log.Quiet("Descarga anticipada: borrar lo que no se usó", ex); }
                }
                Clean(root);
                try
                {
                    string parent = Path.GetDirectoryName(root);
                    if (Directory.Exists(parent) && Directory.GetFileSystemEntries(parent).Length == 0) Directory.Delete(parent);
                }
                catch (Exception qx) { Log.Quiet("Descarga anticipada: carpeta", qx); }
                Log.Info("winget: descargas anticipadas: " + ready + " listas, " + used + " usadas por winget (" + Fmt.Elapsed(clock.Elapsed) + ")");
            }

            /// <summary>Para las pruebas: cuántas quedaron listas.</summary>
            internal int Ready { get { lock (gate) return ready; } }
            internal int Used { get { lock (gate) return used; } }
        }
    }
}
