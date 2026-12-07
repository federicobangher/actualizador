// 2.0.57 (usuario, 07/12/2026: «¿podés hacer que la descarga y la instalación sean de a 4 a la vez? como para acelerar el proceso»).
using System;
using System.Collections.Generic;
using System.Threading;
using Actualizador.Core;
using Actualizador.Inventory;

namespace Actualizador.Updates
{
    /// <summary>
    /// Cómo puede correr una instalación de winget junto a las demás.
    /// <list type="bullet">
    /// <item><b>Libre</b>: instaladores propios (Inno Setup, NSIS, EXE): corren junto a cualquier otra.</item>
    /// <item><b>WindowsInstaller</b>: MSI y lo que los usa por dentro (paquetes de Microsoft, «Package Cache», InstallShield), la
    /// Microsoft Store y lo que no se sabe: Windows Installer hace una sola instalación por vez (con dos juntas, una termina con
    /// 1618), así que van de a una, pero al mismo tiempo que las libres.</item>
    /// <item><b>Sola</b>: winget mismo (App Installer: al actualizarse deja a winget sin poder usarse un momento), lo aprovisionado
    /// para todos los usuarios (tarea programada como SYSTEM), Roblox y los instaladores que se completan en su ventana: van al
    /// final, de a una y sin nada más corriendo.</item>
    /// </list>
    /// </summary>
    public enum InstallLane { Libre, WindowsInstaller, Sola }

    public sealed partial class WingetProvider
    {
        /// <summary>Instalaciones a la vez, como mucho (sólo con ACTUALIZADOR_INSTALACIONES_A_LA_VEZ; ver <see cref="InstallsAtOnce"/>).</summary>
        public const int InstallsAtOnceNormal = 4;

        /// <summary>En modo liviano (4 procesadores o menos, o menos de 6 GB): menos, para que el equipo se pueda seguir usando.</summary>
        public const int InstallsAtOnceLight = 2;

        /// <summary>Sólo para las pruebas: cuántas a la vez (0: lo de siempre; con <see cref="RunForTests"/> es de a una).</summary>
        internal int InstallsAtOnceForTests;

        /// <summary>El turno de Windows Installer: lo tiene la instalación MSI en curso, o el reintento de una que chocó con otra (1618).</summary>
        readonly object windowsInstallerTurn = new object();

        /// <summary>
        /// De a cuántas se instala. 2.0.58 (usuario, 07/12/2026: «no funciona bien el tema de instalar varios a la vez, da error… o podés
        /// hacer que descargue de a 4 y que sólo instale de a 1»): de a UNA, como hasta la 2.0.56. Lo que acelera es bajar de a 4 por
        /// adelantado (<see cref="DownloadsAtOnce"/>): cuando le toca a cada programa, su instalador ya está bajado. Instalar varios
        /// juntos queda sólo para probar, con la variable de entorno ACTUALIZADOR_INSTALACIONES_A_LA_VEZ (2 a 4).
        /// </summary>
        internal int InstallsAtOnce(bool interactive)
        {
            if (InstallsAtOnceForTests > 0) return InstallsAtOnceForTests;
            if (RunForTests != null || interactive) return 1;
            return ForcedInstallsAtOnce(SafeEnv("ACTUALIZADOR_INSTALACIONES_A_LA_VEZ"));
        }

        /// <summary>La variable de entorno, sólo de 1 a <see cref="InstallsAtOnceNormal"/>; cualquier otra cosa: de a una.</summary>
        public static int ForcedInstallsAtOnce(string value)
        {
            int n;
            if (!int.TryParse((value ?? "").Trim(), out n) || n < 1) return 1;
            return Math.Min(n, InstallsAtOnceNormal);
        }

        static string SafeEnv(string name)
        {
            try { return Environment.GetEnvironmentVariable(name); } catch { return null; }
        }

        /// <summary>¿Usa Windows Installer? En la duda, sí (va de a uno: más lento, nunca choca).</summary>
        public static bool UsesWindowsInstaller(InstalledProgram prog, WingetRow w)
        {
            if (w != null && (w.Id ?? "").StartsWith("Microsoft.", StringComparison.OrdinalIgnoreCase)) return true;   // Visual C++, .NET, SDK…: MSI adentro
            if (prog == null) return true;
            var tech = ProgramRules.Technology(prog);
            if (tech == InstallTech.Msi || tech == InstallTech.Desconocida) return true;
            string un = ProgramRules.Uninstaller(prog) ?? "";
            // Paquetes WiX Burn («Package Cache») e InstallShield: un .exe que instala MSI por dentro.
            return un.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0 || un.IndexOf("Package Cache", StringComparison.OrdinalIgnoreCase) >= 0 ||
                   un.IndexOf("InstallShield", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>El carril de una fila (ver <see cref="InstallLane"/>).</summary>
        public static InstallLane LaneOf(UpdateCandidate c, InstalledProgram prog)
        {
            var w = c != null ? c.ProviderTag as WingetRow : null;
            if (w == null || w.IdTruncated || !IsSafeId(w.Id)) return InstallLane.Libre;          // no se ejecuta nada: termina enseguida
            if (IsWingetItself(w.Id) || w.MachineScope || RobloxPlayer.Handles(w) || InstallerRules.WindowOnly(w.Name, w.Id) != null) return InstallLane.Sola;
            if (w.Source.Equals("msstore", StringComparison.OrdinalIgnoreCase)) return InstallLane.WindowsInstaller;
            return UsesWindowsInstaller(prog, w) ? InstallLane.WindowsInstaller : InstallLane.Libre;
        }

        /// <summary>
        /// Qué tiene que terminar antes de empezar cada una: el programa antes que su complemento («LibreOffice» antes que
        /// «LibreOffice.HelpPack», como en <see cref="InstallOrder"/>) y dos filas del mismo paquete, de a una.
        /// </summary>
        public static List<int>[] Prerequisites(List<UpdateCandidate> ordered)
        {
            var ids = new List<string>();
            foreach (var c in ordered) { var w = c != null ? c.ProviderTag as WingetRow : null; ids.Add(w != null ? w.Id ?? "" : ""); }
            var pre = new List<int>[ordered.Count];
            for (int i = 0; i < ordered.Count; i++)
            {
                pre[i] = new List<int>();
                if (ids[i].Length == 0) continue;
                for (int j = 0; j < i; j++)
                    if (ids[j].Length > 0 && (ids[i].Equals(ids[j], StringComparison.OrdinalIgnoreCase) ||
                                              ids[i].StartsWith(ids[j] + ".", StringComparison.OrdinalIgnoreCase))) pre[i].Add(j);
            }
            return pre;
        }

        /// <summary>
        /// El reparto (sin hilos: se prueba solo). Toma siempre la primera de la lista que puede empezar: sus requisitos terminaron, no
        /// pasa el máximo y, si usa Windows Installer, no hay otra de ésas en curso. Las «solas» (y lo que depende de ellas) quedan para
        /// el final, en su orden.
        /// </summary>
        public sealed class InstallPlan
        {
            readonly InstallLane[] lanes;
            readonly List<int>[] pre;
            readonly bool[] started, done;
            readonly int max;
            int running;
            bool windowsInstallerBusy;

            public InstallPlan(IList<InstallLane> lanes, List<int>[] prerequisites, int max)
            {
                this.lanes = new InstallLane[lanes.Count];
                for (int i = 0; i < lanes.Count; i++) this.lanes[i] = lanes[i];
                pre = prerequisites;
                this.max = Math.Max(1, max);
                started = new bool[lanes.Count];
                done = new bool[lanes.Count];
                // Lo que depende de una «sola» también va al final (después de ella).
                for (int i = 0; i < this.lanes.Length; i++)
                    foreach (int j in pre[i]) if (this.lanes[j] == InstallLane.Sola) this.lanes[i] = InstallLane.Sola;
            }

            public InstallLane LaneAt(int i) { return lanes[i]; }
            public int Running { get { return running; } }

            /// <summary>Las que van al final, de a una, en el orden de la lista.</summary>
            public List<int> Deferred
            {
                get { var l = new List<int>(); for (int i = 0; i < lanes.Length; i++) if (lanes[i] == InstallLane.Sola) l.Add(i); return l; }
            }

            /// <summary>¿Queda alguna de las que van juntas sin empezar?</summary>
            public bool AnyLeft
            {
                get { for (int i = 0; i < lanes.Length; i++) if (lanes[i] != InstallLane.Sola && !started[i]) return true; return false; }
            }

            public bool TryTake(out int index)
            {
                index = -1;
                if (running >= max) return false;
                for (int i = 0; i < lanes.Length; i++)
                {
                    if (started[i] || lanes[i] == InstallLane.Sola) continue;
                    if (lanes[i] == InstallLane.WindowsInstaller && windowsInstallerBusy) continue;
                    bool ready = true;
                    foreach (int j in pre[i]) if (!done[j]) { ready = false; break; }
                    if (!ready) continue;
                    started[i] = true;
                    running++;
                    if (lanes[i] == InstallLane.WindowsInstaller) windowsInstallerBusy = true;
                    index = i;
                    return true;
                }
                return false;
            }

            public void Done(int index)
            {
                if (index < 0 || done[index]) return;
                done[index] = true;
                running--;
                if (lanes[index] == InstallLane.WindowsInstaller) windowsInstallerBusy = false;
            }
        }

        void InstallInParallel(UpdateContext ctx, List<UpdateCandidate> ordered, int lanes, Prefetcher prefetch, string native, bool interactiveAsked,
                               Action<UpdateCandidate> changed)
        {
            var laneOf = new List<InstallLane>();
            int libres = 0, msi = 0, solas = 0;
            foreach (var c in ordered)
            {
                var w = c != null ? c.ProviderTag as WingetRow : null;
                bool store = w != null && w.Source.Equals("msstore", StringComparison.OrdinalIgnoreCase);
                var prog = w == null || store || w.PortableCopy ? null : FindProgram(ctx.Programs, w.Name, w.Version);
                var lane = LaneOf(c, prog);
                laneOf.Add(lane);
            }
            var plan = new InstallPlan(laneOf, Prerequisites(ordered), lanes);
            for (int i = 0; i < ordered.Count; i++)
            {
                var l = plan.LaneAt(i);
                if (l == InstallLane.Libre) libres++; else if (l == InstallLane.WindowsInstaller) msi++; else solas++;
                Log.Info("winget: " + (ordered[i] != null ? ordered[i].Name : "?") + " → " + (l == InstallLane.Libre ? "junto a las demás" : l == InstallLane.WindowsInstaller ? "Windows Installer (de a una)" : "sola, al final"));
            }
            Log.Info("winget: se instalan de a " + lanes + " a la vez: " + libres + " junto a las demás, " + msi + " de Windows Installer (de a una) y " + solas + " solas al final");
            if (libres + msi > 1) ctx.Report("Se instalan de a " + lanes + " a la vez (las de Windows Installer, de a una)…");

            var gate = new object();
            var workers = new List<Thread>();
            for (int k = 0; k < lanes; k++)
            {
                var t = new Thread(delegate()
                {
                    // Lo que una instalación cambia de Interactive (la ventana de su instalador) queda en su hilo.
                    interactiveHere.Value = interactiveAsked;
                    try
                    {
                        while (true)
                        {
                            int i;
                            lock (gate)
                            {
                                while (!plan.TryTake(out i))
                                {
                                    if (!plan.AnyLeft) return;
                                    Monitor.Wait(gate, 500);
                                }
                            }
                            var c = ordered[i];
                            try
                            {
                                if (plan.LaneAt(i) == InstallLane.WindowsInstaller) { lock (windowsInstallerTurn) InstallOne(ctx, c, prefetch, native, interactiveAsked, changed); }
                                else InstallOne(ctx, c, prefetch, native, interactiveAsked, changed);
                            }
                            catch (Exception ex)
                            {
                                Log.Error("winget: instalación de " + (c != null ? c.Name : "?"), ex);
                                if (c != null && (c.Status == UpdateStatus.Instalando || c.Status == UpdateStatus.Pendiente))
                                {
                                    c.Status = UpdateStatus.Fallida;
                                    c.Result = ex.Message;
                                    try { changed(c); } catch { }
                                }
                            }
                            finally
                            {
                                lock (gate) { plan.Done(i); Monitor.PulseAll(gate); }
                            }
                        }
                    }
                    finally { interactiveHere.Value = null; }
                });
                t.IsBackground = true;
                t.Name = "winget-instalacion-" + k;
                workers.Add(t);
                t.Start();
            }
            foreach (var t in workers) t.Join();

            // Las que van solas, al final y de a una (App Installer, la última de todas: InstallOrder la deja al final).
            foreach (int i in plan.Deferred) InstallOne(ctx, ordered[i], prefetch, native, interactiveAsked, changed);
        }
    }
}
