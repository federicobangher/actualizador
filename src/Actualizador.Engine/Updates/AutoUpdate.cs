// 2.0.66: actualización automática al iniciar Windows. Pedido del usuario (25/12/2026): «que el programa se ejecute cuando inicia
// Windows, haga el escaneo solo y actualice automáticamente las actualizaciones de Windows, los navegadores web y 7-Zip, solo eso; en
// Opciones, para poder elegir si uno quiere o no; y que salga una notificación cada 30 minutos recordando que hay otros programas por
// actualizar». Una tarea del Programador de tareas abre Actualizador.Aviso.exe --automatica al iniciar la sesión, como administrador
// (sin preguntar: la registró la ventana, que ya es de administrador). Instala sólo lo elegido; lo demás queda para la ventana y se
// recuerda junto al reloj. Nunca reinicia el equipo ni cierra programas abiertos.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Actualizador.Core;
using Actualizador.Inventory;

namespace Actualizador.Updates
{
    /// <summary>Qué se actualiza solo al iniciar Windows (opciones de la ventana, en opciones.json).</summary>
    public sealed class AutoUpdateSettings
    {
        // 2.0.68: Microsoft Office (todas las versiones) en lugar de 7-Zip. Pedido del usuario (25/12/2026): «7-Zip no hace falta, que diga
        // Microsoft Office todas las versiones y que también lo actualice».
        public bool Windows = true, Browsers = true, Office = true;
        /// <summary>Cada cuántos minutos se recuerda lo que queda por actualizar (0: nunca).</summary>
        public int ReminderMinutes = AutoUpdate.DefaultReminderMinutes;

        public bool AnyCategory { get { return Windows || Browsers || Office; } }

        /// <summary>Lo guardado (claves de opciones.json); lo que falta o no se entiende queda como de fábrica.</summary>
        public static AutoUpdateSettings From(Func<string, string> read)
        {
            var s = new AutoUpdateSettings();
            if (read == null) return s;
            s.Windows = read("autoWindows") != "false";
            s.Browsers = read("autoNavegadores") != "false";
            s.Office = read("autoOffice") != "false";      // «auto7zip» (2.0.66 y 2.0.67) ya no se usa
            int m;
            string raw = read("recordatorioMinutos");
            if (raw != null && int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out m)) s.ReminderMinutes = AutoUpdate.ClampReminder(m);
            return s;
        }

        /// <summary>Qué se actualiza, en palabras («Windows, los navegadores y Office»).</summary>
        public string Describe()
        {
            var parts = new List<string>();
            if (Windows) parts.Add("Windows");
            if (Browsers) parts.Add("los navegadores");
            if (Office) parts.Add("Office");
            if (parts.Count == 0) return "nada";
            if (parts.Count == 1) return parts[0];
            return string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " y " + parts[parts.Count - 1];
        }
    }

    /// <summary>Un elemento que quedó por actualizar (para recordarlo cada tanto).</summary>
    public sealed class PendingItem
    {
        public string Name = "";
        public UpdateKind Kind;
        public string Installed = "";
        public string Available = "";
        /// <summary>
        /// 2.0.73: ¿se puede comprobar en «Aplicaciones instaladas»? Un paquete de Python no está ahí: se lo daba por actualizado en el
        /// primer recordatorio y no se recordaba más. Esos siguen hasta que el historial diga que se actualizaron.
        /// </summary>
        public bool InRegistry = true;

        public static PendingItem Of(UpdateCandidate c)
        {
            var p = new PendingItem();
            p.Name = c.Name ?? "";
            p.Kind = c.Kind;
            p.Installed = c.InstalledVersion ?? "";
            p.Available = c.AvailableVersion ?? "";
            p.InRegistry = c.ProviderName != PythonProvider.ProviderId;
            return p;
        }
    }

    public static class AutoUpdate
    {
        public const string Argument = "--automatica";
        public const int DefaultReminderMinutes = 30;
        public const int MinReminderMinutes = 10, MaxReminderMinutes = 480;
        /// <summary>
        /// Espera después de iniciar la sesión: que Windows termine de arrancar antes de buscar. 2.0.67: un minuto (era dos): con dos,
        /// el usuario reiniciaba, no veía nada, abría la ventana y la actualización automática quedaba sin hacer nada.
        /// </summary>
        public const int LogonDelaySeconds = 60;
        /// <summary>Una sola actualización automática por sesión.</summary>
        public const string MutexName = "Local\\Actualizador.Automatica";

        /// <summary>
        /// 2.0.69: si la actualización automática empezó hace menos que esto, la revisión programada no repite la búsqueda. Pedido del
        /// usuario (26/12/2026): «inicié Windows y está ejecutado 2 veces»: la revisión diaria de las 7:00, perdida con el equipo apagado,
        /// corrió al iniciar la sesión, dos minutos después de la automática: dos íconos y dos avisos de lo mismo.
        /// </summary>
        public static readonly TimeSpan ReviewSkipWindow = TimeSpan.FromHours(12);

        static string MarkPath { get { return Path.Combine(AppInfo.DataDirectory, "automatica.json"); } }

        /// <summary>2.0.69: anota cuándo empezó (la lee la revisión programada, que corre sin elevar con la misma cuenta).</summary>
        public static void MarkStarted(DateTime utc)
        {
            try
            {
                Directory.CreateDirectory(AppInfo.DataDirectory);
                File.WriteAllText(MarkPath, "{\"inicio\": \"" + utc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture) + "\"}\r\n");
            }
            catch (Exception ex) { Log.Quiet("Actualización automática (anotar el inicio)", ex); }
        }

        /// <summary>Cuándo empezó la última actualización automática (UTC); null si nunca o no se puede leer.</summary>
        public static DateTime? LastStartUtc()
        {
            try { return File.Exists(MarkPath) ? ParseMark(File.ReadAllText(MarkPath)) : null; }
            catch (Exception ex) { Log.Quiet("Actualización automática (leer el inicio)", ex); return null; }
        }

        public static DateTime? ParseMark(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            var m = Regex.Match(text, "\"inicio\"\\s*:\\s*\"([^\"]+)\"", RegexOptions.CultureInvariant);
            DateTime d;
            if (!m.Success || !DateTime.TryParse(m.Groups[1].Value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d)) return null;
            return d.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : d.ToUniversalTime();
        }

        static void ClearMark()
        {
            try { if (File.Exists(MarkPath)) File.Delete(MarkPath); } catch (Exception ex) { Log.Quiet("Actualización automática (borrar el inicio)", ex); }
        }

        /// <summary>
        /// 2.0.69: ¿la revisión programada se saltea? Sí, si la actualización automática empezó en las últimas 12 horas: ya buscó (o está
        /// buscando), instaló lo suyo y recuerda lo demás. null: la revisión sigue.
        /// </summary>
        public static string ReviewSkipReason(DateTime? lastStartUtc, DateTime nowUtc)
        {
            if (lastStartUtc == null) return null;
            TimeSpan age = nowUtc - lastStartUtc.Value;
            if (age < TimeSpan.FromMinutes(-5) || age > ReviewSkipWindow) return null;   // reloj cambiado o hace mucho
            int minutes = Math.Max(0, (int)age.TotalMinutes);
            return "la actualización automática empezó " + (minutes < 1 ? "recién" : "hace " + Fmt.Plural(minutes, "minuto", "minutos")) +
                   " (busca, instala lo suyo y recuerda lo demás)";
        }

        // ------------------------------------------------------------------ 2.0.78: una búsqueda por día

        // Pedido del usuario (27/12/2026, con un video): «cada vez que abro el programa busca actualizaciones; eso sólo tiene que hacerlo 1 vez
        // por día cuando se inicia, si no vuelve lenta la computadora; tiene que buscar una vez al día y sí ir avisando si hay actualizaciones;
        // las que tiene que actualizar de forma automática son las de Windows, Office y todos los navegadores web».
        // La actualización automática anota el resultado de su búsqueda (cuándo terminó y qué quedó por actualizar). En los inicios de Windows
        // siguientes del mismo día no vuelve a buscar: sigue recordando lo que quedó. La ventana, abierta desde el aviso, muestra ese resultado
        // y no busca hasta que se toca «Buscar actualizaciones».

        /// <summary>«automatica» (al iniciar Windows) o «programada» (la revisión programada): cada una anota el suyo.</summary>
        public const string ViaAutomatic = "automatica", ViaScheduled = "programada";

        static string ResultPath(string via) { return Path.Combine(AppInfo.DataDirectory, (via == ViaScheduled ? ViaScheduled : ViaAutomatic) + "-resultado.json"); }

        /// <summary>Sólo para las pruebas: la carpeta donde se anotan los resultados.</summary>
        internal static string ResultFolderForTests;

        /// <summary>El resultado de la última búsqueda automática que terminó.</summary>
        public sealed class DayResult
        {
            public DateTime SearchedUtc;
            public int Installed;
            public List<PendingItem> Pending = new List<PendingItem>();

            public DateTime SearchedLocal { get { return SearchedUtc.ToLocalTime(); } }
            public bool IsToday(DateTime nowLocal) { return SearchedLocal.Date == nowLocal.Date && SearchedLocal <= nowLocal.AddMinutes(5); }
        }

        public static string SerializeResult(DayResult r)
        {
            var d = new Dictionary<string, object>();
            d["buscado"] = r.SearchedUtc.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture);
            d["instaladas"] = r.Installed;
            var list = new List<object>();
            foreach (var p in r.Pending)
            {
                var o = new Dictionary<string, object>();
                o["nombre"] = p.Name ?? "";
                o["tipo"] = p.Kind.ToString();
                o["instalada"] = p.Installed ?? "";
                o["disponible"] = p.Available ?? "";
                o["registro"] = p.InRegistry;
                list.Add(o);
            }
            d["pendientes"] = list;
            return Json.Serialize(d);
        }

        public static DayResult ParseResult(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            try
            {
                var root = Json.Parse(text);
                DateTime d;
                string when = Json.Str(root, "buscado");
                if (when == null || !DateTime.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out d)) return null;
                var r = new DayResult { SearchedUtc = d.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : d.ToUniversalTime() };
                int n;
                if (int.TryParse(Json.Str(root, "instaladas") ?? "0", NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) r.Installed = Math.Max(0, n);
                var list = Json.List(root, "pendientes");
                if (list != null)
                    foreach (var o in list)
                    {
                        string name = Json.Str(o, "nombre");
                        if (string.IsNullOrEmpty(name) || name.Length > 300) continue;
                        if (IsStoreAllApps(null, name)) continue;   // 2.0.79: anotada por la 2.0.78; no es algo pendiente
                        UpdateKind kind;
                        if (!Enum.TryParse(Json.Str(o, "tipo") ?? "", out kind)) kind = UpdateKind.Programa;
                        r.Pending.Add(new PendingItem
                        {
                            Name = name, Kind = kind, Installed = Json.Str(o, "instalada") ?? "", Available = Json.Str(o, "disponible") ?? "",
                            InRegistry = Json.Str(o, "registro") != "false"
                        });
                        if (r.Pending.Count >= 500) break;
                    }
                return r;
            }
            catch (Exception ex) { Log.Quiet("Resultado de la actualización automática", ex); return null; }
        }

        static string FileOf(string via)
        {
            return ResultFolderForTests != null ? Path.Combine(ResultFolderForTests, Path.GetFileName(ResultPath(via))) : ResultPath(via);
        }

        /// <summary>Anota el resultado de una búsqueda que terminó (<paramref name="via"/>: <see cref="ViaAutomatic"/> o <see cref="ViaScheduled"/>).</summary>
        public static void SaveResult(string via, DateTime searchedUtc, int installed, List<PendingItem> pending)
        {
            try
            {
                string file = FileOf(via);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                var r = new DayResult { SearchedUtc = searchedUtc, Installed = installed };
                if (pending != null) r.Pending.AddRange(pending);
                string tmp = file + ".tmp";
                File.WriteAllText(tmp, SerializeResult(r));
                if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
            }
            catch (Exception ex) { Log.Quiet("Búsqueda " + via + " (anotar el resultado)", ex); }
        }

        /// <summary>Lo que sigue pendiente se vuelve a anotar (sin cambiar cuándo se buscó).</summary>
        public static void UpdatePending(string via, List<PendingItem> pending)
        {
            var r = LoadResult(via);
            if (r != null) SaveResult(via, r.SearchedUtc, r.Installed, pending);
        }

        public static DayResult LoadResult(string via)
        {
            try { string file = FileOf(via); return File.Exists(file) ? ParseResult(File.ReadAllText(file)) : null; }
            catch (Exception ex) { Log.Quiet("Búsqueda " + via + " (leer el resultado)", ex); return null; }
        }

        /// <summary>El resultado de hoy de esa búsqueda, o null si hoy todavía no terminó ninguna.</summary>
        public static DayResult TodayResult(string via, DateTime nowLocal)
        {
            var r = LoadResult(via);
            return r != null && r.IsToday(nowLocal) ? r : null;
        }

        /// <summary>El más nuevo de hoy entre la actualización automática y la revisión programada (para la ventana).</summary>
        public static DayResult NewestToday(DateTime nowLocal)
        {
            var a = TodayResult(ViaAutomatic, nowLocal);
            var b = TodayResult(ViaScheduled, nowLocal);
            if (a == null) return b;
            if (b == null) return a;
            return b.SearchedUtc > a.SearchedUtc ? b : a;
        }

        /// <summary>
        /// 2.0.78: por qué la revisión programada no busca hoy: la actualización automática ya buscó hoy (una búsqueda por día). null si no.
        /// </summary>
        public static string ReviewSkipToday(DateTime nowLocal)
        {
            var r = TodayResult(ViaAutomatic, nowLocal);
            return r == null ? null : "la actualización automática ya buscó hoy a las " + r.SearchedLocal.ToString("HH:mm", CultureInfo.InvariantCulture) + " (se busca una vez por día)";
        }

        /// <summary>El encabezado de la ventana antes de buscar, con el resultado de hoy (o null si no hay).</summary>
        public static void WindowSummary(DayResult r, out string title, out string sub)
        {
            title = sub = null;
            if (r == null) return;
            string at = "Búsqueda de hoy a las " + r.SearchedLocal.ToString("HH:mm", CultureInfo.InvariantCulture) + ": ";
            string solos = r.Installed <= 0 ? "" : r.Installed == 1 ? "se actualizó 1 sola" : "se actualizaron " + r.Installed + " solas";
            if (r.Pending.Count == 0)
            {
                title = "Todo está al día ✓";
                sub = at + "todo al día" + (solos.Length > 0 ? "; " + solos : "") + ". Actualizador vuelve a buscar solo mañana, al iniciar Windows. " +
                      "Para buscar de nuevo ahora, tocá «Buscar actualizaciones».";
                return;
            }
            title = r.Pending.Count == 1 ? "Queda 1 por actualizar" : "Quedan " + r.Pending.Count + " por actualizar";
            var names = new List<string>();
            foreach (var p in r.Pending) { if (names.Count == 6) break; names.Add(p.Name); }
            sub = at + Fmt.JoinY(names) + (r.Pending.Count > names.Count ? " y " + (r.Pending.Count - names.Count) + " más" : "") + "." +
                  (solos.Length > 0 ? " Además " + solos + "." : "") +
                  " La lista está abajo. Para actualizarlas, tocá «Buscar actualizaciones» (abrir la ventana no busca: se busca sola una vez por día, al iniciar Windows).";
        }

        /// <summary>2.0.67: con la ventana abierta se espera a que se cierre (no se instala a la par); como mucho esto.</summary>
        public static readonly TimeSpan MaxWaitForWindow = TimeSpan.FromHours(10);
        const int TASK_CREATE_OR_UPDATE = 6, TASK_LOGON_INTERACTIVE_TOKEN = 3;

        public static int ClampReminder(int minutes)
        {
            if (minutes <= 0) return 0;
            return Math.Max(MinReminderMinutes, Math.Min(MaxReminderMinutes, minutes));
        }

        public static string TaskName(string userName)
        {
            string u = Fmt.SafeFileName(string.IsNullOrEmpty(userName) ? "usuario" : userName).Replace("\\", "_");
            return "Actualizador - Actualización automática (" + u + ")";
        }

        public static string CurrentTaskName { get { return TaskName(Environment.UserName); } }

        // ------------------------------------------------------------------ Qué se instala solo

        static readonly string[] BrowserIds =
        {
            "Google.Chrome", "Microsoft.Edge", "Mozilla.Firefox", "Brave.Brave", "Opera.Opera", "Vivaldi.Vivaldi", "LibreWolf.LibreWolf",
            "Waterfox.Waterfox", "Hibbiki.Chromium", "TorProject.TorBrowser", "Ablaze.Floorp", "Zen-Team.Zen-Browser"
        };
        static readonly string[] NotBrowserIds = { "Google.ChromeRemoteDesktop", "Microsoft.EdgeWebView2", "Google.Chrome.Remote", "Microsoft.EdgeDriver", "Google.ChromeDriver" };
        static readonly Regex BrowserName = new Regex(@"^(Google Chrome|Microsoft Edge|Mozilla Firefox|Firefox|Brave|Opera( GX)?( Stable)?|Vivaldi|LibreWolf|Waterfox|Tor Browser|Chromium|Floorp|Zen Browser)\b",
                                                      RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex NotBrowserName = new Regex(@"WebView2|Remote Desktop|Update Health|Escritorio remoto", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>¿Es un navegador web? Los que revisa Actualizador directo con cada fabricante, y los demás por su identificador o nombre.</summary>
        public static bool IsBrowser(UpdateCandidate c)
        {
            if (c == null || c.Kind != UpdateKind.Programa) return false;
            if (c.ProviderName == BrowserProvider.ProviderId) return true;
            string id = c.Identifier ?? "", name = (c.Name ?? "").Trim();
            foreach (string n in NotBrowserIds) if (id.StartsWith(n, StringComparison.OrdinalIgnoreCase)) return false;
            if (NotBrowserName.IsMatch(name)) return false;
            // «Opera.OperaGX», «Google.Chrome.Canary», «Mozilla.Firefox.ESR», «Microsoft.Edge.Beta»: el identificador empieza igual.
            foreach (string b in BrowserIds)
                if (id.StartsWith(b, StringComparison.OrdinalIgnoreCase)) return true;
            return BrowserName.IsMatch(name);
        }

        /// <summary>Títulos de Microsoft Update de Office instalado con MSI (2007–2016) y de sus programas.</summary>
        static readonly Regex OfficeTitle = new Regex(@"\bMicrosoft (Office|Word|Excel|PowerPoint|Outlook|Access|Publisher|OneNote|Visio|Project|InfoPath|Lync|" +
                                                      @"Skype (for Business|Empresarial)|SharePoint Designer|Office Web Components)\b",
                                                      RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// 2.0.68: ¿es Microsoft Office? De todas las versiones: «Hacer clic y ejecutar» (Microsoft 365, 2016–2024, con su actualizador
        /// propio: la fila «fabricante:office», o la de winget), los parches de Office instalado con MSI (2007–2016, por Microsoft Update)
        /// y la fila que activa Microsoft Update, sin la cual Office MSI no recibe parches.
        /// </summary>
        public static bool IsOffice(UpdateCandidate c)
        {
            if (c == null) return false;
            string id = c.Identifier ?? "";
            if (c.Kind == UpdateKind.Programa)
                return id.Equals("fabricante:office", StringComparison.OrdinalIgnoreCase) || id.StartsWith("Microsoft.Office", StringComparison.OrdinalIgnoreCase);
            if (c.Kind != UpdateKind.WindowsUpdate) return false;
            if (id.Equals("microsoft-update", StringComparison.OrdinalIgnoreCase)) return true;
            if (string.Equals(c.Source, "Microsoft Update", StringComparison.OrdinalIgnoreCase)) return true;
            return OfficeTitle.IsMatch(c.Name ?? "");
        }

        /// <summary>¿Es Office «Hacer clic y ejecutar» (lo que se instala al final: si Word está abierto, espera)?</summary>
        public static bool IsOfficeProgram(UpdateCandidate c)
        {
            return c != null && c.Kind == UpdateKind.Programa && IsOffice(c);
        }

        /// <summary>¿Es una actualización de Windows Update (no un controlador, no una versión preliminar opcional, no de Office)?</summary>
        public static bool IsWindowsUpdate(UpdateCandidate c)
        {
            return c != null && c.Kind == UpdateKind.WindowsUpdate && !IsOffice(c);
        }

        /// <summary>
        /// Lo que se instala solo: disponible, recomendado (no lo opcional ni las versiones preliminares), instalable sin abrir una página,
        /// no ignorado, no marcado «sólo a mano» (ya falló o se repite) y de una de las categorías elegidas.
        /// </summary>
        public static List<UpdateCandidate> SelectAutomatic(IEnumerable<UpdateCandidate> items, AutoUpdateSettings s)
        {
            var list = new List<UpdateCandidate>();
            if (items == null || s == null) return list;
            foreach (var c in items)
            {
                if (c == null || c.Status != UpdateStatus.Disponible || !c.Recommended || c.ManualOnly || c.IgnoredBy != null) continue;
                if (!UpdateManager.CanInstall(c) || c.ProviderName == SiteProvider.ProviderId) continue;
                if ((s.Windows && IsWindowsUpdate(c)) || (s.Browsers && IsBrowser(c)) || (s.Office && IsOffice(c))) list.Add(c);
            }
            return list;
        }

        /// <summary>Lo que queda por actualizar (lo de «Para actualizar» en la ventana), sin lo que se acaba de instalar bien.</summary>
        public static List<PendingItem> Remaining(IEnumerable<UpdateCandidate> items)
        {
            var list = new List<PendingItem>();
            if (items == null) return list;
            foreach (var c in items)
                if (c != null && !IsStoreAllApps(c.Identifier, c.Name) && UpdateGroups.Of(c) == UpdateGroup.ParaActualizar && UpdateGroups.IsPending(c))
                    list.Add(PendingItem.Of(c));
            return list;
        }

        /// <summary>
        /// 2.0.79: «Todas las apps de Microsoft Store» no es algo por actualizar: es la fila que le pide a la Store que busque sola, y figura
        /// siempre. Contada como pendiente, la ventana decía «Queda 1 por actualizar» sin nada que mostrar y el aviso recordaba cada media
        /// hora algo que no existe.
        /// </summary>
        public static bool IsStoreAllApps(string identifier, string name)
        {
            if (identifier == StoreProvider.AllAppsId) return true;
            return (name ?? "").Trim().StartsWith("Todas las apps de Microsoft Store", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 2.0.79: lo de hoy sin lo que ya se actualizó (historial) ni lo que ya tiene la versión nueva (registro de Windows): lo que muestra
        /// la ventana antes de buscar. null si hoy no se buscó.
        /// </summary>
        public static DayResult StillPendingToday(DayResult r, List<InstalledProgram> programs, List<HistoryEntry> history)
        {
            if (r == null) return null;
            return new DayResult { SearchedUtc = r.SearchedUtc, Installed = r.Installed, Pending = StillPending(r.Pending, programs, history, r.SearchedUtc) };
        }

        /// <summary>2.0.79: lo que quedó, una línea por elemento («•  Nombre:  instalada → disponible»), para la ventana antes de buscar.</summary>
        public static string PendingLines(List<PendingItem> pending, int max)
        {
            if (pending == null || pending.Count == 0) return "";
            var lines = new List<string>();
            foreach (var p in pending)
            {
                if (lines.Count >= Math.Max(1, max)) break;
                string inst = (p.Installed ?? "").Trim(), avail = (p.Available ?? "").Trim();
                string ver = inst.Length > 0 && avail.Length > 0 ? inst + " → " + avail : avail.Length > 0 ? "versión " + avail : "";
                lines.Add("•  " + p.Name + (ver.Length > 0 ? ":  " + ver : ""));
            }
            if (pending.Count > lines.Count) lines.Add("… y " + (pending.Count - lines.Count) + " más");
            return string.Join("\r\n", lines.ToArray());
        }

        // ------------------------------------------------------------------ Recordatorios

        /// <summary>
        /// Lo que sigue pendiente: sale lo que se instaló bien después de <paramref name="sinceUtc"/> (historial: la ventana o la consola) y
        /// los programas que ya tienen la versión ofrecida o se desinstalaron (registro de Windows, leído en el momento: no hace falta buscar).
        /// </summary>
        public static List<PendingItem> StillPending(List<PendingItem> items, List<InstalledProgram> programs, List<HistoryEntry> history, DateTime sinceUtc)
        {
            var left = new List<PendingItem>();
            if (items == null) return left;
            var done = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (history != null)
                foreach (var h in history)
                    if (h != null && h.Succeeded && h.When.ToUniversalTime() >= sinceUtc && !string.IsNullOrEmpty(h.Name)) done.Add(h.Name.Trim());
            foreach (var it in items)
            {
                if (done.Contains(it.Name.Trim())) continue;
                if (it.Kind == UpdateKind.Programa && it.InRegistry && programs != null && programs.Count > 0 && Resolved(it, programs)) continue;
                left.Add(it);
            }
            return left;
        }

        /// <summary>
        /// ¿El programa ya tiene la versión ofrecida (o ya no está)? Por su nombre en «Aplicaciones instaladas». Si el nombre lleva la
        /// versión («7-Zip 25.01 (x64)»), al actualizarse cambia: se busca también con la versión nueva en su lugar.
        /// </summary>
        static bool Resolved(PendingItem it, List<InstalledProgram> programs)
        {
            string name = BaseName(it.Name);
            bool versionInName = it.Installed.Length > 0 && name.IndexOf(it.Installed, StringComparison.OrdinalIgnoreCase) >= 0;
            var found = FindByName(programs, name);
            if (found.Count > 0)
                return it.Available.Length > 0 && found.TrueForAll(delegate(InstalledProgram p) { return VersionUtil.Compare(p.Version ?? "", it.Available) >= 0; });
            if (!versionInName) return true;        // ya no está instalado: no hay nada que recordar
            if (it.Available.Length == 0) return false;
            string renamed = Regex.Replace(name, Regex.Escape(it.Installed), it.Available.Replace("$", "$$"), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return FindByName(programs, renamed).Count > 0;
        }

        static List<InstalledProgram> FindByName(List<InstalledProgram> programs, string name)
        {
            return programs.FindAll(delegate(InstalledProgram p) { return p != null && string.Equals(BaseName(p.Name), name, StringComparison.OrdinalIgnoreCase); });
        }

        /// <summary>El nombre sin « (usuario)» (lo agrega Actualizador a los navegadores de la cuenta).</summary>
        static string BaseName(string name)
        {
            string n = (name ?? "").Trim();
            if (n.EndsWith(" (usuario)", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 10).Trim();
            return n;
        }

        /// <summary>«Quedan 5 por actualizar: AIMP, VLC media player, Zoom y 2 más.»</summary>
        public static string ReminderText(List<PendingItem> items)
        {
            if (items == null || items.Count == 0) return "Todo al día.";
            var names = new List<string>();
            for (int i = 0; i < items.Count && i < 3; i++) names.Add(items[i].Name);
            string list = string.Join(", ", names.ToArray());
            if (items.Count > 3) list += " y " + (items.Count - 3) + " más";
            return (items.Count == 1 ? "Queda 1 por actualizar: " : "Quedan " + items.Count + " por actualizar: ") + list + ". Tocá para abrir Actualizador.";
        }

        public static string ReminderTitle(List<PendingItem> items)
        {
            int n = items == null ? 0 : items.Count;
            return n == 1 ? "Actualizador: queda 1 actualización" : "Actualizador: quedan " + n + " actualizaciones";
        }

        /// <summary>Lo que se hizo solo, para el aviso: título y texto. <paramref name="categories"/>: lo elegido, en palabras.</summary>
        /// <summary>
        /// 2.0.67: el aviso al empezar. Pedido del usuario (25/12/2026): «cuando le pongo para que inicie cuando arranca Windows no
        /// arranca»: arrancaba (los registros lo muestran), pero en silencio (el ícono queda escondido junto al reloj en Windows 11 y sólo
        /// avisaba al terminar, si había algo). Ahora avisa al empezar, y si la ventana está abierta, que espera a que se cierre.
        /// </summary>
        public static void StartNotice(AutoUpdateSettings settings, bool windowOpen, out string title, out string text)
        {
            string what = settings == null ? "lo elegido" : "las de " + settings.Describe();
            if (windowOpen)
            {
                title = "Actualizador: actualización automática en espera";
                text = "Cuando cierres la ventana de Actualizador se buscan e instalan solas " + what + " (sin reiniciar ni cerrar programas).";
            }
            else
            {
                title = "Actualizador está buscando actualizaciones";
                text = "Actualización automática: instala solas " + what + ", sin reiniciar ni cerrar programas. Te avisa acá cuando termine.";
            }
        }

        public static void Summary(List<UpdateCandidate> tried, List<PendingItem> left, string categories, out string title, out string text)
        {
            var ok = new List<string>();
            var failed = new List<string>();
            int windows = 0;
            bool reboot = false, office = false, officeAtClose = false;
            if (tried != null)
                foreach (var c in tried)
                {
                    if (c.Status == UpdateStatus.Instalada || c.Status == UpdateStatus.RequiereReinicio)
                    {
                        if (c.Status == UpdateStatus.RequiereReinicio) reboot = true;
                        // 2.0.68: los parches de Office (Microsoft Update) se cuentan como «Office», no como actualizaciones de Windows.
                        if (IsOffice(c)) { if (!office) ok.Add("Office"); office = true; }
                        else if (c.Kind == UpdateKind.WindowsUpdate) windows++;
                        else ok.Add(ShortName(c.Name));
                    }
                    else if (c.Status == UpdateStatus.Pendiente && IsOfficeProgram(c)) officeAtClose = true;
                    else if (c.Status == UpdateStatus.Fallida || c.Status == UpdateStatus.Error || c.Status == UpdateStatus.Disponible) failed.Add(ShortName(c.Name));
                }
            if (windows > 0) ok.Insert(0, windows == 1 ? "1 actualización de Windows" : windows + " actualizaciones de Windows");
            bool others = left != null && left.Count > 0;
            title = ok.Count > 0 ? "Actualizador actualizó " + Join(ok) : failed.Count > 0 ? "Actualizador no pudo actualizar todo"
                  : officeAtClose ? "Actualizador: Office se instala al cerrar sus programas" : others ? ReminderTitle(left) : "Actualizador: todo al día";
            var sb = new StringBuilder();
            if (failed.Count > 0) sb.Append("No se pudo: ").Append(Join(failed)).Append(". ");
            if (officeAtClose) sb.Append("Office se termina de actualizar cuando cierres Word, Excel, Outlook y los demás programas de Office. ");
            if (reboot) sb.Append("Reiniciá el equipo para terminar. ");
            if (ok.Count == 0 && failed.Count == 0 && !officeAtClose && !string.IsNullOrEmpty(categories))
                sb.Append(char.ToUpperInvariant(categories[0])).Append(categories.Substring(1))
                  .Append(categories.Contains(" y ") || categories.StartsWith("los ", StringComparison.Ordinal) ? " están al día. " : " está al día. ");
            if (others) sb.Append(ReminderText(left));
            else if (ok.Count > 0 || failed.Count > 0) sb.Append("No queda nada más por actualizar.");
            text = sb.ToString().Trim();
        }

        static string ShortName(string name)
        {
            string n = Regex.Replace(name ?? "", @"\s*\((x64|x86|arm64|64-bit|32-bit|usuario)[^)]*\)", "", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant).Trim();
            n = Regex.Replace(n, @"\s+\d+(\.\d+)+\s*$", "").Trim();      // «7-Zip 25.01» → «7-Zip»
            return n.Length > 0 ? n : (name ?? "");
        }

        static string Join(List<string> parts)
        {
            if (parts.Count == 1) return parts[0];
            if (parts.Count <= 4) return string.Join(", ", parts.GetRange(0, parts.Count - 1).ToArray()) + " y " + parts[parts.Count - 1];
            return string.Join(", ", parts.GetRange(0, 3).ToArray()) + " y " + (parts.Count - 3) + " más";
        }

        // ------------------------------------------------------------------ La tarea al iniciar la sesión

        /// <summary>
        /// 2.0.67: si la ventana se abrió como administrador con OTRA cuenta (una cuenta sin permisos a la que Windows le pidió la
        /// contraseña de un administrador), la tarea quedaría para esa otra cuenta y nunca correría al iniciar esta sesión. null si es
        /// la misma cuenta o no se puede saber.
        /// </summary>
        public static string OtherAccount(string processUser, string sessionUser)
        {
            if (string.IsNullOrEmpty(processUser) || string.IsNullOrEmpty(sessionUser)) return null;
            if (string.Equals(processUser.Trim(), sessionUser.Trim(), StringComparison.OrdinalIgnoreCase)) return null;
            // Sin dominio de un lado («Pc6» y «PC6\Pc6»): se compara sólo el nombre.
            string a = processUser.Substring(processUser.LastIndexOf('\\') + 1), b = sessionUser.Substring(sessionUser.LastIndexOf('\\') + 1);
            if ((processUser.IndexOf('\\') < 0 || sessionUser.IndexOf('\\') < 0) && string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return null;
            return "Actualizador está abierto como administrador con otra cuenta (" + processUser + ") y la sesión es de " + sessionUser + ": la actualización " +
                   "automática quedaría para " + processUser + " y no correría al iniciar esta sesión. Para usarla, iniciá sesión con una cuenta de administrador " +
                   "(Windows Update y los navegadores necesitan permisos de administrador para instalarse solos).";
        }

        /// <summary>La cuenta de la sesión de Windows donde corre este programa («EQUIPO\usuario»); null si no se puede saber.</summary>
        public static string SessionUser()
        {
            if (!OsInfo.Detect().IsWindows) return null;
            try
            {
                string user = SessionInfo(WTSUserName), domain = SessionInfo(WTSDomainName);
                if (string.IsNullOrEmpty(user)) return null;
                return string.IsNullOrEmpty(domain) ? user : domain + "\\" + user;
            }
            catch (Exception ex) { Log.Quiet("Cuenta de la sesión", ex); return null; }
        }

        const int WTSUserName = 5, WTSDomainName = 7;
        static readonly IntPtr WTS_CURRENT_SERVER_HANDLE = IntPtr.Zero;
        const int WTS_CURRENT_SESSION = -1;

        [DllImport("wtsapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool WTSQuerySessionInformationW(IntPtr server, int sessionId, int infoClass, out IntPtr buffer, out int bytes);
        [DllImport("wtsapi32.dll")]
        static extern void WTSFreeMemory(IntPtr memory);

        static string SessionInfo(int infoClass)
        {
            IntPtr buffer; int bytes;
            if (!WTSQuerySessionInformationW(WTS_CURRENT_SERVER_HANDLE, WTS_CURRENT_SESSION, infoClass, out buffer, out bytes) || buffer == IntPtr.Zero) return null;
            try { return Marshal.PtrToStringUni(buffer); }
            finally { WTSFreeMemory(buffer); }
        }

        static string ProcessUser()
        {
            try { using (var id = WindowsIdentity.GetCurrent()) return id.Name; } catch { return null; }
        }

        /// <summary>
        /// 2.0.67: ¿la tarea guardada es de una versión anterior (otra espera al iniciar la sesión, otro ejecutable u otros
        /// argumentos)? Entonces la ventana la vuelve a guardar sola, sin que haya que desactivarla y activarla.
        /// </summary>
        public static bool NeedsRefresh(string taskXml, string exePath)
        {
            if (string.IsNullOrEmpty(taskXml)) return false;
            // El Programador de tareas puede devolver la espera con otra forma (PT60S o PT1M): se compara lo que dura.
            string delay = XmlValue(taskXml, "Delay");
            TimeSpan d;
            try { d = delay == null ? TimeSpan.Zero : System.Xml.XmlConvert.ToTimeSpan(delay); }
            catch (FormatException) { return true; }
            if (d != TimeSpan.FromSeconds(LogonDelaySeconds)) return true;
            if (!string.Equals(XmlValue(taskXml, "Arguments"), Argument, StringComparison.Ordinal)) return true;
            string command = XmlValue(taskXml, "Command");
            if (!string.IsNullOrEmpty(exePath) && !string.Equals((command ?? "").Trim('"'), exePath, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        static string XmlValue(string xml, string element)
        {
            var m = Regex.Match(xml, "<" + element + ">([^<]*)</" + element + ">", RegexOptions.CultureInvariant);
            return m.Success ? System.Net.WebUtility.HtmlDecode(m.Groups[1].Value).Trim() : null;
        }

        /// <summary>
        /// 2.0.67: lo llama la ventana al abrirse (en segundo plano): si la actualización automática está activada con una tarea de una
        /// versión anterior, la actualiza. Nunca la activa si no lo estaba.
        /// </summary>
        public static void RefreshIfOutdated()
        {
            try
            {
                if (!OsInfo.Detect().IsWindows || AppInfo.IsPortable || !OsInfo.IsAdministrator()) return;
                object t;
                try { t = Com.Call(Folder(), "GetTask", CurrentTaskName); }
                catch { return; }   // no está activada
                if (!Convert.ToBoolean(Com.Get(t, "Enabled"), CultureInfo.InvariantCulture)) return;
                string xml = Convert.ToString(Com.Get(t, "Xml"), CultureInfo.InvariantCulture);
                if (!NeedsRefresh(xml, ScheduledReview.AvisoPath)) return;
                string err = Register();
                Log.Info(err == null ? "Actualización automática: la tarea era de una versión anterior; se actualizó (un minuto después de iniciar la sesión)."
                                     : "Actualización automática: no se pudo actualizar la tarea de la versión anterior: " + err);
            }
            catch (Exception ex) { Log.Quiet("Actualización automática (revisar la tarea)", ex); }
        }

        /// <summary>
        /// La tarea (esquema 1.2): al iniciar la sesión de <paramref name="userName"/>, con <see cref="LogonDelaySeconds"/> de espera,
        /// como administrador (HighestAvailable: sin preguntar, porque la registra un administrador), una sola a la vez, hasta 12 horas
        /// (lo que dura recordando), con prioridad baja.
        /// </summary>
        public static string TaskXml(string exePath, string userSid, string userName)
        {
            if (string.IsNullOrEmpty(exePath)) throw new ArgumentException("ruta vacía", "exePath");
            var x = new StringBuilder();
            x.Append("<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n");
            x.Append("<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n");
            x.Append("  <RegistrationInfo>\r\n");
            x.Append("    <Author>").Append(E(AppInfo.Name)).Append("</Author>\r\n");
            x.Append("    <Description>").Append(E("Al iniciar la sesión busca actualizaciones e instala solas las elegidas (Windows, navegadores, Office). " +
                     "No reinicia el equipo ni cierra programas. Se configura en Actualizador › Opciones › Actualizaciones.")).Append("</Description>\r\n");
            x.Append("  </RegistrationInfo>\r\n");
            x.Append("  <Triggers>\r\n    <LogonTrigger>\r\n      <Enabled>true</Enabled>\r\n");
            if (!string.IsNullOrEmpty(userName)) x.Append("      <UserId>").Append(E(userName)).Append("</UserId>\r\n");
            x.Append("      <Delay>PT").Append(LogonDelaySeconds).Append("S</Delay>\r\n");
            x.Append("    </LogonTrigger>\r\n  </Triggers>\r\n");
            x.Append("  <Principals>\r\n    <Principal id=\"Author\">\r\n");
            if (!string.IsNullOrEmpty(userSid)) x.Append("      <UserId>").Append(E(userSid)).Append("</UserId>\r\n");
            x.Append("      <LogonType>InteractiveToken</LogonType>\r\n      <RunLevel>HighestAvailable</RunLevel>\r\n");
            x.Append("    </Principal>\r\n  </Principals>\r\n");
            x.Append("  <Settings>\r\n");
            x.Append("    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n");
            x.Append("    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n");
            x.Append("    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n");
            x.Append("    <AllowHardTerminate>true</AllowHardTerminate>\r\n");
            x.Append("    <StartWhenAvailable>false</StartWhenAvailable>\r\n");
            x.Append("    <RunOnlyIfNetworkAvailable>false</RunOnlyIfNetworkAvailable>\r\n");
            x.Append("    <IdleSettings>\r\n      <StopOnIdleEnd>false</StopOnIdleEnd>\r\n      <RestartOnIdle>false</RestartOnIdle>\r\n    </IdleSettings>\r\n");
            x.Append("    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n");
            x.Append("    <Enabled>true</Enabled>\r\n");
            x.Append("    <Hidden>false</Hidden>\r\n");
            x.Append("    <RunOnlyIfIdle>false</RunOnlyIfIdle>\r\n");
            x.Append("    <WakeToRun>false</WakeToRun>\r\n");
            x.Append("    <ExecutionTimeLimit>PT12H</ExecutionTimeLimit>\r\n");
            x.Append("    <Priority>7</Priority>\r\n");
            x.Append("  </Settings>\r\n");
            x.Append("  <Actions Context=\"Author\">\r\n    <Exec>\r\n");
            x.Append("      <Command>").Append(E(exePath)).Append("</Command>\r\n");
            x.Append("      <Arguments>").Append(Argument).Append("</Arguments>\r\n");
            int slash = exePath.LastIndexOfAny(new[] { '\\', '/' });
            string dir = slash > 0 ? exePath.Substring(0, slash) : "";
            if (!string.IsNullOrEmpty(dir)) x.Append("      <WorkingDirectory>").Append(E(dir)).Append("</WorkingDirectory>\r\n");
            x.Append("    </Exec>\r\n  </Actions>\r\n</Task>\r\n");
            return x.ToString();
        }

        static string E(string s) { return SecurityElement.Escape(s ?? "") ?? ""; }

        /// <summary>¿Por qué no se puede activar desde acá? null si se puede.</summary>
        public static string Unavailable(OsInfo os, bool portable, bool admin)
        {
            if (portable) return "La versión portable no se ejecuta sola al iniciar Windows: la tarea quedaría apuntando a esta carpeta, que la próxima vez " +
                                 "puede no estar en el equipo. Para usarla, instalá Actualizador (Instalar.cmd de la entrega común).";
            string why = ScheduledReview.Unavailable(os, false);
            if (why != null) return why.Replace("La revisión programada", "La actualización automática");
            if (!admin) return "Para actualizar solo al iniciar Windows, Actualizador tiene que estar abierto como administrador.";
            return null;
        }

        static object Folder()
        {
            object svc = Com.Create("Schedule.Service");
            Com.Call(svc, "Connect");
            return Com.Call(svc, "GetFolder", "\\");
        }

        /// <summary>Crea o actualiza la tarea del usuario actual. Devuelve null si salió bien; si no, el motivo.</summary>
        public static string Register()
        {
            string why = Unavailable(OsInfo.Detect(), AppInfo.IsPortable, OsInfo.IsAdministrator()) ?? OtherAccount(ProcessUser(), SessionUser());
            if (why != null) return why;
            try
            {
                string sid, name;
                using (var id = WindowsIdentity.GetCurrent()) { sid = id.User != null ? id.User.Value : null; name = id.Name; }
                string xml = TaskXml(ScheduledReview.AvisoPath, sid, name);
                Com.Call(Folder(), "RegisterTask", CurrentTaskName, xml, TASK_CREATE_OR_UPDATE, null, null, TASK_LOGON_INTERACTIVE_TOKEN, null);
                Log.Info("Actualización automática al iniciar Windows: activada (tarea «" + CurrentTaskName + "», " + ScheduledReview.AvisoPath + ")");
                return null;
            }
            catch (Exception ex)
            {
                Log.Warn("No se pudo activar la actualización automática: " + ex.Message);
                return ScheduledReview.Describe(ex);
            }
        }

        /// <summary>Borra la tarea del usuario actual (si no existe, no es un error).</summary>
        public static string Unregister()
        {
            try
            {
                Com.Call(Folder(), "DeleteTask", CurrentTaskName, 0);
                ClearMark();    // 2.0.69: desactivada, la revisión programada ya no se saltea por ella
                Log.Info("Actualización automática al iniciar Windows: desactivada.");
                return null;
            }
            catch (Exception ex)
            {
                if (ScheduledReview.NotFound(ex)) return null;
                Log.Warn("No se pudo desactivar la actualización automática: " + ex.Message);
                return ScheduledReview.Describe(ex);
            }
        }

        /// <summary>¿Está activada (existe la tarea del usuario actual y está habilitada)? false si no se puede saber.</summary>
        public static bool IsRegistered()
        {
            if (!OsInfo.Detect().IsWindows) return false;
            try
            {
                object t = Com.Call(Folder(), "GetTask", CurrentTaskName);
                return Convert.ToBoolean(Com.Get(t, "Enabled"), CultureInfo.InvariantCulture);
            }
            catch { return false; }
        }
    }
}
