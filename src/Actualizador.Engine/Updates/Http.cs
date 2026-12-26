using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>
    /// Falla de red ya explicada en castellano, con el servidor involucrado. Antes el mensaje era
    /// «sin conexión a Internet (no se resolvió el nombre)» aunque winget estuviera descargando en
    /// ese mismo momento: no decía qué servidor ni si el DNS no respondió o respondió que no existe.
    /// </summary>
    public sealed class HttpFailureException : Exception
    {
        /// <summary>Código HTTP de la respuesta; 0 si no hubo respuesta.</summary>
        public readonly int StatusCode;
        public readonly WebExceptionStatus Status;
        /// <summary>¿Vale la pena reintentar? (cortes y demoras sí; DNS, 404 y TLS no)</summary>
        public readonly bool Retryable;

        public HttpFailureException(string message, Exception inner, int statusCode, WebExceptionStatus status, bool retryable)
            : base(message, inner)
        {
            StatusCode = statusCode;
            Status = status;
            Retryable = retryable;
        }
    }

    /// <summary>
    /// 2.0.47 (relevamiento de los registros del 06/11 al 26/11/2026): go.acdsystems.com no respondió en NINGUNA de 57 búsquedas, y
    /// stellarium.org y pawnio.eu varias veces. Cada vez eran 12 s, 2 s de pausa y 12 s más del reintento: la etapa de páginas oficiales
    /// tardaba ~30 s (60 s una vez) por un solo servidor. Los que no respondieron se recuerdan 7 días (hosts_sin_respuesta.txt en la
    /// carpeta de datos): se consultan una sola vez, con 5 s de espera, y en cuanto responden se olvidan.
    /// </summary>
    public static class UnresponsiveHosts
    {
        public const int Days = 7;
        public const int QuickTimeoutMs = 5000;
        /// <summary>
        /// 2.0.52 (usuario, 01/12/2026: «varias veces no me detectó AIMP y sí hay actualizaciones»): con UNA búsqueda en que un servidor
        /// no contestó a tiempo (un corte, la red ocupada con la primera búsqueda del día) quedaba 7 días consultándose una sola vez y con
        /// 5 s: un servidor lejano (aimp.ru, en Rusia) fallaba así una y otra vez. Ahora la espera corta se usa recién cuando no respondió
        /// en búsquedas de <see cref="QuickAfterDays"/> días distintos (go.acdsystems.com no respondía nunca: sigue igual desde el 2.º día).
        /// </summary>
        public const int QuickAfterDays = 2;
        const int MaxHosts = 200;
        /// <summary>Sólo para las pruebas: otro archivo.</summary>
        internal static string PathForTests;
        sealed class Entry { public DateTime Last; public int Strikes; }
        static Dictionary<string, Entry> hosts;
        static readonly object Gate = new object();
        /// <summary>2.0.52: fuentes oficiales del catálogo de fabricantes: nunca se consultan con la espera corta.</summary>
        static readonly HashSet<string> Protected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        static string FilePath { get { return PathForTests ?? System.IO.Path.Combine(AppInfo.DataDirectory, "hosts_sin_respuesta.txt"); } }

        static Dictionary<string, Entry> Load()
        {
            if (hosts != null) return hosts;
            hosts = new Dictionary<string, Entry>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string f = FilePath;
                if (System.IO.File.Exists(f))
                    foreach (string line in System.IO.File.ReadAllLines(f))
                    {
                        // «servidor fecha» (2.0.47) o «servidor fecha días» (2.0.52). Lo de antes cuenta como un día.
                        string[] p = line.Trim().Split(' ');
                        DateTime d;
                        int strikes = 1;
                        if ((p.Length == 2 || p.Length == 3) && p[0].Length > 0 && p[0].Length <= 253 && p[0].IndexOfAny(new[] { '/', '\\', ':' }) < 0 &&
                            DateTime.TryParseExact(p[1], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out d) &&
                            (p.Length == 2 || (int.TryParse(p[2], NumberStyles.None, CultureInfo.InvariantCulture, out strikes) && strikes >= 1 && strikes <= 999)) &&
                            DateTime.UtcNow - d < TimeSpan.FromDays(Days) && hosts.Count < MaxHosts)
                            hosts[p[0]] = new Entry { Last = d, Strikes = strikes };
                    }
            }
            catch (Exception ex) { Log.Info("Servidores que no respondieron: no se pudo leer (" + ex.Message + ")"); }
            return hosts;
        }

        static void Save()
        {
            try
            {
                var sb = new StringBuilder();
                foreach (var kv in hosts)
                    sb.Append(kv.Key).Append(' ').Append(kv.Value.Last.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).Append(' ')
                      .Append(kv.Value.Strikes.ToString(CultureInfo.InvariantCulture)).Append("\r\n");
                AtomicFile.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Info("Servidores que no respondieron: no se pudo guardar (" + ex.Message + ")"); }
        }

        /// <summary>Sólo nombres de servidores de internet: no esta máquina ni direcciones IP (servidores de prueba, la red local).</summary>
        static bool Applies(string host)
        {
            IPAddress ip;
            return !string.IsNullOrEmpty(host) && !host.Equals("localhost", StringComparison.OrdinalIgnoreCase) && !IPAddress.TryParse(host.Trim('[', ']'), out ip);
        }

        /// <summary>¿Se anotó que no respondió (en los últimos <see cref="Days"/> días)?</summary>
        public static bool IsKnown(string host)
        {
            if (!Applies(host)) return false;
            lock (Gate) return Load().ContainsKey(host);
        }

        /// <summary>
        /// 2.0.52: ¿se consulta una sola vez y con la espera corta? Sólo si no respondió en búsquedas de <see cref="QuickAfterDays"/> días
        /// distintos y no es la fuente oficial de un fabricante (<see cref="Protect"/>).
        /// </summary>
        public static bool IsQuick(string host)
        {
            if (!Applies(host)) return false;
            lock (Gate)
            {
                if (Protected.Contains(host)) return false;
                Entry e;
                return Load().TryGetValue(host, out e) && e.Strikes >= QuickAfterDays;
            }
        }

        /// <summary>2.0.52: la fuente oficial de un fabricante (aimp.ru): siempre con la espera completa y su reintento.</summary>
        public static void Protect(string host)
        {
            if (!Applies(host)) return;
            lock (Gate) Protected.Add(host);
        }

        /// <summary>Días distintos en que no respondió (0 si no está anotado). Para las pruebas y el registro.</summary>
        public static int Strikes(string host)
        {
            if (!Applies(host)) return 0;
            lock (Gate) { Entry e; return Load().TryGetValue(host, out e) ? e.Strikes : 0; }
        }

        public static void Mark(string host)
        {
            if (!Applies(host)) return;
            int strikes;
            lock (Gate)
            {
                var h = Load();
                Entry e;
                if (h.TryGetValue(host, out e) && e.Last.Date == DateTime.UtcNow.Date) return;     // un día cuenta una vez
                if (e == null && h.Count >= MaxHosts) return;
                if (e == null) { e = new Entry(); h[host] = e; }
                e.Strikes++;
                e.Last = DateTime.UtcNow.Date;
                strikes = e.Strikes;
                Save();
            }
            Log.Info(host + " no respondió" + (strikes >= QuickAfterDays && !IsProtected(host)
                ? " (en " + strikes + " días distintos): en las próximas búsquedas se consulta una sola vez, con " + QuickTimeoutMs / 1000 + " s de espera"
                : ": se anota; se sigue consultando con la espera completa"));
        }

        static bool IsProtected(string host) { lock (Gate) return Protected.Contains(host); }

        /// <summary>
        /// 2.0.73 (diagnóstico del usuario, 26/12/2026 15:29): www.millenniumit.com tardaba ~10 s y cortaba la conexión, dos veces; en la
        /// misma búsqueda se volvía a leer (reintento de las páginas) y en la vuelta 2 de «todo de una vez», otra vez: 44 s de 50 s de
        /// búsqueda por un solo servidor, en cada vuelta. Un servidor que en este rato no respondió dos veces seguidas (o cortó después de
        /// esperar) se consulta, durante <see cref="RecentWindow"/>, una sola vez y con la espera corta. Sólo en memoria: no cuenta como
        /// «un día sin responder» (eso sigue con <see cref="Mark"/>). Nunca para la fuente oficial de un fabricante.
        /// </summary>
        public static readonly TimeSpan RecentWindow = TimeSpan.FromMinutes(30);
        static readonly Dictionary<string, DateTime> Recent = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        public static void MarkRecent(string host)
        {
            if (!Applies(host)) return;
            bool first;
            lock (Gate) { first = !Recent.ContainsKey(host); Recent[host] = DateTime.UtcNow; }
            if (first && !IsProtected(host))
                Log.Info(host + " no respondió dos veces seguidas: durante " + (int)RecentWindow.TotalMinutes + " min se consulta una sola vez, con " + QuickTimeoutMs / 1000 + " s de espera");
        }

        /// <summary>2.0.73: ¿no respondió hace un rato (en esta misma ejecución)?</summary>
        public static bool IsRecent(string host)
        {
            if (!Applies(host)) return false;
            lock (Gate)
            {
                if (Protected.Contains(host)) return false;
                DateTime d;
                return Recent.TryGetValue(host, out d) && DateTime.UtcNow - d < RecentWindow;
            }
        }

        public static void Clear(string host)
        {
            if (!Applies(host)) return;
            lock (Gate)
            {
                Recent.Remove(host);
                if (!Load().Remove(host)) return;
                Save();
            }
            Log.Info(host + " volvió a responder");
        }

        internal static void ResetForTests() { lock (Gate) { hosts = null; Protected.Clear(); Recent.Clear(); } }
    }

    /// <summary>
    /// 2.0.50 (diagnóstico del usuario, 28/11/2026 21:21: «GitHub limitó las consultas (admite 60 por hora sin cuenta)», UltiMaker Cura sin
    /// comparar y 7-Zip sin su SHA-256). GitHub admite 60 consultas por hora sin cuenta por dirección IP, compartidas por todos los equipos
    /// de la misma red; ese día hubo 8 búsquedas en hora y media en dos equipos. Las consultas de versiones (releases/latest y la lista de
    /// versiones) se guardan: dentro de los 30 minutos se usa lo guardado sin consultar, y si GitHub responde que se pasó el límite se usa
    /// lo guardado de hasta 3 días (se anota en el registro). Lo que sirve para VERIFICAR una descarga (releases/tags/…, de donde sale el
    /// SHA-256 de 7-Zip) y el catálogo de winget no se guardan nunca: eso siempre se consulta en el momento.
    /// </summary>
    public static class GitHubApiCache
    {
        public static readonly TimeSpan Fresh = TimeSpan.FromMinutes(30);
        public static readonly TimeSpan StaleOnLimit = TimeSpan.FromDays(3);
        const int MaxBody = 2 * 1024 * 1024;
        /// <summary>Sólo para las pruebas: otra carpeta.</summary>
        internal static string DirForTests;
        /// <summary>Sólo para las pruebas: la hora.</summary>
        internal static Func<DateTime> NowForTests;
        static DateTime Now { get { return NowForTests != null ? NowForTests() : DateTime.UtcNow; } }

        /// <summary>¿Esta dirección se puede guardar? Sólo versiones publicadas en api.github.com/repos/…/releases(/latest).</summary>
        public static bool Applies(string url)
        {
            Uri u;
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out u) || !GitHubRules.IsApi(u)) return false;
            string p = u.AbsolutePath.ToLowerInvariant();
            if (!p.StartsWith("/repos/", StringComparison.Ordinal) || p.Contains("/contents/") || p.Contains("/releases/tags/")) return false;
            return p.EndsWith("/releases/latest", StringComparison.Ordinal) || p.EndsWith("/releases", StringComparison.Ordinal);
        }

        /// <summary>
        /// Dónde se guardan. Elevado: una carpeta que sólo pueden escribir SYSTEM y Administradores (las respuestas dicen de dónde bajar
        /// instaladores: un proceso sin elevar de la cuenta no tiene que poder cambiarlas); si no se puede asegurar, no se guarda nada.
        /// Sin elevar, la carpeta de datos del equipo.
        /// </summary>
        static string Dir
        {
            get
            {
                if (DirForTests != null) return DirForTests;
                if (SafePaths.Elevated) return SafePaths.ProtectedMachineDirectory("Actualizador-github");
                return System.IO.Path.Combine(AppInfo.MachineDataDirectory, "github");
            }
        }

        static string FileFor(string url)
        {
            string dir = Dir;
            if (dir == null) return null;
            using (var sha = System.Security.Cryptography.SHA256.Create())
                return System.IO.Path.Combine(dir, BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(url))).Replace("-", "").Substring(0, 32).ToLowerInvariant() + ".txt");
        }

        /// <summary>Lo guardado para esa dirección (cuándo, UTC, y el texto), o null.</summary>
        internal static KeyValuePair<DateTime, string>? Load(string url)
        {
            try
            {
                string f = FileFor(url);
                if (f == null || !System.IO.File.Exists(f)) return null;
                if ((System.IO.File.GetAttributes(f) & System.IO.FileAttributes.ReparsePoint) != 0) return null;
                string text = System.IO.File.ReadAllText(f, Encoding.UTF8);
                int a = text.IndexOf('\n'), b = a < 0 ? -1 : text.IndexOf('\n', a + 1);
                if (a < 0 || b < 0 || text.Substring(0, a).TrimEnd('\r') != url) return null;   // otra dirección con el mismo nombre: no
                long ticks;
                if (!long.TryParse(text.Substring(a + 1, b - a - 1).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out ticks) ||
                    ticks < DateTime.MinValue.Ticks || ticks > DateTime.MaxValue.Ticks) return null;
                var when = new DateTime(ticks, DateTimeKind.Utc);
                if (when > Now.AddMinutes(5)) return null;
                return new KeyValuePair<DateTime, string>(when, text.Substring(b + 1));
            }
            catch (Exception ex) { Log.Info("Consultas guardadas de GitHub: " + ex.Message); return null; }
        }

        static void Save(string url, string body)
        {
            if (body == null || body.Length > MaxBody) return;
            try
            {
                string dir = Dir;
                if (dir == null) return;
                if (DirForTests == null && !SafePaths.Elevated && !SafePaths.EnsureDataDirectory(dir)) return;
                System.IO.Directory.CreateDirectory(dir);
                AtomicFile.WriteAllText(FileFor(url), url + "\n" + Now.Ticks.ToString(CultureInfo.InvariantCulture) + "\n" + body, new UTF8Encoding(false));
            }
            catch (Exception ex) { Log.Info("Consultas guardadas de GitHub: no se pudo guardar (" + ex.Message + ")"); }
        }

        /// <summary>
        /// 2.0.59: borra lo guardado para esa dirección, para que la próxima consulta vaya a GitHub. Se usa cuando lo guardado es una versión
        /// recién publicada que todavía no tenía su instalador (Telegram 7.5.2): esperar los 30 minutos dejaba abrir la página.
        /// </summary>
        public static void Forget(string url)
        {
            if (!Applies(url)) return;
            try
            {
                string f = FileFor(url);
                if (f != null && System.IO.File.Exists(f) && (System.IO.File.GetAttributes(f) & System.IO.FileAttributes.ReparsePoint) == 0) System.IO.File.Delete(f);
            }
            catch (Exception ex) { Log.Info("Consultas guardadas de GitHub: no se pudo borrar (" + ex.Message + ")"); }
        }

        /// <summary>¿GitHub dijo que se pasó el límite de consultas?</summary>
        public static bool IsRateLimit(Exception ex)
        {
            var hf = ex as HttpFailureException;
            if (hf == null) return false;
            return hf.StatusCode == 429 || (hf.StatusCode == 403 && (hf.Message ?? "").IndexOf("rate limit", StringComparison.OrdinalIgnoreCase) >= 0);
        }

        public static string Get(string url, Func<string> fetch)
        {
            var saved = Load(url);
            if (saved.HasValue && Now - saved.Value.Key < Fresh)
            {
                Log.Info("GitHub: se usa la consulta de hace " + Math.Max(1, (int)(Now - saved.Value.Key).TotalMinutes) + " min (" + url.Replace("https://api.github.com/repos/", "") + ")");
                return saved.Value.Value;
            }
            try
            {
                string body = fetch();
                Save(url, body);
                return body;
            }
            catch (Exception ex)
            {
                if (IsRateLimit(ex) && saved.HasValue && Now - saved.Value.Key < StaleOnLimit)
                {
                    Log.Info("GitHub limitó las consultas: se usa la de hace " + Fmt.Elapsed(Now - saved.Value.Key) + " (" + url.Replace("https://api.github.com/repos/", "") + ")");
                    return saved.Value.Value;
                }
                throw;
            }
        }
    }

    /// <summary>HTTPS mínimo (.NET Framework 4.x) restringido a los servidores que decide cada llamador.</summary>
    public static class Http
    {
        /// <summary>Tiempo para conectar y recibir los encabezados de cada pedido de descarga.</summary>
        public const int ConnectTimeoutMs = 30000;
        /// <summary>Si durante este tiempo no llega ningún byte, la conexión se da por colgada y se retoma.</summary>
        public const int StallTimeoutMs = 90000;
        /// <summary>Reconexiones seguidas sin avanzar un solo byte antes de rendirse.</summary>
        public const int MaxReconnectsWithoutProgress = 2;

        /// <summary>Pausa antes de retomar una descarga cortada (las pruebas la acortan).</summary>
        internal static int RetryPauseMs = 5000;
        /// <summary>Pausa antes del único reintento de una consulta de texto.</summary>
        internal static int GetRetryPauseMs = 2000;
        /// <summary>2.0.73: un corte que llega después de esta espera cuenta como «no responde» (ver UnresponsiveHosts.IsRecent).</summary>
        internal static int SlowCutMs = 5000;

        /// <summary>2.0.73: ¿es un corte de la conexión?</summary>
        static bool IsCut(WebExceptionStatus s)
        {
            return s == WebExceptionStatus.ReceiveFailure || s == WebExceptionStatus.ConnectionClosed || s == WebExceptionStatus.SendFailure ||
                   s == WebExceptionStatus.KeepAliveFailure || s == WebExceptionStatus.PipelineFailure;
        }

        /// <summary>Sólo para las pruebas: los reintentos de un pedido, con <paramref name="once"/> en vez de la red.</summary>
        internal static string WithRetriesForTests(string url, int timeoutMs, Func<int, string> once) { return WithRetries(url, timeoutMs, once); }

        /// <summary>
        /// Sólo TLS 1.2 y 1.3. Antes se AGREGABA TLS 1.2 a lo que hubiera, y en .NET 4.0/4.5 lo que
        /// hay por defecto incluye SSL 3.0 y TLS 1.0. Los servidores consultados soportan TLS 1.2.
        /// </summary>
        public static readonly string UserAgent = "Mozilla/5.0 (compatible; " + AppInfo.Name + "/" + AppInfo.Version + "; Windows)";

        /// <summary>
        /// 2.0.18: el que se presenta como herramienta de descargas, no como navegador. SourceForge, a todo lo que parece un navegador
        /// («Mozilla/5.0…»), le responde una página («Your download will start shortly…») que arranca la descarga con JavaScript; a
        /// una herramienta de descargas (winget, wget, curl) le contesta con la redirección al servidor espejo que tiene el archivo.
        /// Con «Mozilla» en el nombre, la 2.0.17 nunca obtenía el instalador de CrystalDiskInfo y terminaba abriendo su página.
        /// </summary>
        public static readonly string DownloaderAgent = AppInfo.Name + "/" + AppInfo.Version + " (Windows; descargas)";

        /// <summary>El User-Agent para ese servidor: el de herramienta de descargas donde un navegador recibe una página en vez del archivo.</summary>
        public static string UserAgentFor(Uri u)
        {
            if (u == null) return UserAgent;
            string h = u.Host.ToLowerInvariant();
            bool sourceForge = h == "sourceforge.net" || h.EndsWith(".sourceforge.net", StringComparison.Ordinal) || h == "sf.net" || h.EndsWith(".sf.net", StringComparison.Ordinal) ||
                               h == "sourceforge.io" || h.EndsWith(".sourceforge.io", StringComparison.Ordinal);
            return sourceForge ? DownloaderAgent : UserAgent;
        }

        /// <summary>
        /// 2.0.55: el Referer que exige un servidor de descargas, o null. drivers.amd.com sólo entrega los instaladores a quien viene de
        /// www.amd.com (sin él responde 403 «Access Denied»): es la página desde la que se tomó el enlace.
        /// </summary>
        public static string RefererFor(Uri u)
        {
            if (u == null) return null;
            string h = u.Host.ToLowerInvariant();
            return h == "drivers.amd.com" ? "https://www.amd.com/" : null;
        }

        public static void EnableModernTls()
        {
            InstallCertificateDiagnostics();
            // TLS 1.3 sólo donde Windows lo trae (Windows 11 y Server 2022 en adelante). En Windows 10 y
            // anteriores, pedirlo con .NET Framework 4.8 puede hacer fallar el canal seguro entero
            // («No se puede crear un canal seguro SSL/TLS»), aunque TLS 1.2 funcione. Si un servidor ya
            // falló con TLS 1.3 en esta ejecución, se sigue sólo con TLS 1.2.
            if (!tls13Disabled && SupportsTls13(OsBuild))
            {
                try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288); return; }   // Tls12 | Tls13
                catch (Exception qx) { Log.Quiet("TLS 1.3 no disponible", qx); }
            }
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; }                      // Tls12
            catch (Exception ex) { Log.Warn("TLS 1.2 no disponible: " + ex.Message); }
        }

        /// <summary>¿Este Windows trae TLS 1.3 en su pila (Schannel)? Windows 11 (22000) y Server 2022 (20348) o posteriores.</summary>
        public static bool SupportsTls13(int windows10Build)
        {
            return windows10Build >= 20348;
        }

        static int osBuild = -1;

        /// <summary>Compilación real de Windows 10/11 (RtlGetVersion); 0 en Windows 8.1 o anteriores y fuera de Windows.</summary>
        static int OsBuild
        {
            get
            {
                if (osBuild >= 0) return osBuild;
                int b = 0;
                try
                {
                    var os = OsInfo.Detect();
                    if (os.IsWindows && os.Major >= 10) b = os.Build;
                }
                catch (Exception qx) { Log.Quiet("Versión de Windows para elegir TLS", qx); }
                osBuild = b;
                return b;
            }
        }

        /// <summary>Cualquier servidor, pero sólo por HTTPS y en el puerto estándar (también en cada redirección).</summary>
        public static bool IsHttps(Uri u)
        {
            return u != null && u.IsAbsoluteUri && u.Scheme == Uri.UriSchemeHttps && u.IsDefaultPort && u.Host.Length > 0;
        }

        // ================================================================== Transporte (2.0.54)
        //
        // 2.0.54 (auditoría de rendimiento): en .NET 8, HttpWebRequest arma un HttpClient NUEVO —conexión TCP y negociación TLS nuevas—
        // en cada pedido si hay una verificación de certificados global, si el pedido lleva CookieContainer o si cambia su plazo; las tres
        // cosas pasaban acá. Medido: 20 pedidos al mismo servidor abrían 20 conexiones (con esto, 1). En una búsqueda son cientos de
        // pedidos a los mismos servidores (winget, GitHub, catálogo de Microsoft, fabricantes): cada uno pagaba ~100-300 ms de
        // negociación y dejaba un socket esperando al recolector. Ahora hay un cliente compartido (conexiones reutilizadas), los plazos
        // son de cada pedido, las cookies se manejan a mano (sólo entre los saltos de ESE pedido, como antes) y el diagnóstico de
        // certificados va en el propio cliente. Las reglas no cambian: HTTPS y dirección permitida en CADA salto, redirecciones a mano.

        /// <summary>Lo que se pide (el transporte es compartido: nada se configura sobre un objeto por pedido).</summary>
        internal sealed class Req
        {
            public string Method = "GET";
            public string Accept;
            public string AcceptLanguage;
            public byte[] Body;
            public string ContentType;
            /// <summary>Encabezado Range: desde (-1 = sin Range) y hasta (-1 = hasta el final).</summary>
            public long RangeFrom = -1, RangeTo = -1;
            public string IfRange;
            /// <summary>Los bytes tal cual, sin descomprimir (descargas y pedazos de archivos).</summary>
            public bool Raw;

            /// <summary>Un POST redirigido con 301/302/303 sigue como GET, sin cuerpo (como los navegadores).</summary>
            public Req AsGet()
            {
                return new Req { Accept = Accept, AcceptLanguage = AcceptLanguage, RangeFrom = RangeFrom, RangeTo = RangeTo, IfRange = IfRange, Raw = Raw };
            }
        }

        /// <summary>Una respuesta ya recibida (encabezados); el cuerpo se lee con <see cref="GetResponseStream"/>.</summary>
        internal sealed class Resp : IDisposable
        {
            public int StatusCode;
            public string StatusDescription = "";
            /// <summary>La dirección pedida en este salto (no hay redirección automática).</summary>
            public Uri ResponseUri;
            public long ContentLength = -1;
            internal Func<string, string> HeaderLookup;
            internal Func<Stream> OpenStream;
            internal IDisposable Owner;
            int disposed;

            /// <summary>El valor de un encabezado (varios, separados por coma), o null.</summary>
            public string Header(string name) { return HeaderLookup != null ? HeaderLookup(name) : null; }

            public Stream GetResponseStream() { return OpenStream(); }

            public void Dispose()
            {
                if (System.Threading.Interlocked.Exchange(ref disposed, 1) == 1) return;
                try { if (Owner != null) Owner.Dispose(); } catch (Exception qx) { Log.Quiet("Cerrar la respuesta", qx); }
            }
        }

        /// <summary>Falla del transporte antes de tener una respuesta (DNS, conexión, TLS, plazo).</summary>
        sealed class TransportFailure : Exception
        {
            public readonly WebExceptionStatus Status;
            public TransportFailure(WebExceptionStatus status, Exception inner) : base(status.ToString(), inner) { Status = status; }
        }

        /// <summary>
        /// 2.0.45 (captura del usuario, 26/11/2026 20:55): Epic Online Services 5.8.0 «Reinstalación cancelada: demasiadas redirecciones».
        /// Su dirección de descarga (onlineservices.epicgames.com/api/cosmos/sdk/download) redirige poniendo una cookie y espera recibirla
        /// en el salto siguiente; sin cookies vuelve a redirigir hasta agotar los saltos (winget y el navegador la guardan). Ahora cada
        /// pedido guarda las cookies entre SUS saltos (sólo para ese pedido; cada cookie, para su dominio), se permiten hasta
        /// <see cref="MaxHops"/> saltos y, si igual se agotan, el error dice por dónde pasó.
        /// </summary>
        public const int MaxHops = 12;

        /// <summary>
        /// Sigue las redirecciones a mano, validando CADA salto: con la redirección automática sólo se podía revisar el destino final, y
        /// un salto intermedio por HTTP sin cifrar dejaba que alguien en la red eligiera el siguiente destino.
        /// </summary>
        static Resp Send(string url, int timeoutMs, Func<Uri, bool> allowed, Req r)
        {
            var u = new Uri(url);
            // Las cookies son de ESTE pedido, entre sus saltos (Epic Online Services redirige poniendo una y la espera en el salto siguiente).
            var jar = new CookieContainer();
            var path = new List<string>();
            for (int hop = 0; hop <= MaxHops; hop++)
            {
                if (!allowed(u)) throw new InvalidOperationException("dirección no permitida: " + u.Host);
                Resp resp;
                var sw = Stopwatch.StartNew();
                try { resp = SendOnce(u, r, timeoutMs, jar); }
                catch (TransportFailure tf) { throw Explain(tf.Status, tf.InnerException ?? tf, u, sw.Elapsed); }
                MarkReached(u.Host);   // respondió (aunque sea con un error): hay red hasta él
                if (!IsRedirect(resp.StatusCode))
                {
                    if (resp.StatusCode < 400) return resp;
                    var failure = ExplainStatus(resp.StatusCode, resp.StatusDescription, u);
                    resp.Dispose();
                    throw failure;
                }
                string location = resp.Header("Location");
                int code = resp.StatusCode;
                resp.Dispose();
                if (string.IsNullOrEmpty(location)) throw new InvalidOperationException("redirección sin destino");
                var next = new Uri(u, location);
                path.Add(code + " " + u.Host);
                if (!allowed(next)) throw new InvalidOperationException("redirección a un sitio no permitido: " + next.Scheme + "://" + next.Host);
                // Un POST redirigido con 301/302/303 sigue como GET, sin cuerpo; 307/308 conservan el POST.
                if (r.Method == "POST" && (code == 301 || code == 302 || code == 303)) r = r.AsGet();
                u = next;
            }
            Log.Warn("Demasiadas redirecciones desde " + SafeHost(url) + ": " + string.Join(" → ", path.ToArray()) + " → " + u.Host);
            throw new InvalidOperationException("demasiadas redirecciones (" + RedirectSummary(path, u.Host) + ")");
        }

        /// <summary>Guarda las cookies que puso el servidor (sólo para su dominio; una mal formada se ignora).</summary>
        static void KeepCookies(CookieContainer jar, Uri u, IEnumerable<string> setCookies)
        {
            if (jar == null || setCookies == null) return;
            foreach (string c in setCookies)
            {
                if (string.IsNullOrEmpty(c)) continue;
                try { jar.SetCookies(u, c); }
                catch (CookieException qx) { Log.Quiet("Cookie inválida de " + u.Host, qx); }
            }
        }

#if NET8_0_OR_GREATER
        static readonly object clientGate = new object();
        static System.Net.Http.HttpClient textClient, rawClient;
        static bool clientsTls12Only;

        /// <summary>
        /// El cliente compartido (uno que descomprime, para páginas y consultas; otro que no, para descargas y pedazos de archivos).
        /// Si se pasa a «sólo TLS 1.2» (<see cref="TryTls12Fallback"/>) se arman de nuevo: pasa una vez por ejecución como mucho, y los
        /// anteriores no se cierran porque puede haber descargas en curso con ellos.
        /// </summary>
        static System.Net.Http.HttpClient Client(bool raw)
        {
            lock (clientGate)
            {
                bool tls12Only = tls13Disabled || !SupportsTls13(OsBuild);
                if (textClient == null || clientsTls12Only != tls12Only)
                {
                    textClient = NewClient(true, tls12Only);
                    rawClient = NewClient(false, tls12Only);
                    clientsTls12Only = tls12Only;
                }
                return raw ? rawClient : textClient;
            }
        }

        static System.Net.Http.HttpClient NewClient(bool decompress, bool tls12Only)
        {
            var h = new System.Net.Http.SocketsHttpHandler
            {
                AllowAutoRedirect = false,             // cada salto se valida acá (HTTPS y dominio permitido)
                UseCookies = false,                    // las cookies se manejan por pedido (KeepCookies)
                AutomaticDecompression = decompress ? DecompressionMethods.GZip | DecompressionMethods.Deflate : DecompressionMethods.None,
                // Las conexiones se renuevan cada 5 minutos: si cambia el DNS de un servidor (CDN), se usa la dirección nueva.
                PooledConnectionLifetime = TimeSpan.FromMinutes(5),
                PooledConnectionIdleTimeout = TimeSpan.FromSeconds(60),
                ConnectTimeout = TimeSpan.FromMilliseconds(ConnectTimeoutMs),
                MaxResponseHeadersLength = 64,         // KB (lo mismo que HttpWebRequest): un servidor no puede mandar encabezados sin fin
                // Proxy de la empresa que pide usuario: se le presentan las credenciales de Windows, como hacen el navegador y winget.
                UseProxy = true,
                DefaultProxyCredentials = CredentialCache.DefaultCredentials,
            };
            // Sólo TLS 1.2 y 1.3 (1.3 donde Windows lo trae): nunca SSL 3.0, TLS 1.0 ni 1.1, aunque Windows los tenga activados.
            h.SslOptions.EnabledSslProtocols = tls12Only
                ? System.Security.Authentication.SslProtocols.Tls12
                : System.Security.Authentication.SslProtocols.Tls12 | System.Security.Authentication.SslProtocols.Tls13;
            // Decide lo mismo que Windows (sólo sin errores) y anota el motivo del rechazo para el mensaje.
            h.SslOptions.RemoteCertificateValidationCallback = CheckCertificate;
            return new System.Net.Http.HttpClient(h, true) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
        }

        static Resp SendOnce(Uri u, Req r, int timeoutMs, CookieContainer jar)
        {
            var msg = new System.Net.Http.HttpRequestMessage(r.Method == "POST" ? System.Net.Http.HttpMethod.Post : System.Net.Http.HttpMethod.Get, u);
            // «Mozilla/5.0 (compatible; …)»: algunos sitios detrás de una CDN con protección contra bots rechazan lo que no empieza así.
            msg.Headers.TryAddWithoutValidation("User-Agent", UserAgentFor(u));
            if (!string.IsNullOrEmpty(r.Accept)) msg.Headers.TryAddWithoutValidation("Accept", r.Accept);
            if (!string.IsNullOrEmpty(r.AcceptLanguage)) msg.Headers.TryAddWithoutValidation("Accept-Language", r.AcceptLanguage);
            string referer = RefererFor(u);
            if (referer != null) msg.Headers.TryAddWithoutValidation("Referer", referer);
            if (r.RangeFrom >= 0) msg.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(r.RangeFrom, r.RangeTo >= 0 ? (long?)r.RangeTo : null);
            if (!string.IsNullOrEmpty(r.IfRange)) msg.Headers.TryAddWithoutValidation("If-Range", r.IfRange);
            string cookies = jar != null ? jar.GetCookieHeader(u) : "";
            if (!string.IsNullOrEmpty(cookies)) msg.Headers.TryAddWithoutValidation("Cookie", cookies);
            if (r.Method == "POST")
            {
                msg.Content = new System.Net.Http.ByteArrayContent(r.Body ?? new byte[0]);
                if (!string.IsNullOrEmpty(r.ContentType)) msg.Content.Headers.TryAddWithoutValidation("Content-Type", r.ContentType);
            }
            System.Net.Http.HttpResponseMessage resp;
            using (var cts = new System.Threading.CancellationTokenSource(Math.Max(1, timeoutMs)))
            {
                try { resp = Client(r.Raw).Send(msg, System.Net.Http.HttpCompletionOption.ResponseHeadersRead, cts.Token); }
                catch (OperationCanceledException oce) { msg.Dispose(); throw new TransportFailure(WebExceptionStatus.Timeout, oce); }
                catch (System.Net.Http.HttpRequestException hre) { msg.Dispose(); throw new TransportFailure(StatusOf(hre, u.Host), hre); }
            }
            IEnumerable<string> set;
            if (resp.Headers.TryGetValues("Set-Cookie", out set)) KeepCookies(jar, u, set);
            var result = new Resp
            {
                StatusCode = (int)resp.StatusCode,
                StatusDescription = resp.ReasonPhrase ?? "",
                ResponseUri = u,
                ContentLength = resp.Content.Headers.ContentLength ?? -1,
                Owner = new Pair(resp, msg),
            };
            result.HeaderLookup = delegate(string name)
            {
                IEnumerable<string> v;
                if (resp.Headers.TryGetValues(name, out v) || resp.Content.Headers.TryGetValues(name, out v)) return string.Join(", ", v);
                return null;
            };
            result.OpenStream = delegate { return resp.Content.ReadAsStream(); };
            return result;
        }

        sealed class Pair : IDisposable
        {
            readonly IDisposable a, b;
            public Pair(IDisposable a, IDisposable b) { this.a = a; this.b = b; }
            public void Dispose() { try { a.Dispose(); } finally { b.Dispose(); } }
        }

        /// <summary>
        /// El tipo de falla de HttpClient. Una negociación TLS fallida es «certificado» si se anotó un problema con el certificado de ese
        /// servidor y, si no, «canal seguro» (lo que habilita el reintento sólo con TLS 1.2).
        /// </summary>
        static WebExceptionStatus StatusOf(Exception ex, string host)
        {
            var hre = ex as System.Net.Http.HttpRequestException;
            if (hre != null && hre.HttpRequestError == System.Net.Http.HttpRequestError.SecureConnectionError)
            {
                bool certificate;
                lock (certificateProblems) certificate = certificateProblems.ContainsKey(host ?? "");
                return certificate ? WebExceptionStatus.TrustFailure : WebExceptionStatus.SecureChannelFailure;
            }
            var s = StatusFromChain(ex);
            return s == WebExceptionStatus.UnknownError ? WebExceptionStatus.ConnectFailure : s;
        }
#else
        // .NET Framework 4.8 (sólo la verificación en Linux con Mono; la entrega es .NET 8): HttpWebRequest, con las mismas reglas.
        static Resp SendOnce(Uri u, Req r, int timeoutMs, CookieContainer jar)
        {
            var req = (HttpWebRequest)WebRequest.Create(u);
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = Math.Min(timeoutMs, 120000);
            req.UserAgent = UserAgentFor(u);
            req.AllowAutoRedirect = false;
            req.CookieContainer = jar;
            try { if (req.Proxy != null && req.Proxy.Credentials == null) req.Proxy.Credentials = CredentialCache.DefaultCredentials; }
            catch (Exception qx) { Log.Quiet("Credenciales del proxy", qx); }
            req.AutomaticDecompression = r.Raw ? DecompressionMethods.None : DecompressionMethods.GZip | DecompressionMethods.Deflate;
            if (!string.IsNullOrEmpty(r.Accept)) req.Accept = r.Accept;
            if (!string.IsNullOrEmpty(r.AcceptLanguage)) req.Headers[HttpRequestHeader.AcceptLanguage] = r.AcceptLanguage;
            if (RefererFor(u) != null) req.Referer = RefererFor(u);
            if (r.RangeFrom >= 0) { if (r.RangeTo >= 0) req.AddRange(r.RangeFrom, r.RangeTo); else req.AddRange(r.RangeFrom); }
            if (!string.IsNullOrEmpty(r.IfRange)) req.Headers[HttpRequestHeader.IfRange] = r.IfRange;
            HttpWebResponse resp;
            try
            {
                if (r.Method == "POST")
                {
                    byte[] data = r.Body ?? new byte[0];
                    req.Method = "POST";
                    req.ServicePoint.Expect100Continue = false;
                    req.ContentType = r.ContentType;
                    req.ContentLength = data.Length;
                    using (var s = req.GetRequestStream()) s.Write(data, 0, data.Length);
                }
                resp = (HttpWebResponse)req.GetResponse();
            }
            catch (WebException we)
            {
                resp = we.Response as HttpWebResponse;
                if (resp == null) throw new TransportFailure(EffectiveStatus(we), we);
            }
            var hr = resp;
            return new Resp
            {
                StatusCode = (int)hr.StatusCode,
                StatusDescription = hr.StatusDescription ?? "",
                ResponseUri = hr.ResponseUri ?? u,
                ContentLength = hr.ContentLength,
                Owner = hr,
                HeaderLookup = delegate(string name) { return hr.Headers[name]; },
                OpenStream = delegate { return hr.GetResponseStream(); },
            };
        }
#endif

        static readonly Stopwatch clock = Stopwatch.StartNew();

        /// <summary>
        /// El cuerpo de la respuesta con un plazo por lectura: si durante <c>stallMs</c> no llega ningún byte, se cierra la respuesta y la
        /// lectura falla como «se colgó» (Timeout). Lo hacía ReadWriteTimeout de HttpWebRequest; el cliente compartido no lo tiene.
        /// </summary>
        internal sealed class WatchedStream : Stream
        {
            readonly Stream inner;
            readonly IDisposable owner;
            readonly int stallMs;
            readonly System.Threading.Timer timer;
            long lastMs;
            int reading;
            int stalled;

            public WatchedStream(Stream inner, IDisposable owner, int stallMs)
            {
                this.inner = inner;
                this.owner = owner;
                this.stallMs = Math.Max(1, stallMs);
                lastMs = clock.ElapsedMilliseconds;
                int period = Math.Max(50, Math.Min(1000, this.stallMs / 4));
                timer = new System.Threading.Timer(Check, null, period, period);
            }

            void Check(object state)
            {
                if (System.Threading.Volatile.Read(ref reading) == 0) return;
                if (clock.ElapsedMilliseconds - System.Threading.Interlocked.Read(ref lastMs) < stallMs) return;
                if (System.Threading.Interlocked.Exchange(ref stalled, 1) == 1) return;
                try { owner.Dispose(); } catch (Exception qx) { Log.Quiet("Cerrar una respuesta colgada", qx); }
            }

            public bool Stalled { get { return System.Threading.Volatile.Read(ref stalled) == 1; } }

            Exception StallFailure(Exception inner2)
            {
                return new IOException("no llegaron datos durante " + (stallMs / 1000) + " s", new TimeoutException("plazo de lectura agotado", inner2));
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                System.Threading.Interlocked.Exchange(ref lastMs, clock.ElapsedMilliseconds);
                System.Threading.Volatile.Write(ref reading, 1);
                int n;
                try { n = inner.Read(buffer, offset, count); }
                catch (Exception ex) when (Stalled) { throw StallFailure(ex); }
                finally { System.Threading.Volatile.Write(ref reading, 0); }
                // Cerrada por el plazo, la lectura puede terminar «bien» con 0 bytes: no es el final del archivo.
                if (Stalled) throw StallFailure(null);
                return n;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) { timer.Dispose(); inner.Dispose(); }
                base.Dispose(disposing);
            }

            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return false; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } }
            public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
            public override void Flush() { }
            public override long Seek(long offset, SeekOrigin origin) { throw new NotSupportedException(); }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
        }

        /// <summary>El cuerpo de la respuesta, con el plazo sin datos.</summary>
        static Stream BodyOf(Resp resp, int stallMs)
        {
            return new WatchedStream(resp.GetResponseStream(), resp, stallMs);
        }

        /// <summary>«onlineservices.epicgames.com → cdn… (x3)»: los dominios por los que pasó, sin repetir seguidos ni mostrar direcciones completas.</summary>
        internal static string RedirectSummary(List<string> hops, string last)
        {
            var hosts = new List<string>();
            var counts = new List<int>();
            var all = new List<string>();
            foreach (string h in hops) { int i = h.IndexOf(' '); all.Add(i >= 0 ? h.Substring(i + 1) : h); }
            all.Add(last ?? "");
            foreach (string h in all)
            {
                if (hosts.Count > 0 && hosts[hosts.Count - 1].Equals(h, StringComparison.OrdinalIgnoreCase)) { counts[counts.Count - 1]++; continue; }
                hosts.Add(h); counts.Add(1);
            }
            var parts = new List<string>();
            for (int i = 0; i < hosts.Count; i++) parts.Add(hosts[i] + (counts[i] > 1 ? " ×" + counts[i] : ""));
            return string.Join(" → ", parts.ToArray());
        }

        static bool IsRedirect(int n)
        {
            return n == 301 || n == 302 || n == 303 || n == 307 || n == 308;
        }

        public static string GetString(string url, int timeoutMs)
        {
            return GetString(url, timeoutMs, BrowserCatalog.IsOfficialUrl, "application/json");
        }

        /// <summary>
        /// GET de texto; <paramref name="allowed"/> decide qué direcciones se aceptan (también tras
        /// redirecciones). Un corte o una demora se reintenta UNA vez; una falla de DNS no, porque el
        /// cliente DNS de Windows ya reintentó varias veces durante esos segundos.
        /// </summary>
        public static string GetString(string url, int timeoutMs, Func<Uri, bool> allowed, string accept)
        {
            Func<string> fetch = delegate { return WithRetries(url, timeoutMs, delegate(int t) { return GetStringOnce(url, t, allowed, accept); }); };
            return GitHubApiCache.Applies(url) ? GitHubApiCache.Get(url, fetch) : fetch();
        }

        /// <summary>
        /// Un pedido de texto con sus reintentos: uno ante un corte o una demora; si la red se cayó en medio
        /// de la tanda (el servidor respondía y ahora ni se resuelve su nombre), se espera a que vuelva y se
        /// repite; si el canal seguro falló con TLS 1.3, se repite una vez sólo con TLS 1.2.
        /// </summary>
        static string WithRetries(string url, int timeoutMs, Func<int, string> once)
        {
            string host = SafeHost(url);
            bool waited = false, tlsFallback = false;
            int attempt = 1;
            // 2.0.47: un servidor que no respondió en las últimas búsquedas (go.acdsystems.com en 57 de 57) se consulta una sola vez y
            // con menos espera; si vuelve a responder, se lo olvida.
            // 2.0.52: la espera corta, sólo si no respondió en búsquedas de días distintos (y nunca para la fuente de un fabricante).
            // 2.0.73: también si en este rato no respondió dos veces seguidas (UnresponsiveHosts.IsRecent).
            bool recent = UnresponsiveHosts.IsRecent(host);
            bool knownSlow = UnresponsiveHosts.IsQuick(host) || recent;
            int timeout = knownSlow ? Math.Min(timeoutMs, UnresponsiveHosts.QuickTimeoutMs) : timeoutMs;
            while (true)
            {
                var watch = Stopwatch.StartNew();
                try
                {
                    string text = once(timeout);
                    if (knownSlow) UnresponsiveHosts.Clear(host);
                    else if (UnresponsiveHosts.IsKnown(host)) UnresponsiveHosts.Clear(host);
                    return text;
                }
                catch (HttpFailureException hf)
                {
                    // 2.0.73: un corte después de esperar (www.millenniumit.com: ~10 s y se cortaba) es tan lento como no responder.
                    bool slow = hf.Status == WebExceptionStatus.Timeout || (hf.Retryable && IsCut(hf.Status) && watch.ElapsedMilliseconds >= SlowCutMs);
                    if (slow && (knownSlow || attempt >= 2)) UnresponsiveHosts.MarkRecent(host);
                    if (hf.Status == WebExceptionStatus.Timeout && (knownSlow || attempt >= 2))
                    {
                        UnresponsiveHosts.Mark(host);
                        if (knownSlow) throw new HttpFailureException(hf.Message + (recent ? " (tampoco respondió hace un rato: se consultó una sola vez)" : " (tampoco respondió en las búsquedas anteriores: se consultó una sola vez)"),
                                                                     hf.InnerException, hf.StatusCode, hf.Status, false);
                    }
                    if (knownSlow && hf.Retryable && IsCut(hf.Status))
                        throw new HttpFailureException(hf.Message + " (tampoco respondió hace un rato: se consultó una sola vez)", hf.InnerException, hf.StatusCode, hf.Status, false);
                    if (!waited && ShouldWaitForNetwork(hf, host))
                    {
                        waited = true;
                        if (!WaitForNetwork(host, null, null)) throw NetworkGone(hf, host);
                        attempt = 1;
                        continue;
                    }
                    if (!tlsFallback && TryTls12Fallback(hf, host)) { tlsFallback = true; continue; }
                    if (attempt >= 2 || !hf.Retryable) throw;
                    attempt++;
                    Log.Info("Reintento de " + host + ": " + hf.Message);
                    System.Threading.Thread.Sleep(GetRetryPauseMs);
                }
            }
        }

        /// <summary>
        /// POST de un formulario (application/x-www-form-urlencoded) y respuesta como texto. Mismas
        /// reglas que <see cref="GetString(string,int,Func{Uri,bool},string)"/>: HTTPS, dominio
        /// permitido en cada salto y un reintento ante un corte o una demora.
        /// </summary>
        public static string PostForm(string url, string body, int timeoutMs, Func<Uri, bool> allowed)
        {
            byte[] data = Encoding.ASCII.GetBytes(body ?? "");
            return WithRetries(url, timeoutMs, delegate(int t)
            {
                // Sin la espera de «100 Continue» antes del cuerpo.
                return ReadText(url, t, allowed, new Req
                {
                    Method = "POST",
                    ContentType = "application/x-www-form-urlencoded",
                    Accept = "text/html",
                    AcceptLanguage = "en-US,en;q=0.8",
                    Body = data,
                });
            });
        }

        /// <summary>Lo que trajo <see cref="GetRange"/>.</summary>
        public sealed class RangeResult
        {
            /// <summary>Los bytes pedidos (menos si el archivo termina antes).</summary>
            public byte[] Data = new byte[0];
            /// <summary>Dirección final, después de las redirecciones (cada salto validado).</summary>
            public Uri Final;
            /// <summary>Tamaño total del archivo; -1 si el servidor no lo dice.</summary>
            public long Total = -1;
            /// <summary>El servidor respetó el pedido de un pedazo (206); si no, se leyó desde el principio y se descartó lo anterior.</summary>
            public bool Partial;
            /// <summary>2.0.17: el encabezado Content-Disposition (trae el nombre del archivo cuando la dirección no lo dice), o null.</summary>
            public string Disposition;
        }

        /// <summary>Como mucho esto se descarta para llegar al pedazo si el servidor no admite pedidos por partes.</summary>
        public const long MaxRangeSkip = 128L * 1024 * 1024;

        /// <summary>
        /// 2.0.15: un pedazo de un archivo remoto (encabezado Range), con las mismas reglas que el resto: HTTPS y dirección
        /// permitida en cada salto, un reintento ante un corte. Sirve para leer la versión de un instalador oficial (sus
        /// recursos) sin bajarlo entero. Si el servidor no admite pedidos por partes, se lee desde el principio y se descarta
        /// lo anterior (hasta <see cref="MaxRangeSkip"/>).
        /// </summary>
        public static RangeResult GetRange(string url, long from, int count, int timeoutMs, Func<Uri, bool> allowed)
        {
            if (from < 0 || count <= 0 || count > 16 * 1024 * 1024) throw new ArgumentOutOfRangeException("count");
            RangeResult result = null;
            WithRetries(url, timeoutMs, delegate(int t) { result = GetRangeOnce(url, from, count, t, allowed); return ""; });
            return result;
        }

        static RangeResult GetRangeOnce(string url, long from, int count, int timeoutMs, Func<Uri, bool> allowed)
        {
            // Los bytes tal cual (Raw): el pedazo es del archivo, no de su versión comprimida.
            using (var resp = Send(url, timeoutMs, allowed, new Req { Raw = true, Accept = "*/*", RangeFrom = from, RangeTo = from + count - 1 }))
            {
                var r = new RangeResult();
                r.Final = resp.ResponseUri;
                r.Disposition = resp.Header("Content-Disposition");
                long skip = 0;
                int code = (int)resp.StatusCode;
                long start, total;
                if (code == 206)
                {
                    if (!ParseContentRange(resp.Header("Content-Range"), out start, out total) || start != from)
                        throw new InvalidDataException(r.Final.Host + " devolvió otro pedazo del archivo");
                    r.Partial = true;
                    r.Total = total;
                }
                else if (code == 200)
                {
                    r.Total = resp.ContentLength;
                    if (from > MaxRangeSkip) throw new InvalidDataException(r.Final.Host + " no admite descargas por partes y el dato está demasiado adentro del archivo");
                    skip = from;
                }
                else throw new InvalidDataException(r.Final.Host + " respondió " + code);
                var ms = new MemoryStream();
                using (var s = BodyOf(resp, Math.Min(timeoutMs, 120000)))
                {
                    byte[] buf = new byte[65536];
                    while (ms.Length < count)
                    {
                        int want = skip > 0 ? (int)Math.Min(buf.Length, skip) : (int)Math.Min(buf.Length, count - ms.Length);
                        int n;
                        try { n = s.Read(buf, 0, want); }
                        catch (Exception ex) { throw ReadFailure(r.Final, ex, Math.Min(timeoutMs, 120000)); }
                        if (n <= 0) break;
                        if (skip > 0) { skip -= n; continue; }
                        ms.Write(buf, 0, n);
                    }
                }
                r.Data = ms.ToArray();
                return r;
            }
        }

        static string GetStringOnce(string url, int timeoutMs, Func<Uri, bool> allowed, string accept)
        {
            // Textos en inglés: estables para leer.
            return ReadText(url, timeoutMs, allowed, new Req { Accept = accept, AcceptLanguage = "en-US,en;q=0.8" });
        }

        static string ReadText(string url, int timeoutMs, Func<Uri, bool> allowed, Req request)
        {
            using (var resp = Send(url, timeoutMs, allowed, request))
            {
                using (var s = BodyOf(resp, Math.Min(timeoutMs, 120000)))
                using (var sr = new StreamReader(s, Encoding.UTF8))
                {
                    var sb = new StringBuilder();
                    char[] buf = new char[8192];
                    while (true)
                    {
                        int n;
                        try { n = sr.Read(buf, 0, buf.Length); }
                        catch (Exception ex) { throw ReadFailure(resp.ResponseUri, ex, Math.Min(timeoutMs, 120000)); }
                        if (n <= 0) break;
                        sb.Append(buf, 0, n);
                        if (sb.Length > 16 * 1024 * 1024) throw new InvalidDataException("respuesta demasiado grande");
                    }
                    return sb.ToString();
                }
            }
        }

        public static void Download(string url, string path, int timeoutMs, UpdateContext ctx)
        {
            Download(url, path, timeoutMs, ctx, BrowserCatalog.IsOfficialUrl);
        }

        public static void Download(string url, string path, int timeoutMs, UpdateContext ctx, Func<Uri, bool> allowed)
        {
            Download(url, path, timeoutMs, ctx, allowed, null);
        }

        /// <summary>
        /// Descarga reanudable. Cada pedido tiene 30 s para conectar y, una vez conectado, la
        /// conexión se da por colgada si pasan 90 s sin recibir nada. Si se corta, se retoma desde el
        /// último byte recibido (encabezado Range); si el servidor no admite retomar, se empieza de
        /// nuevo. Se rinde tras 3 intentos seguidos sin avanzar o al agotar <paramref name="timeoutMs"/>.
        /// winget, en cambio, tira la descarga entera ante cualquier corte: TeamViewer falló 3 veces
        /// seguidas a los 2 minutos de cada intento.
        /// </summary>
        /// <param name="progress">Opcional: porcentaje (o -1 si no se conoce el tamaño) y bytes recibidos.</param>
        public static void Download(string url, string path, int timeoutMs, UpdateContext ctx, Func<Uri, bool> allowed, Action<int, long> progress)
        {
            var total = Stopwatch.StartNew();
            long done = 0, size = -1;
            int stuck = 0, reconnects = 0, lastPct = -1, networkWaits = 0;
            bool tlsFallback = false;
            string host = SafeHost(url);
            long lastMb = 0;
            string validator = null;      // ETag fuerte o Last-Modified de la primera respuesta (para If-Range)
            using (var fs = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                while (true)
                {
                    if (ctx != null && ctx.CancelRequested) throw new OperationCanceledByUserException();
                    long before = done;
                    try
                    {
                        long from = done;
                        string ifRange = validator;
                        // Con Range hacen falta los bytes tal cual (Raw). Si el archivo cambió en el servidor (otra compilación en el mismo
                        // enlace), con If-Range responde el archivo nuevo entero en vez de pegar sus bytes al viejo.
                        using (var resp = Send(url, ConnectTimeoutMs, allowed, new Req
                        {
                            Raw = true,
                            RangeFrom = from > 0 ? from : -1,
                            IfRange = from > 0 && !string.IsNullOrEmpty(ifRange) ? ifRange : null,
                        }))
                        {
                            int status = (int)resp.StatusCode;
                            if (from > 0)
                            {
                                long start = -1, whole = -1;
                                bool rangeOk = status == 206 && ParseContentRange(resp.Header("Content-Range"), out start, out whole) && start == from &&
                                               (whole <= 0 || size <= 0 || whole == size);
                                if (rangeOk)
                                {
                                    if (whole > 0) size = whole;
                                    Log.Info("Descarga retomada desde el byte " + from + " (" + resp.ResponseUri.Host + ")");
                                }
                                else if (status == 206)
                                {
                                    // Otro tramo u otro tamaño total: es otro archivo. Se empieza de cero.
                                    RestartDownload(fs, ref done, ref before, ref size);
                                    validator = null;
                                    throw new HttpFailureException(resp.ResponseUri.Host + " devolvió otra parte del archivo al retomar; se descarga de nuevo desde el principio",
                                                                   null, status, WebExceptionStatus.ProtocolError, true);
                                }
                                else
                                {
                                    // El servidor no retoma: se descarta lo recibido y se empieza de cero.
                                    Log.Info("El servidor " + resp.ResponseUri.Host + " no permite retomar (HTTP " + status + "): se descarga de nuevo desde el principio");
                                    if (status != 200) throw new HttpFailureException(resp.ResponseUri.Host + " respondió " + status + " al retomar la descarga", null, status, WebExceptionStatus.ProtocolError, true);
                                    RestartDownload(fs, ref done, ref before, ref size);
                                    size = resp.ContentLength;
                                    validator = ValidatorOf(resp);
                                }
                            }
                            else
                            {
                                size = resp.ContentLength;
                                validator = ValidatorOf(resp);
                            }
                            if (size > MaxDownload) throw new InvalidDataException("descarga demasiado grande (" + size + " bytes)");

                            using (var s = BodyOf(resp, StallTimeoutMs))
                            {
                                byte[] buf = new byte[81920];
                                while (true)
                                {
                                    int n;
                                    // Sólo los errores de LECTURA de la red se reintentan; uno al escribir el
                                    // archivo (disco lleno) corta la descarga.
                                    try { n = s.Read(buf, 0, buf.Length); }
                                    catch (Exception ex) { throw ReadFailure(resp.ResponseUri, ex, StallTimeoutMs); }
                                    if (n <= 0) break;
                                    if (ctx != null && ctx.CancelRequested) throw new OperationCanceledByUserException();
                                    // Mientras llegan datos, un tope más amplio (el triple del plazo): una descarga
                                    // grande y constante pero lenta termina (un controlador de 900 MB a 4 Mbit/s
                                    // tarda media hora), y una conexión que casi no avanza no dura horas.
                                    if (total.ElapsedMilliseconds > HardCapMs(timeoutMs))
                                        throw new HttpFailureException("la descarga sigue después de " + (HardCapMs(timeoutMs) / 60000) + " minutos (" + Mb(done) + (size > 0 ? " de " + Mb(size) : "") +
                                                                       "): la conexión es demasiado lenta", null, 0, WebExceptionStatus.Timeout, false);
                                    fs.Write(buf, 0, n);
                                    done += n;
                                    if (done > MaxDownload) throw new InvalidDataException("descarga demasiado grande");
                                    if (size > 0)
                                    {
                                        int pct = (int)(done * 100 / size);
                                        if (pct / 10 != lastPct / 10)
                                        {
                                            lastPct = pct;
                                            if (progress != null) progress(pct, done);
                                            else if (ctx != null) ctx.Report("Descargando… " + pct + " %");
                                        }
                                    }
                                    else if (done / (10L * 1024 * 1024) != lastMb)
                                    {
                                        lastMb = done / (10L * 1024 * 1024);
                                        if (progress != null) progress(-1, done);
                                        else if (ctx != null) ctx.Report("Descargando… " + Mb(done));
                                    }
                                }
                            }
                            if (size > 0 && done < size)
                                throw new HttpFailureException("la conexión con " + resp.ResponseUri.Host + " se cerró antes de terminar (" + Mb(done) + " de " + Mb(size) + ")",
                                                               null, 0, WebExceptionStatus.ConnectionClosed, true);
                            if (size > 0 && done > size) throw new InvalidDataException("el servidor envió más datos de los anunciados");
                            fs.Flush();
                            return;
                        }
                    }
                    catch (HttpFailureException hf)
                    {
                        // La red se cayó en medio de la descarga o entre una y otra: se espera a que vuelva
                        // y se retoma desde el último byte, sin gastar los reintentos de una conexión inestable.
                        if (networkWaits < 2 && ShouldWaitForNetwork(hf, host))
                        {
                            networkWaits++;
                            if (!WaitForNetwork(host, ctx != null ? (Func<bool>)delegate() { return ctx.CancelRequested; } : null,
                                                ctx != null ? (Action<string>)ctx.Report : null))
                            {
                                if (ctx != null && ctx.CancelRequested) throw new OperationCanceledByUserException();
                                throw NetworkGone(hf, host);
                            }
                            stuck = 0;
                            continue;
                        }
                        if (!tlsFallback && TryTls12Fallback(hf, host)) { tlsFallback = true; continue; }
                        // 416 al retomar: el archivo del servidor cambió (o se achicó). Se empieza de cero, una vez.
                        bool restart416 = hf.StatusCode == 416 && done > 0;
                        if (restart416) { RestartDownload(fs, ref done, ref before, ref size); validator = null; }
                        else if (!hf.Retryable) throw;
                        stuck = done > before ? 0 : stuck + 1;
                        reconnects++;
                        if (stuck > MaxReconnectsWithoutProgress || reconnects > 20)
                            throw new HttpFailureException(hf.Message + (reconnects > 1 ? " (" + reconnects + " intentos)" : ""), hf.InnerException, hf.StatusCode, hf.Status, false);
                        if (total.ElapsedMilliseconds > timeoutMs)
                            throw new HttpFailureException(hf.Message + "; se agotaron los " + (timeoutMs / 60000) + " minutos de la descarga", hf.InnerException, hf.StatusCode, hf.Status, false);
                        Log.Warn("Descarga: " + hf.Message + "; se retoma (" + Mb(done) + " recibidos, reintento " + reconnects + ")");
                        if (ctx != null) ctx.Report("Se cortó la descarga (" + hf.Message + "); se retoma en " + Math.Max(1, RetryPauseMs / 1000) + " segundos…");
                        var pause = Stopwatch.StartNew();
                        while (pause.ElapsedMilliseconds < RetryPauseMs && (ctx == null || !ctx.CancelRequested))
                            System.Threading.Thread.Sleep(Math.Min(200, RetryPauseMs));
                    }
                }
            }
        }

        const long MaxDownload = 2L * 1024 * 1024 * 1024;

        /// <summary>Tope total mientras la descarga avanza: el triple del plazo (que rige para rendirse tras un corte).</summary>
        public static long HardCapMs(int timeoutMs)
        {
            return 3L * Math.Max(0, timeoutMs);
        }

        static void RestartDownload(FileStream fs, ref long done, ref long before, ref long size)
        {
            fs.SetLength(0);
            fs.Position = 0;
            done = 0;
            before = 0;
            size = -1;
        }

        /// <summary>Lo que identifica esta versión del archivo para If-Range: un ETag fuerte o, si no hay, Last-Modified.</summary>
        static string ValidatorOf(Resp resp)
        {
            string etag = (resp.Header("ETag") ?? "").Trim();
            if (etag.Length > 0 && !etag.StartsWith("W/", StringComparison.Ordinal)) return etag;   // uno débil no sirve para If-Range
            string lm = (resp.Header("Last-Modified") ?? "").Trim();
            return lm.Length > 0 ? lm : null;
        }

        /// <summary>«bytes 1000-9999/10000» → inicio 1000, total 10000 (-1 si es «*»).</summary>
        public static bool ParseContentRange(string header, out long start, out long total)
        {
            start = -1; total = -1;
            if (string.IsNullOrEmpty(header)) return false;
            string h = header.Trim();
            if (!h.StartsWith("bytes ", StringComparison.OrdinalIgnoreCase)) return false;
            h = h.Substring(6).Trim();
            int dash = h.IndexOf('-'), slash = h.IndexOf('/');
            if (dash <= 0 || slash < dash) return false;
            if (!long.TryParse(h.Substring(0, dash), NumberStyles.None, CultureInfo.InvariantCulture, out start)) return false;
            string t = h.Substring(slash + 1).Trim();
            if (t != "*" && !long.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out total)) return false;
            return true;
        }

        static string Mb(long bytes)
        {
            return (bytes / 1048576.0).ToString("0.0", CultureInfo.GetCultureInfo("es-AR")) + " MB";
        }

        static string SafeHost(string url)
        {
            try { return new Uri(url).Host; } catch { return url; }
        }

        /// <summary>Falla al leer la respuesta ya conectada: se colgó (sin datos durante el plazo) o se cortó.</summary>
        static Exception ReadFailure(Uri u, Exception ex, int stallMs)
        {
            if (ex is OperationCanceledByUserException) return ex;
            string host = u != null ? u.Host : "el servidor";
            var we = ex as WebException ?? ex.InnerException as WebException;
            var se = ex.InnerException as SocketException;
            bool timeout = (we != null && EffectiveStatus(we) == WebExceptionStatus.Timeout) || (se != null && se.SocketErrorCode == SocketError.TimedOut) ||
                           ex is TimeoutException || ex.InnerException is TimeoutException;
            if (timeout)
                return new HttpFailureException(host + " dejó de enviar datos durante " + (stallMs / 1000) + " s", ex, 0, WebExceptionStatus.Timeout, true);
            if (ex is IOException || we != null)
                return new HttpFailureException("se cortó la conexión con " + host, ex, 0, WebExceptionStatus.ReceiveFailure, true);
            return ex;
        }

        /// <summary>
        /// El tipo de falla, también en .NET 8: ahí HttpWebRequest funciona sobre HttpClient y casi todo llega como
        /// «UnknownError» con la causa real adentro (SocketException, AuthenticationException, HttpRequestException). Sin
        /// esto, «sin red», «no existe el servidor» o «certificado inválido» se informaban como «error de red (UnknownError)».
        /// </summary>
        public static WebExceptionStatus EffectiveStatus(WebException we)
        {
            if (we == null) return WebExceptionStatus.UnknownError;
            if (we.Status != WebExceptionStatus.UnknownError) return we.Status;
            return StatusFromChain(we.InnerException);
        }

        /// <summary>El tipo de falla según la causa real (la excepción y las internas).</summary>
        static WebExceptionStatus StatusFromChain(Exception first)
        {
            for (Exception e = first; e != null; e = e.InnerException)
            {
                var se = e as SocketException;
                if (se != null)
                {
                    switch (se.SocketErrorCode)
                    {
                        case SocketError.HostNotFound: case SocketError.NoData: case SocketError.TryAgain: return WebExceptionStatus.NameResolutionFailure;
                        case SocketError.TimedOut: return WebExceptionStatus.Timeout;
                        case SocketError.ConnectionReset: case SocketError.ConnectionAborted: case SocketError.Shutdown: return WebExceptionStatus.ReceiveFailure;
                        default: return WebExceptionStatus.ConnectFailure;   // rechazada, red o servidor inalcanzable
                    }
                }
                if (e is System.Security.Authentication.AuthenticationException) return WebExceptionStatus.TrustFailure;
                if (e is TimeoutException || e is System.Threading.Tasks.TaskCanceledException) return WebExceptionStatus.Timeout;
#if NET8_0_OR_GREATER
                var hre = e as System.Net.Http.HttpRequestException;
                if (hre != null)
                {
                    switch (hre.HttpRequestError)
                    {
                        case System.Net.Http.HttpRequestError.NameResolutionError: return WebExceptionStatus.NameResolutionFailure;
                        case System.Net.Http.HttpRequestError.ConnectionError: return WebExceptionStatus.ConnectFailure;
                        case System.Net.Http.HttpRequestError.SecureConnectionError: return WebExceptionStatus.TrustFailure;
                        case System.Net.Http.HttpRequestError.ProxyTunnelError: return WebExceptionStatus.ProxyNameResolutionFailure;
                        case System.Net.Http.HttpRequestError.ResponseEnded: return WebExceptionStatus.ConnectionClosed;
                    }
                }
#endif
                if (e is IOException) return WebExceptionStatus.ReceiveFailure;
            }
            return WebExceptionStatus.UnknownError;
        }

        /// <summary>Traduce la falla al castellano, con el servidor, y decide si se puede reintentar.</summary>
        static HttpFailureException ExplainStatus(int code, string description, Uri u)
        {
            string host = u != null ? u.Host : "el servidor";
            bool retry = code >= 500 || code == 408 || code == 429;
            if (code == 407)
                return new HttpFailureException("el proxy de la red pide autenticación (407) y no aceptó las credenciales de Windows: pedile a quien administra la red que permita " + host, null, code, WebExceptionStatus.ProtocolError, false);
            return new HttpFailureException((host + " respondió " + code + " " + (description ?? "")).TrimEnd(), null, code, WebExceptionStatus.ProtocolError, retry);
        }

        /// <summary>Falla sin respuesta del servidor (DNS, conexión, TLS, plazo), en castellano y con el servidor.</summary>
        static HttpFailureException Explain(WebExceptionStatus status, Exception we, Uri u, TimeSpan elapsed)
        {
            string host = u != null ? u.Host : "el servidor";
            switch (status)
            {
                case WebExceptionStatus.NameResolutionFailure:
                    return new HttpFailureException(DescribeNameFailure(host, elapsed, NetworkUsable(), ReachedBefore(host)), we, 0, status, false);
                case WebExceptionStatus.ConnectFailure:
                {
                    string m = DescribeConnectFailure(host, ResolvedAddresses(host));
                    if (!NetworkUsable()) m = "sin conexión de red: " + m + " (ningún adaptador está conectado a una red con salida)";
                    else if (ReachedBefore(host) && m.StartsWith("no se pudo conectar", StringComparison.Ordinal)) m += ", que respondía hace un momento";
                    return new HttpFailureException(m, we, 0, status, true);
                }
                case WebExceptionStatus.Timeout:
                    return new HttpFailureException(host + " no respondió en " + Math.Max(1, (int)Math.Round(elapsed.TotalSeconds)) + " s", we, 0, status, true);
                case WebExceptionStatus.TrustFailure:
                case WebExceptionStatus.SecureChannelFailure:
                    Log.Info("HTTPS con " + host + " (" + status + ", TLS " + ProtocolsText() + "): " + InnerChain(we));
                    return new HttpFailureException(TlsFailureText(host, status, TakeCertificateProblem(host), LegacyTlsWindows(), tls13Disabled), we, 0, status, false);
                case WebExceptionStatus.ProxyNameResolutionFailure:
                    return new HttpFailureException("no se encontró el proxy configurado en Windows", we, 0, status, false);
                case WebExceptionStatus.ConnectionClosed:
                case WebExceptionStatus.ReceiveFailure:
                case WebExceptionStatus.SendFailure:
                case WebExceptionStatus.KeepAliveFailure:
                case WebExceptionStatus.PipelineFailure:
                    return new HttpFailureException("se cortó la conexión con " + host, we, 0, status, true);
                default:
                    return new HttpFailureException("error de red con " + host + " (" + status + ")", we, 0, status, true);
            }
        }

        /// <summary>
        /// El DNS no resolvió el nombre. Si tardó varios segundos, el servidor DNS no contestó (el
        /// cliente de Windows reintenta durante unos 10 s); si fue inmediato, contestó que el nombre
        /// no existe, que es lo que hacen muchos filtros DNS con lo que bloquean.
        /// </summary>
        public static string DescribeNameFailure(string host, TimeSpan elapsed, bool networkAvailable)
        {
            return DescribeNameFailure(host, elapsed, networkAvailable, false);
        }

        /// <summary>
        /// Ídem, sabiendo si el mismo servidor respondió antes en esta ejecución. En ese caso no es un
        /// filtro DNS: la red se cortó (lo típico al instalar un controlador de red o del chipset, que reinicia
        /// el adaptador). Antes se culpaba al filtro DNS aunque el catálogo hubiera respondido un minuto antes.
        /// </summary>
        public static string DescribeNameFailure(string host, TimeSpan elapsed, bool networkAvailable, bool reachedBefore)
        {
            if (!networkAvailable) return "sin conexión de red (ningún adaptador está conectado a una red con salida)";
            if (reachedBefore)
                return "se cortó la red: el DNS dejó de resolver " + host + ", que respondía hace un momento (pasa cuando se reinicia el adaptador de red, por ejemplo al instalar un controlador)";
            if (elapsed.TotalSeconds >= 4)
                return "el servidor DNS no respondió al buscar " + host + " (esperó " + (int)Math.Round(elapsed.TotalSeconds) + " s)";
            return "el servidor DNS respondió que " + host + " no existe (si la red tiene un filtro DNS, puede estar bloqueándolo)";
        }

        /// <summary>No se pudo conectar. Si el nombre resolvió a 0.0.0.0 o a la propia máquina, lo bloquea un filtro DNS.</summary>
        public static string DescribeConnectFailure(string host, IPAddress[] addresses)
        {
            IPAddress literal;
            // Una dirección escrita tal cual (127.0.0.1) no pasó por el DNS: no la bloquea ningún filtro.
            if (addresses != null && addresses.Length > 0 && !IPAddress.TryParse(host ?? "", out literal))
            {
                bool sinkhole = true;
                foreach (var a in addresses)
                    if (!(a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any) || IPAddress.IsLoopback(a))) { sinkhole = false; break; }
                if (sinkhole) return "un filtro DNS bloquea " + host + " (lo resuelve a " + addresses[0] + ")";
            }
            return "no se pudo conectar con " + host;
        }

        static IPAddress[] ResolvedAddresses(string host)
        {
            // Si se llegó a intentar la conexión, el nombre ya resolvió y está en la caché: es inmediato.
            try { return Dns.GetHostAddresses(host); }
            catch (SocketException) { return null; }
            catch (ArgumentException) { return null; }
        }

        // ================================================================== Red que se corta en medio de la tanda
        //
        // Instalar un controlador del puerto PCI Express o del chipset (pnputil) reinicia los dispositivos que
        // cuelgan de él, y el adaptador de red suele ser uno: unos segundos sin red. El catálogo había respondido
        // un minuto antes y los 6 controladores siguientes fallaron en 50 ms con «el servidor DNS respondió que
        // no existe (filtro DNS)». Ahora: si el servidor ya respondió en esta ejecución (o hubo red y ahora no
        // hay ningún adaptador con salida), se espera a que vuelva y se repite el pedido.

        /// <summary>Cuánto se espera a que vuelva la red (las pruebas lo acortan).</summary>
        internal static int NetworkWaitMs = 120000;
        /// <summary>Cada cuánto se mira si volvió.</summary>
        internal static int NetworkPollMs = 2000;
        /// <summary>Con la red ya arriba, cuánto se espera a que el nombre resuelva antes de vaciar la caché DNS.</summary>
        internal static int DnsFlushAfterMs = 6000;
        /// <summary>Sólo para las pruebas: ¿hay red con salida? (null = la de verdad).</summary>
        internal static Func<bool> NetworkUsableForTests;
        /// <summary>Sólo para las pruebas: ¿ya responde el servidor? (null = se resuelve su nombre).</summary>
        internal static Func<string, bool> HostBackForTests;
        /// <summary>Sólo para las pruebas: también se espera por 127.0.0.1 (si no, un servidor local caído no es «la red»).</summary>
        internal static bool WaitOnLoopbackForTests;

        static readonly Dictionary<string, DateTime> reached = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        static DateTime lastGaveUp = DateTime.MinValue;
        static bool everHadGateway;

        internal static void MarkReached(string host)
        {
            if (string.IsNullOrEmpty(host)) return;
            lock (reached) reached[host] = DateTime.UtcNow;
        }

        /// <summary>¿Este servidor respondió (con lo que sea) en esta ejecución?</summary>
        public static bool ReachedBefore(string host)
        {
            if (string.IsNullOrEmpty(host)) return false;
            lock (reached) return reached.ContainsKey(host);
        }

        static bool AnyReached()
        {
            lock (reached) return reached.Count > 0;
        }

        /// <summary>Sólo para las pruebas: olvida qué servidores respondieron y la última espera fallida.</summary>
        internal static void ResetNetworkStateForTests()
        {
            lock (reached) reached.Clear();
            lastGaveUp = DateTime.MinValue;
        }

        /// <summary>
        /// ¿Hay algún adaptador conectado a una red con salida (con puerta de enlace)? Antes se usaba
        /// GetIsNetworkAvailable, que da «sí» con cualquier adaptador encendido: los virtuales de Hyper-V,
        /// VirtualBox o WSL siguen arriba aunque el cable o el Wi-Fi no tengan conexión. En un equipo que no
        /// tuvo nunca una puerta de enlace en esta ejecución (red sin salida directa), se vuelve a lo de antes.
        /// </summary>
        public static bool NetworkUsable()
        {
            if (NetworkUsableForTests != null) return NetworkUsableForTests();
            try
            {
                bool anyUp = false;
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    anyUp = true;
                    IPInterfaceProperties p;
                    try { p = ni.GetIPProperties(); }
                    catch (Exception qx) { Log.Quiet("Propiedades IP de " + ni.Name, qx); continue; }
                    foreach (var g in p.GatewayAddresses)
                    {
                        var a = g.Address;
                        if (a == null || a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any)) continue;
                        everHadGateway = true;
                        return true;
                    }
                }
                return !everHadGateway && anyUp;
            }
            catch (Exception qx) { Log.Quiet("Estado de la red", qx); return true; }
        }

        static bool IsNetworkLoss(HttpFailureException hf)
        {
            return hf != null && hf.StatusCode == 0 &&
                   (hf.Status == WebExceptionStatus.NameResolutionFailure || hf.Status == WebExceptionStatus.ConnectFailure);
        }

        static bool IsLoopbackHost(string host)
        {
            IPAddress a;
            return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase) || (IPAddress.TryParse(host, out a) && IPAddress.IsLoopback(a));
        }

        /// <summary>
        /// ¿Vale la pena esperar a que vuelva la red? Sí si la falla es de red (DNS o conexión), el servidor
        /// respondió antes en esta ejecución (o hubo red y ahora no hay ningún adaptador con salida) y no se
        /// esperó en vano hace menos de 5 minutos. Un servidor que nunca respondió con la red bien (un filtro
        /// DNS que lo bloquea) falla al instante, como siempre.
        /// </summary>
        internal static bool ShouldWaitForNetwork(HttpFailureException hf, string host)
        {
            if (!IsNetworkLoss(hf) || string.IsNullOrEmpty(host)) return false;
            if (IsLoopbackHost(host) && !WaitOnLoopbackForTests) return false;
            if (DateTime.UtcNow - lastGaveUp < TimeSpan.FromMinutes(5)) return false;
            bool usable = NetworkUsable();
            if (!(ReachedBefore(host) || (AnyReached() && !usable))) return false;
            // No conecta, pero hay red y el nombre resuelve: es el servidor, no la red (no se esperan 2 minutos).
            if (hf.Status == WebExceptionStatus.ConnectFailure && usable && HostBack(host)) return false;
            return true;
        }

        /// <summary>
        /// Espera (hasta <see cref="NetworkWaitMs"/>) a que haya red con salida y el nombre del servidor vuelva a
        /// resolver. Si la red ya está arriba y el nombre sigue sin resolver, se vacía una vez la caché del
        /// cliente DNS: mientras no había red, Windows guardó «no existe» y lo sigue contestando unos minutos.
        /// true si volvió; false si no volvió a tiempo o se canceló.
        /// </summary>
        public static bool WaitForNetwork(string host, Func<bool> cancelled, Action<string> report)
        {
            var sw = Stopwatch.StartNew();
            int maxS = Math.Max(1, NetworkWaitMs / 1000);
            Log.Warn("Se perdió la conexión con " + host + ", que respondía antes: se espera hasta " + maxS + " s a que vuelva la red");
            if (report != null) report("Se cortó la red (" + host + " respondía hace un momento): esperando que vuelva, hasta " + maxS + " s…");
            bool flushed = false;
            long usableSince = -1;
            while (true)
            {
                if (cancelled != null && cancelled()) return false;
                if (NetworkUsable())
                {
                    if (usableSince < 0) usableSince = sw.ElapsedMilliseconds;
                    if (HostBack(host))
                    {
                        Log.Info("Volvió la red: " + host + " resuelve de nuevo (después de " + (int)Math.Round(sw.Elapsed.TotalSeconds) + " s)");
                        return true;
                    }
                    if (!flushed && sw.ElapsedMilliseconds - usableSince >= DnsFlushAfterMs)
                    {
                        flushed = true;
                        bool ok = HostBackForTests == null && Native.FlushDnsCache();
                        Log.Info("La red está arriba pero " + host + " no resuelve: " + (ok ? "se vació la caché DNS de Windows" : "no se pudo vaciar la caché DNS"));
                        continue;
                    }
                }
                else usableSince = -1;
                if (sw.ElapsedMilliseconds >= NetworkWaitMs) break;
                var pause = Stopwatch.StartNew();
                while (pause.ElapsedMilliseconds < NetworkPollMs && (cancelled == null || !cancelled()))
                    System.Threading.Thread.Sleep(Math.Max(1, Math.Min(200, NetworkPollMs)));
            }
            lastGaveUp = DateTime.UtcNow;
            Log.Warn("La red no volvió en " + maxS + " s (" + host + ")" + (NetworkUsable() ? ": hay adaptador conectado, pero el nombre no resuelve" : ": ningún adaptador con salida"));
            return false;
        }

        static bool HostBack(string host)
        {
            if (HostBackForTests != null) return HostBackForTests(host);
            try
            {
                foreach (var a in Dns.GetHostAddresses(host))
                    if (!(a.Equals(IPAddress.Any) || a.Equals(IPAddress.IPv6Any) || IPAddress.IsLoopback(a))) return true;
                return IsLoopbackHost(host);
            }
            catch (SocketException) { return false; }
            catch (ArgumentException) { return false; }
        }

        /// <summary>La red no volvió a tiempo: el motivo, sin culpar a un filtro DNS.</summary>
        static HttpFailureException NetworkGone(HttpFailureException hf, string host)
        {
            string m = "se cortó la red y no volvió en " + Math.Max(1, NetworkWaitMs / 1000) + " s (" + host + " respondía hace un momento)" +
                       (NetworkUsable() ? "" : ": ningún adaptador está conectado a una red con salida") +
                       ". Si se acaba de instalar un controlador de red o del chipset, reiniciá el equipo y volvé a buscar";
            return new HttpFailureException(m, hf.InnerException ?? hf, hf.StatusCode, hf.Status, false);
        }

        // ================================================================== HTTPS que falla

        static bool tls13Disabled;

        /// <summary>
        /// El canal seguro falló con TLS 1.3 activado (Windows 11): algunos servidores negocian mal TLS 1.3 con
        /// .NET Framework 4.8. Se sigue sólo con TLS 1.2 por el resto de la ejecución (lo mismo que en
        /// Windows 10; los servidores consultados lo soportan) y se repite. false si no corresponde.
        /// </summary>
        static bool TryTls12Fallback(HttpFailureException hf, string host)
        {
            if (hf == null || hf.Status != WebExceptionStatus.SecureChannelFailure || tls13Disabled) return false;
            try
            {
                if (((int)ServicePointManager.SecurityProtocol & 12288) == 0) return false;
                tls13Disabled = true;
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                Log.Warn("HTTPS con " + host + " falló con TLS 1.3 activado: se sigue sólo con TLS 1.2 y se repite");
                return true;
            }
            catch (Exception qx) { Log.Quiet("Pasar a TLS 1.2", qx); return false; }
        }

        /// <summary>Windows 7 o anterior (Server 2008 R2): sin TLS 1.2 de fábrica en .NET; ahí sí sirve el consejo de instalar .NET 4.8.</summary>
        static bool LegacyTlsWindows()
        {
            if (legacyTls < 0)
            {
                int v = 0;
                try { var os = OsInfo.Detect(); if (os.IsWindows && (os.Major < 6 || (os.Major == 6 && os.Minor <= 1))) v = 1; }
                catch (Exception qx) { Log.Quiet("Versión de Windows para el mensaje de TLS", qx); }
                legacyTls = v;
            }
            return legacyTls == 1;
        }
        static int legacyTls = -1;

        /// <summary>
        /// Por qué no se pudo establecer HTTPS, sin el consejo de Windows 7 en Windows 10 y 11: AIMP en
        /// Windows 11 decía «en Windows 7, instalá .NET Framework 4.8…». Con el motivo del certificado si se supo.
        /// </summary>
        public static string TlsFailureText(string host, WebExceptionStatus status, string certificateProblem, bool legacyWindows, bool triedTls12)
        {
            if (!string.IsNullOrEmpty(certificateProblem)) return "el certificado HTTPS de " + host + " " + certificateProblem;
            if (legacyWindows) return "no se pudo establecer HTTPS con " + host + " (en Windows 7, instalá .NET Framework 4.8 y las actualizaciones de TLS 1.2)";
            if (status == WebExceptionStatus.TrustFailure)
                return "Windows no confía en el certificado HTTPS de " + host + " (si un antivirus o un filtro de la red inspecciona HTTPS, suele ser eso)";
            return "no se pudo establecer HTTPS con " + host + ": el servidor cortó la negociación segura" + (triedTls12 ? " (también con TLS 1.2)" : "") +
                   ". Si en el navegador el sitio abre bien, un antivirus o un filtro de la red puede estar interfiriendo";
        }

        static readonly Dictionary<string, string> certificateProblems = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
#if !NET8_0_OR_GREATER
        static int certificateCallback;
#endif

        /// <summary>
        /// Anota por qué Windows rechazó un certificado, para decirlo en el mensaje. La decisión es la MISMA
        /// que sin esto (se acepta sólo si no hay ningún error); si otro componente ya puso su verificación, no se toca.
        /// </summary>
        static void InstallCertificateDiagnostics()
        {
#if NET8_0_OR_GREATER
            // 2.0.54: en .NET 8 el diagnóstico va en el cliente compartido (NewClient). Uno global haría que cada HttpWebRequest
            // (si algún componente lo usara) armara una conexión nueva por pedido.
            return;
#else
            if (System.Threading.Interlocked.Exchange(ref certificateCallback, 1) == 1) return;
            try
            {
                if (ServicePointManager.ServerCertificateValidationCallback == null)
                    ServicePointManager.ServerCertificateValidationCallback = CheckCertificate;
            }
            catch (Exception qx) { Log.Quiet("Diagnóstico de certificados", qx); }
#endif
        }

        internal static bool CheckCertificate(object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors errors)
        {
            if (errors == SslPolicyErrors.None) return true;
            try
            {
                string host = "";
#if NET8_0_OR_GREATER
                var ssl = sender as SslStream;
                if (ssl != null) host = ssl.TargetHostName ?? "";
#endif
                var req = sender as HttpWebRequest;
                if (req != null && req.RequestUri != null) host = req.RequestUri.Host;
                string issuer = "";
                if (chain != null && chain.ChainElements.Count > 0)
                    issuer = chain.ChainElements[chain.ChainElements.Count - 1].Certificate.GetNameInfo(X509NameType.SimpleName, true) ?? "";
                else if (certificate != null)
                    using (var c2 = new X509Certificate2(certificate)) issuer = c2.GetNameInfo(X509NameType.SimpleName, true) ?? "";
                string text = DescribeCertificateProblem(errors, chain != null ? chain.ChainStatus : null, issuer);
                if (host.Length > 0) lock (certificateProblems) certificateProblems[host] = text;
                Log.Warn("Certificado HTTPS rechazado" + (host.Length > 0 ? " (" + host + ")" : "") + ": " + errors + " — " + text);
            }
            catch (Exception qx) { Log.Quiet("Diagnóstico del certificado", qx); }
            return false;
        }

        static string TakeCertificateProblem(string host)
        {
            string t;
            lock (certificateProblems)
            {
                if (!certificateProblems.TryGetValue(host ?? "", out t)) return null;
                certificateProblems.Remove(host);
            }
            return t;
        }

        /// <summary>Qué tiene de malo el certificado, para seguir a «el certificado HTTPS de X …».</summary>
        public static string DescribeCertificateProblem(SslPolicyErrors errors, X509ChainStatus[] status, string issuer)
        {
            if ((errors & SslPolicyErrors.RemoteCertificateNotAvailable) != 0) return "no llegó (el servidor no presentó ninguno)";
            if ((errors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0) return "es de otro sitio (el nombre no coincide)";
            var flags = X509ChainStatusFlags.NoError;
            if (status != null) foreach (var s in status) flags |= s.Status;
            string by = string.IsNullOrEmpty(issuer) ? "" : " (lo emitió «" + issuer + "»)";
            if ((flags & X509ChainStatusFlags.Revoked) != 0) return "fue revocado" + by;
            if ((flags & X509ChainStatusFlags.NotTimeValid) != 0) return "está vencido o todavía no es válido" + by + ": revisá que la fecha y la hora del equipo estén bien";
            if ((flags & (X509ChainStatusFlags.UntrustedRoot | X509ChainStatusFlags.PartialChain)) != 0)
                return "no es de confianza para Windows" + by + ": si un antivirus o un filtro de la red inspecciona HTTPS, suele ser eso";
            if ((flags & (X509ChainStatusFlags.RevocationStatusUnknown | X509ChainStatusFlags.OfflineRevocation)) != 0)
                return "no se pudo verificar: no se llegó al servidor que dice si está revocado" + by;
            return "no es válido para Windows (" + (flags != X509ChainStatusFlags.NoError ? flags.ToString() : errors.ToString()) + ")" + by;
        }

        static string ProtocolsText()
        {
            try
            {
                int p = (int)ServicePointManager.SecurityProtocol;
                var l = new List<string>();
                if ((p & 3072) != 0) l.Add("1.2");
                if ((p & 12288) != 0) l.Add("1.3");
                return l.Count > 0 ? string.Join(" y ", l.ToArray()) : p.ToString(CultureInfo.InvariantCulture);
            }
            catch { return "?"; }
        }

        /// <summary>Las excepciones internas, con el código de Windows (Schannel), para el registro.</summary>
        static string InnerChain(Exception ex)
        {
            var sb = new StringBuilder();
            for (var e = ex; e != null; e = e.InnerException)
            {
                if (sb.Length > 0) sb.Append(" → ");
                sb.Append(e.GetType().Name).Append(": ").Append(e.Message);
                var w = e as System.ComponentModel.Win32Exception;
                if (w != null) sb.Append(" (").Append(Fmt.Hex(w.NativeErrorCode)).Append(")");
            }
            return Fmt.Truncate(sb.ToString(), 600);
        }

        /// <summary>
        /// 2.0.52: ¿una falla pasajera de la red (no respondió a tiempo, se cortó, el servidor dio 5xx/429), que vale la pena volver a
        /// intentar más tarde en la MISMA búsqueda? No: el certificado, un 404, el DNS que dice que el nombre no existe, una dirección no
        /// permitida. Recorre las excepciones internas (el proveedor de fabricantes envuelve la falla de HTTP).
        /// </summary>
        public static bool IsTransient(Exception ex)
        {
            for (var e = ex; e != null; e = e.InnerException)
            {
                var hf = e as HttpFailureException;
                if (hf != null) return hf.Retryable;
                if (e is TimeoutException) return true;
                if (e is System.IO.IOException) return true;
            }
            return false;
        }

        public static string Describe(Exception ex)
        {
            var hf = ex as HttpFailureException;
            if (hf != null) return hf.Message;
            var we = ex as WebException;
            if (we != null)
            {
                var hr = we.Response as HttpWebResponse;
                if (hr != null) return "el servidor respondió " + (int)hr.StatusCode + " " + hr.StatusDescription;
                var st = EffectiveStatus(we);
                switch (st)
                {
                    case WebExceptionStatus.NameResolutionFailure: return "el servidor DNS no resolvió el nombre del servidor";
                    case WebExceptionStatus.Timeout: return "el servidor no respondió a tiempo";
                    case WebExceptionStatus.ConnectFailure: return "no se pudo conectar con el servidor";
                    case WebExceptionStatus.TrustFailure:
                    case WebExceptionStatus.SecureChannelFailure: return TlsFailureText("el servidor", st, null, LegacyTlsWindows(), tls13Disabled);
                    case WebExceptionStatus.ProxyNameResolutionFailure: return "no se encontró el proxy configurado";
                    default: return "error de red (" + st + ")";
                }
            }
            return ex.Message;
        }
    }
}
