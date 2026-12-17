// 2.0.64: por qué se cerró Actualizador. Pedido del usuario (17/12/2026): «fijate por qué después de un rato de uso el programa se
// cierra solo». Hasta ahora el registro sólo anotaba cuándo se abría: un cierre del usuario, uno de Windows, una actualización propia y
// un proceso que se cayó se veían iguales (el registro simplemente se cortaba). Ahora cada ventana abierta deja una marca; al cerrarse
// bien la borra. Si al abrir hay una marca de una ventana que ya no existe, esa sesión terminó sin cerrarse: se anota qué estaba
// haciendo y lo que Windows registró de Actualizador desde entonces (errores de la aplicación, de .NET, cuelgues y apagados).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Actualizador.Core
{
    public static class SessionWatch
    {
        public const string FolderName = "sesiones";

        /// <summary>Una sesión anterior que terminó sin cerrarse.</summary>
        public sealed class Ended
        {
            public int Pid;
            public string Version = "";
            public DateTime StartedUtc;
            /// <summary>Lo último que se anotó que estaba haciendo (vacío si nada).</summary>
            public string Doing = "";
            public DateTime? DoingUtc;
            /// <summary>Si el programa llegó a anotar el error que lo cerró.</summary>
            public string Crash = "";
        }

        static readonly object Gate = new object();
        static string ownFile;
        static int ownPid;
        static string ownVersion = "";
        static DateTime ownStartUtc;
        static string doing = "";
        static DateTime? doingUtc;
        static string crash = "";
        static DateTime lastWrite = DateTime.MinValue;
        static bool pendingWrite;

        /// <summary>
        /// Al abrir: devuelve las sesiones anteriores que terminaron sin cerrarse (y borra sus marcas) y deja la marca de esta.
        /// <paramref name="processStartUtc"/> dice si un proceso sigue vivo: null si no existe (o no es Actualizador); su hora de inicio
        /// (UTC) si existe; <see cref="DateTime.MinValue"/> si existe y no se puede saber cuándo empezó. Nunca falla.
        /// </summary>
        public static List<Ended> Begin(string dataDir, string version, int pid, DateTime startedUtc, Func<int, DateTime?> processStartUtc)
        {
            var ended = new List<Ended>();
            try
            {
                if (string.IsNullOrEmpty(dataDir)) return ended;
                string dir = Path.Combine(dataDir, FolderName);
                Directory.CreateDirectory(dir);
                foreach (string f in Directory.GetFiles(dir, "*.json"))
                {
                    var e = Read(f);
                    if (e == null) { TryDelete(f); continue; }
                    if (e.Pid != pid && StillOpen(e, processStartUtc)) continue;      // otra ventana abierta ahora mismo
                    ended.Add(e);
                    TryDelete(f);
                }
                ended.Sort(delegate(Ended a, Ended b) { return a.StartedUtc.CompareTo(b.StartedUtc); });
                lock (Gate)
                {
                    ownFile = Path.Combine(dir, pid.ToString(CultureInfo.InvariantCulture) + ".json");
                    ownPid = pid;
                    ownVersion = version ?? "";
                    ownStartUtc = startedUtc;
                    doing = "abriendo";
                    doingUtc = startedUtc;
                    crash = "";
                    WriteLocked(true);
                }
            }
            catch (Exception ex) { Log.Quiet("Sesiones", ex); }
            return ended;
        }

        static bool StillOpen(Ended e, Func<int, DateTime?> processStartUtc)
        {
            if (processStartUtc == null) return false;
            DateTime? started;
            try { started = processStartUtc(e.Pid); } catch { return false; }
            if (!started.HasValue) return false;
            if (started.Value == DateTime.MinValue) return true;
            // El mismo número de proceso puede ser otro programa (o otra ventana) más tarde: tiene que haber empezado a la misma hora.
            return Math.Abs((started.Value - e.StartedUtc).TotalSeconds) < 10;
        }

        /// <summary>
        /// Anota qué está haciendo (se ve si se cierra sin querer). Como mucho una escritura por segundo; la última siempre queda (la
        /// escribe la anotación siguiente o <see cref="Flush"/>).
        /// </summary>
        public static void Note(string what)
        {
            lock (Gate)
            {
                if (ownFile == null) return;
                doing = Fmt.Truncate((what ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim(), 200);
                doingUtc = DateTime.UtcNow;
                WriteLocked(false);
            }
        }

        /// <summary>Escribe lo anotado que haya quedado pendiente.</summary>
        public static void Flush()
        {
            lock (Gate) { if (ownFile != null && pendingWrite) WriteLocked(true); }
        }

        /// <summary>Un error que va a cerrar el programa: queda en la marca para contarlo al abrir.</summary>
        public static void NoteCrash(Exception ex)
        {
            lock (Gate)
            {
                if (ownFile == null) return;
                crash = ex == null ? "error desconocido" : Fmt.Truncate(ex.GetType().Name + ": " + ex.Message, 300);
                WriteLocked(true);
            }
        }

        /// <summary>Se cerró bien: se borra la marca.</summary>
        public static void End()
        {
            lock (Gate)
            {
                if (ownFile == null) return;
                TryDelete(ownFile);
                ownFile = null;
            }
        }

        /// <summary>¿Esta sesión tiene su marca? (sólo para las pruebas y el registro)</summary>
        public static bool Active { get { lock (Gate) return ownFile != null; } }

        static void WriteLocked(bool force)
        {
            if (!force && (DateTime.UtcNow - lastWrite).TotalMilliseconds < 1000) { pendingWrite = true; return; }
            try
            {
                var d = new Dictionary<string, object>();
                d["pid"] = ownPid;
                d["version"] = ownVersion;
                d["inicio"] = ownStartUtc.ToString("o", CultureInfo.InvariantCulture);
                d["haciendo"] = doing ?? "";
                d["desde"] = doingUtc.HasValue ? doingUtc.Value.ToString("o", CultureInfo.InvariantCulture) : "";
                d["error"] = crash ?? "";
                // Sin pasar por disco a la fuerza (AtomicFile): se escribe seguido y en equipos viejos eso pesa. Una marca cortada se descarta.
                File.WriteAllText(ownFile, Json.Serialize(d, false), new UTF8Encoding(false));
                lastWrite = DateTime.UtcNow;
                pendingWrite = false;
            }
            catch (Exception ex) { Log.Quiet("Sesiones", ex); }
        }

        static Ended Read(string file)
        {
            try
            {
                var o = Json.Parse(File.ReadAllText(file));
                int pid;
                if (!int.TryParse(Json.Str(o, "pid") ?? "", NumberStyles.Integer, CultureInfo.InvariantCulture, out pid) || pid <= 0) return null;
                DateTime started;
                if (!DateTime.TryParse(Json.Str(o, "inicio") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out started)) return null;
                var e = new Ended();
                e.Pid = pid;
                e.Version = Json.Str(o, "version") ?? "";
                e.StartedUtc = started.ToUniversalTime();
                e.Doing = Json.Str(o, "haciendo") ?? "";
                DateTime at;
                if (DateTime.TryParse(Json.Str(o, "desde") ?? "", CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out at)) e.DoingUtc = at.ToUniversalTime();
                e.Crash = Json.Str(o, "error") ?? "";
                return e;
            }
            catch { return null; }
        }

        static void TryDelete(string f) { try { File.Delete(f); } catch { } }

        /// <summary>Lo que se anota (y se muestra) de una sesión que terminó sin cerrarse.</summary>
        public static string Describe(Ended e, string currentVersion)
        {
            var sb = new StringBuilder();
            sb.Append("La vez anterior Actualizador ").Append(e.Version.Length > 0 ? e.Version + " " : "").Append("(abierto el ")
              .Append(e.StartedUtc.ToLocalTime().ToString("dd/MM 'a las' HH:mm", CultureInfo.InvariantCulture)).Append(") se cerró sin que lo cerraras");
            if (e.Crash.Length > 0) sb.Append(", por un error: ").Append(e.Crash);
            if (e.Doing.Length > 0 && e.Doing != "abriendo")
            {
                sb.Append(". Lo último que estaba haciendo: «").Append(e.Doing).Append("»");
                if (e.DoingUtc.HasValue) sb.Append(" (").Append(e.DoingUtc.Value.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)).Append(")");
            }
            if (e.Crash.Length == 0 && e.Version.Length > 0 && currentVersion != null && !e.Version.Equals(currentVersion, StringComparison.OrdinalIgnoreCase))
                sb.Append(". Después se instaló la ").Append(currentVersion).Append(": pudo cerrarla esa instalación");
            sb.Append('.');
            return sb.ToString();
        }

        // ------------------------------------------------------------------ Lo que registró Windows

        /// <summary>Consulta del registro «Application»: errores, cuelgues y errores de .NET desde <paramref name="sinceUtc"/>.</summary>
        public static string ApplicationQuery(DateTime sinceUtc)
        {
            return "*[System[(Provider[@Name='Application Error'] or Provider[@Name='.NET Runtime'] or Provider[@Name='Application Hang'] or " +
                   "Provider[@Name='Windows Error Reporting']) and TimeCreated[@SystemTime>='" + Iso(sinceUtc) + "']]]";
        }

        /// <summary>Consulta del registro «System»: apagados inesperados (6008, 41) y apagados o reinicios pedidos (1074).</summary>
        public static string SystemQuery(DateTime sinceUtc)
        {
            return "*[System[(EventID=6008 or EventID=41 or EventID=1074) and TimeCreated[@SystemTime>='" + Iso(sinceUtc) + "']]]";
        }

        static string Iso(DateTime utc)
        {
            return utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);
        }

        static readonly Regex EventRx = new Regex(@"<Event[\s>].*?</Event>", RegexOptions.Singleline | RegexOptions.CultureInvariant);
        static readonly Regex ProviderRx = new Regex(@"<Provider\s+Name=['""]([^'""]*)['""]", RegexOptions.CultureInvariant);
        static readonly Regex IdRx = new Regex(@"<EventID(?:\s[^>]*)?>(\d+)</EventID>", RegexOptions.CultureInvariant);
        static readonly Regex TimeRx = new Regex(@"<TimeCreated\s+SystemTime=['""]([^'""]+)['""]", RegexOptions.CultureInvariant);
        static readonly Regex DataRx = new Regex(@"<Data(?:\s[^>]*)?>(.*?)</Data>|<Data(?:\s[^>]*)?/>", RegexOptions.Singleline | RegexOptions.CultureInvariant);

        /// <summary>
        /// De la salida XML de wevtutil, los eventos que hablan de <paramref name="exeName"/> (o todos si <paramref name="all"/>), en una línea
        /// cada uno: hora local, origen, número y los datos del evento (para .NET, la excepción con su pila, acotada).
        /// </summary>
        public static List<string> ParseEvents(string xml, string exeName, bool all)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(xml)) return list;
            foreach (Match m in EventRx.Matches(xml))
            {
                string ev = m.Value;
                var data = new List<string>();
                foreach (Match d in DataRx.Matches(ev))
                {
                    string v = WebUtility.HtmlDecode(d.Groups[1].Value ?? "").Trim();
                    if (v.Length > 0) data.Add(Regex.Replace(v, @"\s+", " "));
                }
                string joined = string.Join(" | ", data.ToArray());
                if (!all && (string.IsNullOrEmpty(exeName) || joined.IndexOf(exeName, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                string provider = ProviderRx.Match(ev).Groups[1].Value;
                string id = IdRx.Match(ev).Groups[1].Value;
                string when = "";
                DateTime t;
                if (DateTime.TryParse(TimeRx.Match(ev).Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out t))
                    when = t.ToLocalTime().ToString("dd/MM HH:mm:ss", CultureInfo.InvariantCulture) + " ";
                list.Add(when + provider + " " + id + (joined.Length > 0 ? ": " + Fmt.Truncate(joined, 1500) : ""));
            }
            return list;
        }

        /// <summary>
        /// Lo que Windows registró desde <paramref name="sinceUtc"/>: errores de Actualizador.exe y apagados. Sólo en Windows; corre wevtutil
        /// (del sistema, por ruta completa) con un tope de 20 s por registro. Nunca falla: si no se puede, lo dice.
        /// </summary>
        public static List<string> ReadWindowsEvents(DateTime sinceUtc, string exeName)
        {
            var list = new List<string>();
            if (Environment.OSVersion.Platform != PlatformID.Win32NT) return list;
            string wevtutil = Path.Combine(SafePaths.System32, "wevtutil.exe");
            if (!File.Exists(wevtutil)) { list.Add("(no está wevtutil.exe: no se pudo leer el registro de eventos de Windows)"); return list; }
            foreach (var q in new[] { new[] { "Application", ApplicationQuery(sinceUtc), "0" }, new[] { "System", SystemQuery(sinceUtc), "1" } })
            {
                try
                {
                    var r = ProcessRunner.Run(wevtutil, "qe " + q[0] + " /q:\"" + q[1] + "\" /f:xml /c:40 /rd:true", 20000, Encoding.UTF8);
                    if (!r.Started || r.TimedOut) { list.Add("(no se pudo leer el registro " + q[0] + " de Windows: " + (r.StartError ?? "tardó demasiado") + ")"); continue; }
                    list.AddRange(ParseEvents(r.Out, exeName, q[2] == "1"));
                }
                catch (Exception ex) { list.Add("(registro " + q[0] + " de Windows: " + ex.Message + ")"); }
            }
            return list;
        }
    }
}
