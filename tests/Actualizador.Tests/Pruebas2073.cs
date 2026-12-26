// Pruebas de la 2.0.73 (usuario, 26/12/2026 15:15, diagnóstico de pc6 con la 2.0.72: «hacé una auditoría y relevamiento full y corregí
// todos los bugs, no supongas nada»): los paquetes de Python no se instalaban nunca («No se llegó a instalar: su fuente terminó sin
// procesarla»), salían dos veces (Python 3.15 y 3.15t comparten la carpeta), quedaban «falló 2 veces» sin haberse intentado, el
// recordatorio los daba por actualizados y la revisión programada no leía la opción de Python.
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        const string Buscar2073 = "{\"python\": \"3.15.3\", \"pip\": \"26.3\", \"checked\": 1, \"rows\": [" +
            "{\"name\": \"pip\", \"installed\": \"26.3\", \"latest\": \"26.3.1\", \"target\": \"26.3.1\", \"blockers\": [], \"where\": \"c:\\\\program files\\\\python315\\\\lib\\\\site-packages\"}]," +
            "\"errors\": [], \"skipped\": []}";

        static List<PythonInstall> Pythons2073()
        {
            // Como en el equipo del usuario: la normal y la «free-threaded», en la misma carpeta (las dos registradas, la t primero).
            return PythonProvider.Select(new List<PythonInstall>
            {
                new PythonInstall { Tag = "3.15t", Dir = @"C:\Program Files\Python315", Exe = @"C:\Program Files\Python315\python3.15t.exe", Machine = true },
                new PythonInstall { Tag = "3.15", Dir = @"C:\Program Files\Python315", Exe = @"C:\Program Files\Python315\python.exe", Machine = true }
            }, delegate(string exe) { return true; });
        }

        static void TestPythonSeInstala2073()
        {
            // Cada fuente con la que se busca tiene que estar en el orden de instalación (la 2.0.72 sumó Python a la búsqueda y no ahí).
            var ids = new UpdateManager().ProviderIdsForTests;
            var orden = UpdateManager.InstallOrder(new List<UpdateCandidate>());
            foreach (string id in ids) Check(orden.Contains(id), "la fuente «" + id + "» se instala");
            Eq(WindowsUpdateProvider.ProviderId, orden[orden.Count - 1], "Windows Update va último");
            Check(orden.IndexOf(PythonProvider.ProviderId) > orden.IndexOf(WingetProvider.ProviderId) &&
                  orden.IndexOf(PythonProvider.ProviderId) < orden.IndexOf(CatalogDriverProvider.ProviderId), "Python, después de los programas y antes de los controladores");
            var rara = new UpdateCandidate { Name = "X", ProviderName = "fuente-nueva" };
            var orden2 = UpdateManager.InstallOrder(new List<UpdateCandidate> { rara });
            Check(orden2.Contains("fuente-nueva") && orden2.IndexOf("fuente-nueva") < orden2.IndexOf(WindowsUpdateProvider.ProviderId),
                  "una fuente que no está en la lista se instala igual (antes de Windows Update), no queda «sin procesar»");

            var pys = Pythons2073();
            Check(pys.Count == 2 && pys[0].Exe.EndsWith(@"\python.exe") && PythonProvider.IsFreeThreaded(pys[1]) && !PythonProvider.IsFreeThreaded(pys[0]),
                  "primero la Python normal y después la «t»: " + string.Join(", ", pys.ConvertAll(delegate(PythonInstall p) { return p.Tag; }).ToArray()));

            var oldInst = PythonProvider.InstallsForTests;
            var oldHelper = PythonProvider.HelperForTests;
            var oldSnap = RunningPrograms.SnapshotForTests;
            try
            {
                var pedidos = new List<string>();
                PythonProvider.InstallsForTests = Pythons2073;
                PythonProvider.HelperForTests = delegate(PythonInstall p, string modo, string[] args)
                {
                    pedidos.Add(p.Tag + " " + modo + " " + string.Join(" ", args));
                    return modo == "buscar" ? Buscar2073 : "{\"ok\": true, \"version\": \"" + args[1] + "\"}";
                };
                RunningPrograms.SnapshotForTests = delegate { return new List<RunningProcess>(); };
                var ctx = ContextoSimulado(true);
                var filas = new List<UpdateCandidate>();
                var notas = new List<string>();
                new PythonProvider().Scan(ctx, filas, notas);
                Check(filas.Count == 1 && filas[0].Name == "pip (paquete de Python 3.15)",
                      "pip una sola vez (las dos Python comparten site-packages): " + string.Join(", ", filas.ConvertAll(delegate(UpdateCandidate c) { return c.Name; }).ToArray()));
                Check(notas.Exists(delegate(string n) { return n.Contains("1 paquete compartido entre dos Python de la misma carpeta"); }), "y se dice: " + string.Join(" | ", notas.ToArray()));

                // De punta a punta, como «Actualizar seleccionadas» (la prueba de la 2.0.72 llamaba directo al proveedor y no lo vio).
                var man = new UpdateManager(new IUpdateProvider[] { new PythonProvider() });
                man.HistoryPath = "";
                man.RepeatUntilDone = false;
                var rep = UpdateSession.Create(ctx);
                rep.Updates.AddRange(filas);
                man.Install(ctx, rep, new List<UpdateCandidate>(filas), false, delegate(UpdateCandidate x) { });
                Check(filas[0].Status == UpdateStatus.Instalada && filas[0].InstalledVersion == "26.3.1", "pip 26.3 → 26.3.1 instalado: " + filas[0].Status + " · " + filas[0].Result);
                Check(pedidos.Contains("3.15 instalar pip 26.3.1 26.3"), "con la Python normal: " + string.Join(" | ", pedidos.ToArray()));
            }
            finally { PythonProvider.InstallsForTests = oldInst; PythonProvider.HelperForTests = oldHelper; RunningPrograms.SnapshotForTests = oldSnap; }

            // Sin «where» (no se sabe la carpeta), no se junta nada.
            var sinWhere = PythonProvider.ParseScan(Buscar2073.Replace(", \"where\": \"c:\\\\program files\\\\python315\\\\lib\\\\site-packages\"", ""));
            Check(sinWhere != null && sinWhere.Rows.Count == 1 && sinWhere.Rows[0].Where == "", "sin carpeta: vacía");
            var conWhere = PythonProvider.ParseScan(Buscar2073);
            Eq(@"c:\program files\python315\lib\site-packages", conWhere.Rows[0].Where, "la carpeta de cada paquete");

            string raiz = Raiz();
            if (raiz == null) return;
            string script = PythonProvider.HelperScript();
            Check(script.Contains("d.locate_file(\"\")") && script.Contains("\"where\": p[\"where\"]"), "el ayudante dice dónde está cada paquete");
            // El ayudante va en la línea de comandos cuando corre elevado (-c): Windows corta en 32767 caracteres.
            int largo = 80 + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(script)).Length;
            Check(largo < 30000, "el ayudante entra en la línea de comandos de Windows: " + largo + " caracteres");
        }

        static void TestFallasNoIntentadas2073()
        {
            var ahora = new DateTime(2026, 12, 26, 15, 20, 0);
            string sinProcesar = "No se llegó a instalar: su fuente terminó sin procesarla. Volvé a buscar actualizaciones y reintentá";
            var historial = new List<HistoryEntry>
            {
                Historia2028("Programas", "pip (paquete de Python 3.15)", "26.3.1", UpdateStatus.Fallida, ahora.AddMinutes(-7), sinProcesar),
                Historia2028("Programas", "pip (paquete de Python 3.15)", "26.3.1", UpdateStatus.Fallida, ahora.AddMinutes(-6), sinProcesar),
                Historia2028("Programas", "Zoom", "6.3", UpdateStatus.Fallida, ahora.AddMinutes(-7), "paquetes de Python no está disponible"),
                Historia2028("Programas", "Zoom", "6.3", UpdateStatus.Fallida, ahora.AddMinutes(-6), InstallTally.CancelledBeforeStart),
                Historia2028("Programas", "AIMP", "6.0", UpdateStatus.Fallida, ahora.AddMinutes(-7), "Código de salida 1603"),
                Historia2028("Programas", "AIMP", "6.0", UpdateStatus.Fallida, ahora.AddMinutes(-6), "Código de salida 1603"),
            };
            Check(!historial[0].Failed && !historial[2].Failed && !historial[3].Failed && historial[4].Failed, "lo que ni se intentó no cuenta como falla");
            Check(HistoryEntry.NotAttempted("La búsqueda anterior de winget todavía no terminó (se canceló, pero no se puede interrumpir): reintentá en unos minutos") &&
                  !HistoryEntry.NotAttempted("La instalación terminó sin informar el resultado. Volvé a buscar actualizaciones para ver si quedó") &&
                  !HistoryEntry.NotAttempted("pip: ERROR: no está disponible la versión"), "qué es «no se intentó»");
            var pip = Fila2028(UpdateKind.Programa, "pip (paquete de Python 3.15)", "26.3.1");
            var zoom = Fila2028(UpdateKind.Programa, "Zoom", "6.3");
            var aimp = Fila2028(UpdateKind.Programa, "AIMP", "6.0");
            RepeatGuard.Apply(new List<UpdateCandidate> { pip, zoom, aimp }, historial, ahora, delegate(DateTime d) { return false; });
            Check(pip.Recommended && !pip.ManualOnly && pip.Detail == "Detalle original.", "pip se vuelve a marcar sola (no «falló 2 veces»): " + pip.Detail);
            Check(zoom.Recommended && !zoom.ManualOnly, "lo cancelado o sin su fuente, igual");
            Check(!aimp.Recommended && aimp.ManualOnly && aimp.Detail.StartsWith("Falló 2 veces"), "lo que falló de verdad sigue sin marcarse sola: " + aimp.Detail);

            // Recordatorios: un paquete de Python no está en «Aplicaciones instaladas»: no se lo da por actualizado.
            var fila = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "pip (paquete de Python 3.15)", InstalledVersion = "26.3", AvailableVersion = "26.3.1", ProviderName = PythonProvider.ProviderId };
            var item = PendingItem.Of(fila);
            Check(!item.InRegistry && PendingItem.Of(Fila2028(UpdateKind.Programa, "VLC", "3.0.22")).InRegistry, "se sabe cuáles se ven en el registro");
            var desde = new DateTime(2026, 12, 26, 18, 0, 0, DateTimeKind.Utc);
            var programas = new List<InstalledProgram> { new InstalledProgram { Name = "Python 3.15.3 (64-bit)", Version = "3.15.3" } };
            Check(AutoUpdate.StillPending(new List<PendingItem> { item }, programas, new List<HistoryEntry>(), desde).Count == 1, "el paquete de Python se sigue recordando");
            var hecho = new List<HistoryEntry> { new HistoryEntry { When = desde.AddMinutes(5).ToLocalTime(), Name = "pip (paquete de Python 3.15)", StatusCode = UpdateStatus.Instalada.ToString() } };
            Check(AutoUpdate.StillPending(new List<PendingItem> { item }, programas, hecho, desde).Count == 0, "hasta que el historial dice que se actualizó");
        }

        static void TestOpcionesDelAviso2073()
        {
            string raiz = Raiz();
            if (raiz == null) return;
            string auto = Leer(raiz, "src/Actualizador.Aviso/Automatica.cs");
            string aviso = Leer(raiz, "src/Actualizador.Aviso/Program.cs");
            Check(auto.Contains("options.QueryPython = ReadOption(\"paquetesPython\") != \"false\";"), "la actualización automática respeta la opción de Python");
            Check(aviso.Contains("var options = SearchOptions();") && !aviso.Contains("options.QueryVendors = ReadOption("), "la revisión programada usa las mismas opciones (una sola copia)");
            string vp = Leer(raiz, "src/Actualizador.Engine/Updates/VendorProvider.cs");
            Check(!vp.Contains("la política de la empresa no permite consultar GitHub") && vp.Contains("GitHub está apagado (de fábrica desde la 2.0.72"),
                  "el registro no culpa a la política por GitHub apagado de fábrica");
            // 2.0.73: con Find (el catálogo combinado): antes de corregir su caché, después de una prueba con otra lista propia no la encontraba.
            SourceCatalog.Merge(new List<VendorCheck>());
            var node = VendorCatalog.Find("nodejs");
            Check(node != null && node.Processes.Length == 0, "Node.js: no se cierran todos los node.exe del equipo (otros programas traen el suyo), sólo lo de su carpeta: " +
                  (node == null ? "no está" : string.Join(",", node.Processes)));
        }

        static void Paquete2073(string site, string name, string version, string installer, string directUrl)
        {
            string d = Path.Combine(site, name + "-" + version + ".dist-info");
            Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(d, "METADATA"), "Metadata-Version: 2.1\nName: " + name + "\nVersion: " + version + "\nRequires-Dist: algo\n\nName: otro\n");
            if (installer != null) File.WriteAllText(Path.Combine(d, "INSTALLER"), installer + "\n");
            if (directUrl != null) File.WriteAllText(Path.Combine(d, "direct_url.json"), directUrl);
        }

        /// <summary>15:29, la computadora del cliente: en la cuenta de soporte sólo el Python Launcher; los paquetes, en otra cuenta o en un proyecto.</summary>
        static void TestPythonDeOtrasCuentas2073()
        {
            Eq("3.13", PythonElsewhere.TagOf("Python313"), "carpeta de python.org");
            Eq("3.13-32", PythonElsewhere.TagOf("Python313-32"), "la de 32 bits");
            Eq("3.14t", PythonElsewhere.TagOf("Python314t"), "la free-threaded");
            Eq("", PythonElsewhere.TagOf("Python"), "sin versión");
            Eq("3.12", PythonElsewhere.VenvTag("home = C:\\Python312\r\ninclude-system-site-packages = false\r\nversion = 3.12.1\r\n"), "pyvenv.cfg con version");
            Eq("3.11", PythonElsewhere.VenvTag("home = x\nversion_info = 3.11.4.final.0\n"), "pyvenv.cfg con version_info");
            Eq("Jinja2", PythonElsewhere.Field("Name: Jinja2\nVersion: 3.1.4\n\nName: otro", "Name"), "METADATA");
            Eq(null, PythonElsewhere.Field("Version: 1\n\nName: otro", "Name"), "sólo la cabecera");
            Eq("3.1.6", PythonElsewhere.Latest("{\"info\": {\"name\": \"Jinja2\", \"version\": \"3.1.6\"}, \"releases\": {}}"), "la última de PyPI");
            Check(PythonElsewhere.IsNewer("3.1.6", "3.1.4") && !PythonElsewhere.IsNewer("3.1.4", "3.1.4") && !PythonElsewhere.IsNewer("2.0.0", "2.0.0rc1") &&
                  !PythonElsewhere.IsNewer("1.0.post1", "1.0"), "sólo con números se compara (rc, post: no se arriesga)");

            string raiz = Path.Combine(Path.GetTempPath(), "pruebas2073-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var oldProfiles = PythonElsewhere.ProfilesForTests;
            var oldCurrent = PythonElsewhere.CurrentProfileForTests;
            var oldPyPI = PythonElsewhere.PyPIForTests;
            var oldInst = PythonProvider.InstallsForTests;
            try
            {
                string otra = Path.Combine(raiz, "Users", "aramirez"), mia = Path.Combine(raiz, "Users", "soportetecnico");
                string py313 = Path.Combine(otra, "AppData", "Local", "Programs", "Python", "Python313");
                string site = Path.Combine(py313, "Lib", "site-packages");
                Directory.CreateDirectory(site);
                File.WriteAllText(Path.Combine(py313, "python.exe"), "");
                Paquete2073(site, "Jinja2", "3.1.4", "pip", null);
                Paquete2073(site, "urllib3", "2.0.7", "pip", null);
                Paquete2073(site, "certifi", "2026.11.20", "pip", null);                   // al día
                Paquete2073(site, "raro", "1.0rc1", "pip", null);                           // preliminar: no se compara
                Paquete2073(site, "numpy", "1.26.0", "conda", null);                        // lo instaló conda
                Paquete2073(site, "miproyecto", "0.1", "pip", "{\"url\": \"file:///C:/proyectos/mio\", \"dir_info\": {\"editable\": true}}");
                Paquete2073(Path.Combine(otra, "AppData", "Roaming", "Python", "Python313", "site-packages"), "protobuf", "4.25.3", "pip", null);   // pip install --user
                string venv = Path.Combine(otra, "PycharmProjects", "tienda", ".venv");
                Directory.CreateDirectory(venv);
                File.WriteAllText(Path.Combine(venv, "pyvenv.cfg"), "home = C:\\Users\\aramirez\\AppData\\Local\\Programs\\Python\\Python312\nversion = 3.12.1\n");
                Paquete2073(Path.Combine(venv, "Lib", "site-packages"), "Flask", "2.0.0", "pip", null);
                // La Python de esta cuenta ya se revisa ejecutándola (está registrada): no se lee de nuevo. Sus proyectos, sí.
                string mia312 = Path.Combine(mia, "AppData", "Local", "Programs", "Python", "Python312");
                Directory.CreateDirectory(mia312);
                File.WriteAllText(Path.Combine(mia312, "python.exe"), "");
                Paquete2073(Path.Combine(mia312, "Lib", "site-packages"), "Jinja2", "3.0.0", "pip", null);
                string venvMio = Path.Combine(mia, "PycharmProjects", "web", "venv");
                Directory.CreateDirectory(venvMio);
                File.WriteAllText(Path.Combine(venvMio, "pyvenv.cfg"), "version_info = 3.11.4.final.0\n");
                Paquete2073(Path.Combine(venvMio, "Lib", "site-packages"), "Jinja2", "3.0.0", "pip", null);

                var halladas = PythonElsewhere.Find(new List<string> { otra, mia }, mia, new List<string>());
                Check(halladas.Count == 3, "la Python de la otra cuenta y los dos proyectos (la de esta cuenta no): " +
                      string.Join(", ", halladas.ConvertAll(delegate(ForeignPython f) { return f.Label; }).ToArray()));
                var p313 = halladas.Find(delegate(ForeignPython f) { return f.Project == null; });
                Check(p313 != null && p313.Tag == "3.13" && p313.Owner == "aramirez" && p313.Label == "Python 3.13 de la cuenta aramirez", "la Python: " + (p313 == null ? "" : p313.Label));
                var nombres = PythonElsewhere.Packages(p313).ConvertAll(delegate(StaticPackage x) { return x.Name + " " + x.Version; });
                Check(nombres.Count == 5 && nombres.Contains("protobuf 4.25.3") && !nombres.Contains("numpy 1.26.0") && !nombres.Contains("miproyecto 0.1"),
                      "sus paquetes, también los del usuario; sin los de conda ni los instalados desde una carpeta: " + string.Join(", ", nombres.ToArray()));
                Check(halladas.Exists(delegate(ForeignPython f) { return f.Project == "web" && f.Mine && f.Tag == "3.11" && f.Label == "entorno «web»"; }) &&
                      halladas.Exists(delegate(ForeignPython f) { return f.Project == "tienda" && !f.Mine && f.Label == "entorno «tienda» de la cuenta aramirez"; }), "los entornos de PyCharm");
                Check(PythonElsewhere.Find(new List<string> { otra }, mia, new List<string> { py313 + "\\" }).Count == 1, "lo que ya se revisó ejecutándolo no se repite");

                PythonElsewhere.ProfilesForTests = delegate { return new List<string> { otra, mia }; };
                PythonElsewhere.CurrentProfileForTests = mia;
                var ultimas = new Dictionary<string, string> { { "jinja2", "3.1.6" }, { "urllib3", "2.8.1" }, { "certifi", "2026.11.20" }, { "protobuf", "7.37.1" }, { "flask", "3.1.3" }, { "raro", "1.0" } };
                var consultas = new List<string>();
                PythonElsewhere.PyPIForTests = delegate(string n)
                {
                    lock (consultas) consultas.Add(n);
                    string v;
                    return ultimas.TryGetValue(PythonProvider.Canon(n), out v) ? "{\"info\": {\"version\": \"" + v + "\"}}" : null;
                };
                PythonProvider.InstallsForTests = delegate { return new List<PythonInstall>(); };
                var ctx = ContextoSimulado(true);
                var filas = new List<UpdateCandidate>();
                var notas = new List<string>();
                new PythonProvider().Scan(ctx, filas, notas);
                var vistas = filas.ConvertAll(delegate(UpdateCandidate c) { return c.Name + " " + c.InstalledVersion + "→" + c.AvailableVersion; });
                Check(filas.Count == 5 && vistas.Contains("Jinja2 (paquete de Python 3.13 de la cuenta aramirez) 3.1.4→3.1.6") && vistas.Contains("urllib3 (paquete de Python 3.13 de la cuenta aramirez) 2.0.7→2.8.1") &&
                      vistas.Contains("protobuf (paquete de Python 3.13 de la cuenta aramirez) 4.25.3→7.37.1") && vistas.Contains("Flask (paquete de entorno «tienda» de la cuenta aramirez) 2.0.0→3.1.3") &&
                      vistas.Contains("Jinja2 (paquete de entorno «web») 3.0.0→3.1.6"), "aparecen para actualizar: " + string.Join(" | ", vistas.ToArray()));
                Check(filas.TrueForAll(delegate(UpdateCandidate c) { return !c.Installable && !c.Recommended && c.Status == UpdateStatus.Disponible && c.ProviderName == PythonProvider.ProviderId; }),
                      "se muestran, pero no se instalan desde acá ni se marcan");
                Check(filas.TrueForAll(delegate(UpdateCandidate c) { return UpdateGroups.Of(c) == UpdateGroup.Opcional && !UpdateManager.CanInstall(c); }), "van a «Disponibles», sin casilla");
                var jinja = filas.Find(delegate(UpdateCandidate c) { return c.Name.StartsWith("Jinja2 (paquete de Python"); });
                Check(jinja.Detail.Contains("de la cuenta «aramirez»") && jinja.Detail.Contains("le daría el control del equipo") && jinja.Detail.Contains("-m pip install --upgrade \"Jinja2\"") &&
                      jinja.Detail.Contains("abrí Actualizador"), "explica por qué y cómo: " + jinja.Detail);
                var flask = filas.Find(delegate(UpdateCandidate c) { return c.Name.StartsWith("Flask"); });
                Check(flask.Detail.Contains("PyCharm") && flask.Detail.Contains("No se comprobó si la versión nueva es compatible"), "el del proyecto: " + flask.Detail);
                Check(consultas.Count == 6 && !consultas.Contains("numpy"), "a PyPI, una vez por paquete (Jinja2 está en dos lugares: una consulta): " + string.Join(", ", consultas.ToArray()));
                Check(notas.Exists(delegate(string n) { return n.StartsWith("Paquetes de Python que no se ejecutan desde acá") && n.Contains("5 paquetes con versión nueva"); }) &&
                      !notas.Exists(delegate(string n) { return n.Contains("no tiene ninguna Python registrada"); }), "y se dice en la búsqueda: " + string.Join(" | ", notas.ToArray()));

                // Ninguna Python en ningún lado: se dice (antes, nada).
                PythonElsewhere.ProfilesForTests = delegate { return new List<string>(); };
                notas.Clear(); filas.Clear();
                new PythonProvider().Scan(ctx, filas, notas);
                Check(filas.Count == 0 && notas.Exists(delegate(string n) { return n.StartsWith("Paquetes de Python: esta cuenta no tiene ninguna Python registrada"); }), "sin ninguna Python, se avisa");
            }
            finally
            {
                PythonElsewhere.ProfilesForTests = oldProfiles; PythonElsewhere.CurrentProfileForTests = oldCurrent; PythonElsewhere.PyPIForTests = oldPyPI;
                PythonProvider.InstallsForTests = oldInst;
                try { Directory.Delete(raiz, true); } catch { }
            }
        }

        /// <summary>15:29: www.millenniumit.com tardaba y cortaba: 44 s de 50 s de búsqueda, en cada vuelta.</summary>
        static void TestServidorQueCorta2073()
        {
            string viejo = UnresponsiveHosts.PathForTests;
            int pausa = Http.GetRetryPauseMs, lento = Http.SlowCutMs;
            string f = Path.Combine(Path.GetTempPath(), "hosts2073-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".txt");
            try
            {
                UnresponsiveHosts.PathForTests = f;
                UnresponsiveHosts.ResetForTests();
                Http.GetRetryPauseMs = 0;
                Http.SlowCutMs = 0;
                var esperas = new List<int>();
                Func<int, string> corta = delegate(int t) { esperas.Add(t); throw new HttpFailureException("se cortó la conexión con www.millenniumit.com", null, 0, WebExceptionStatus.ReceiveFailure, true); };
                try { Http.WithRetriesForTests("https://www.millenniumit.com/", 12000, corta); } catch (HttpFailureException) { }
                Check(esperas.Count == 2 && esperas[0] == 12000, "la primera vez, con su reintento y la espera completa: " + string.Join(",", esperas.ConvertAll(delegate(int x) { return x.ToString(); }).ToArray()));
                Check(UnresponsiveHosts.IsRecent("www.millenniumit.com") && !UnresponsiveHosts.IsKnown("www.millenniumit.com"), "se recuerda por un rato (no como «un día sin responder»)");
                esperas.Clear();
                string msg = null;
                try { Http.WithRetriesForTests("https://www.millenniumit.com/otra", 12000, corta); } catch (HttpFailureException hf) { msg = hf.Message; }
                Check(esperas.Count == 1 && esperas[0] == UnresponsiveHosts.QuickTimeoutMs && msg.Contains("se consultó una sola vez"),
                      "después (el reintento de las páginas, la vuelta 2): una sola vez y 5 s: " + esperas.Count + " · " + msg);
                Check(Http.WithRetriesForTests("https://www.millenniumit.com/", 12000, delegate(int t) { return "ok"; }) == "ok" && !UnresponsiveHosts.IsRecent("www.millenniumit.com"),
                      "si responde, se olvida");
                // Un corte rápido (sin esperar) no lo marca: es un corte común, se reintenta como siempre.
                Http.SlowCutMs = 60000;
                esperas.Clear();
                try { Http.WithRetriesForTests("https://www.otro-sitio.com/", 12000, corta); } catch (HttpFailureException) { }
                Check(!UnresponsiveHosts.IsRecent("www.otro-sitio.com"), "un corte al instante no cuenta");
                // La fuente oficial de un fabricante, nunca.
                Http.SlowCutMs = 0;
                UnresponsiveHosts.Protect("www.aimp.ru");
                try { Http.WithRetriesForTests("https://www.aimp.ru/", 12000, corta); } catch (HttpFailureException) { }
                esperas.Clear();
                try { Http.WithRetriesForTests("https://www.aimp.ru/", 12000, corta); } catch (HttpFailureException) { }
                Check(!UnresponsiveHosts.IsRecent("www.aimp.ru") && esperas.Count == 2, "la de un fabricante sigue con la espera completa y su reintento");
            }
            finally
            {
                Http.GetRetryPauseMs = pausa; Http.SlowCutMs = lento;
                UnresponsiveHosts.PathForTests = viejo;
                UnresponsiveHosts.ResetForTests();
                try { File.Delete(f); } catch { }
            }
        }

        /// <summary>15:29: Android Studio (winget no lo actualiza) y GnuPG de 32 bits se volvían a intentar solos; Android Studio bajaba 1,4 GB cada vez.</summary>
        static void TestFallasQueSeRepiten2073()
        {
            var ahora = new DateTime(2026, 12, 26, 15, 30, 0);
            string android = WingetProvider.Describe(0x8A150114);
            Check(android.StartsWith("El paquete no admite actualización directa") && android.Contains("desde el propio programa"), "qué hacer: " + android);
            var historial = new List<HistoryEntry>
            {
                Historia2028("Programas", "Android Studio", "2026.2.3.7", UpdateStatus.Fallida, ahora.AddMinutes(-5), android + " — El paquete no se puede actualizar con WinGet."),
                Historia2028("Programas", "GNU Privacy Guard", "2.5.24", UpdateStatus.Fallida, ahora.AddMinutes(-5), "winget no publica la 2.5.24 para 32 bits, que es lo que está instalado. Instalar la de 64 bits encima dejaría dos copias"),
                Historia2028("Programas", "Zoom", "7.3", UpdateStatus.Fallida, ahora.AddMinutes(-5), "Se cortó la conexión durante la descarga"),
            };
            var studio = Fila2028(UpdateKind.Programa, "Android Studio", "2026.2.3.7");
            var gpg = Fila2028(UpdateKind.Programa, "GNU Privacy Guard", "2.5.24");
            var zoom = Fila2028(UpdateKind.Programa, "Zoom", "7.3");
            RepeatGuard.Apply(new List<UpdateCandidate> { studio, gpg, zoom }, historial, ahora, delegate(DateTime d) { return false; });
            Check(!studio.Recommended && studio.ManualOnly && studio.Detail.Contains("se repite igual cada vez"), "Android Studio: con una vez alcanza, no se marca sola: " + studio.Detail);
            Check(!gpg.Recommended && gpg.ManualOnly, "GnuPG de 32 bits, igual");
            Check(zoom.Recommended && !zoom.ManualOnly && zoom.Detail.StartsWith("La vez anterior"), "un corte de la descarga sí se reintenta: " + zoom.Detail);
        }

        static void TestVersion2073()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.73") >= 0, "Actualizador 2.0.73 o posterior: " + AppInfo.Version);
        }
    }
}
