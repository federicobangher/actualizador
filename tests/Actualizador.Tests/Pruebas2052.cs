// Pruebas de la 2.0.52. Pedido del usuario (01/12/2026, con la captura de AIMP 5.40.2714 cuyo propio buscador de actualizaciones fallaba):
// «varias veces no me detectó ese programa y sí hay actualizaciones; siempre hay que hacer 2 veces la búsqueda porque no reconoce todo la
// primera vez; tendría que hacer todo de una sola vez; optimizá las instalaciones: con 40 actualizaciones pendientes tardó casi 2 horas».
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        // La página de descargas de AIMP del 01/12/2026: estable 5.40.2731 y una RC de la 6.00 con ARM.
        const string PaginaAimp2052 =
            "<h2>Stable release (Windows)</h2>" +
            "<table><tr><td><b>AIMP v5.40.2731</b><small>Release date: 12.11.2026 Targets to: Desktop</small></td></tr></table>" +
            "<div>Architecture: x86 / x86-64. Required: Windows Vista or newer</div>" +
            "<h4>32-bit</h4><div>File Size: 17.7 MB</div><div>MD5: 1f8785dd1e9071e0a5f78aece13bc981</div>" +
            "<div>SHA256: b330d0faca482f43d09bc29596dbe5c3903221cf15dde62ba8ebaa10ec336d32</div>" +
            "<a class=\"btn\" href=\"https://aimp.ru/?do=download.file&amp;id=4\">Download (17.7 MB)</a>" +
            "<a href=\"https://aimp.ru/?do=download.file&amp;id=8\">Download build without the installer</a>" +
            "<h4>64-bit</h4><div>File Size: 21.0 MB</div><div>MD5: 86157617b6cdba26f1ac01753808b602</div>" +
            "<div>SHA256: 715b781bd09e08c059ce0495a3a3f2ba540f35168c95cc1ec928f93340140e4b</div><i>Plugins from old versions will not work</i>" +
            "<a class=\"btn\" href=\"https://aimp.ru/?do=download.file&amp;id=3\">Download (21.0 MB)</a>" +
            "<a href=\"https://aimp.ru/?do=download.file&amp;id=31\">Download build without the installer</a>" +
            "<h2>Beta version (RC)</h2>" +
            "<table><tr><td><b>AIMP v6.00.3098 RC 1</b><small>Release date: 30.11.2026</small></td></tr></table>" +
            "<div>Architecture: x86 / x86-64 / arm64ec.</div><div>This is test version of the application, it may contain a lot of bugs!</div>" +
            "<h4>64-bit</h4><div>File Size: 21.7 MB</div><div>SHA256: da605526463e3b9a77d27787a34c8a19d4f6e844b22b10423c29fc8996563179</div>" +
            "<a class=\"btn\" href=\"https://aimp.ru/?do=download.file&amp;id=21\">Download (21.7 MB)</a>" +
            "<h4>ARM</h4><div>File Size: 23.8 MB</div><div>SHA256: 67a375a984dd2f58a18e04193dffa2596e07f62fd9649c8e36617ffca6e9b0b3</div>" +
            "<a class=\"btn\" href=\"https://aimp.ru/?do=download.file&amp;id=39\">Download (23.8 MB)</a>";

        static InstalledProgram Aimp2052(string version)
        {
            var p = Registro(Uninst + "AIMP", "AIMP", version, "AIMP DevTeam", @"C:\Program Files\AIMP\", "\"C:\\Program Files\\AIMP\\Uninstall.exe\"", null, null, false);
            p.DisplayIcon = @"C:\Program Files\AIMP\AIMP.exe";
            return p;
        }

        static HttpFailureException NoRespondio2052(string host)
        {
            return new HttpFailureException(host + " no respondió en 20 s", null, 0, WebExceptionStatus.Timeout, true);
        }

        static void TestPaginaAimpActual2052()
        {
            var aimp = VendorCatalog.Match("AIMP");
            Eq("5.40.2731", VendorCatalog.ParseLatest(aimp, PaginaAimp2052), "la estable de hoy, no la RC");
            var dl = VendorCatalog.ParseDownloads(PaginaAimp2052);
            var d64 = VendorCatalog.Pick(dl, "5.40.2731", "x64");
            Check(d64 != null && d64.Id == "3" && d64.Sha256 == "715b781bd09e08c059ce0495a3a3f2ba540f35168c95cc1ec928f93340140e4b", "64 bits: el instalador id 3 con su SHA-256");
            Check(VendorCatalog.Pick(dl, "6.00.3098", "x64") == null && !dl.Exists(delegate(VendorDownload d) { return d.Id == "21" || d.Id == "39"; }), "nada de la RC");
            Check(aimp.MirrorUrls.Length == 1 && aimp.MirrorUrls[0] == "https://aimp.ru/?do=download&os=windows" && aimp.Allows(new Uri(aimp.MirrorUrls[0])),
                  "la misma página sin «www», permitida");
        }

        /// <summary>La captura: AIMP 5.40.2714 instalado y www.aimp.ru sin responder la primera vez.</summary>
        static void TestAimpSeReintenta2052()
        {
            var oldFetch = VendorProvider.FetchForTests;
            int oldPause = VendorProvider.RetryPauseMs;
            try
            {
                VendorProvider.RetryPauseMs = 1;
                // 1) www.aimp.ru no responde la primera vez; al reintentar, sí.
                var pedidos = new List<string>();
                VendorProvider.FetchForTests = delegate(string u)
                {
                    pedidos.Add(u);
                    if (u == "https://www.aimp.ru/?do=download&os=windows")
                    {
                        if (pedidos.FindAll(delegate(string x) { return x == u; }).Count == 1) throw NoRespondio2052("www.aimp.ru");
                        return PaginaAimp2052;
                    }
                    if (u == "https://aimp.ru/?do=download&os=windows") throw NoRespondio2052("aimp.ru");
                    return null;
                };
                var output = new List<UpdateCandidate>();
                new VendorProvider().Scan(ContextoSimulado(true, Aimp2052("5.40.2714")), output, new List<string>());
                var row = output.Find(delegate(UpdateCandidate x) { return x.Name == "AIMP"; });
                Check(row != null && row.Status == UpdateStatus.Disponible && row.AvailableVersion == "5.40.2731" && row.Installable,
                      "en la MISMA búsqueda: disponible la 5.40.2731 (" + (row != null ? row.Status + " " + row.AvailableVersion + " " + row.Detail : "sin fila") + ")");
                Eq(3, pedidos.FindAll(delegate(string x) { return x.Contains("aimp.ru"); }).Count, "www, la dirección alternativa y el reintento: " + string.Join(" | ", pedidos.ToArray()));

                // 2) www.aimp.ru no responde nunca, aimp.ru sí: se lee de ahí.
                pedidos.Clear();
                VendorProvider.FetchForTests = delegate(string u)
                {
                    pedidos.Add(u);
                    if (u == "https://www.aimp.ru/?do=download&os=windows") throw NoRespondio2052("www.aimp.ru");
                    return u == "https://aimp.ru/?do=download&os=windows" ? PaginaAimp2052 : null;
                };
                output.Clear();
                new VendorProvider().Scan(ContextoSimulado(true, Aimp2052("5.40.2714")), output, new List<string>());
                row = output.Find(delegate(UpdateCandidate x) { return x.Name == "AIMP"; });
                Check(row != null && row.Status == UpdateStatus.Disponible && row.AvailableVersion == "5.40.2731", "con la dirección alternativa");

                // 3) Una falla que no es pasajera (certificado): no se repite.
                pedidos.Clear();
                VendorProvider.FetchForTests = delegate(string u)
                {
                    pedidos.Add(u);
                    if (u.Contains("aimp.ru")) throw new HttpFailureException("el certificado HTTPS de www.aimp.ru no es de confianza", null, 0, WebExceptionStatus.TrustFailure, false);
                    return null;
                };
                output.Clear();
                new VendorProvider().Scan(ContextoSimulado(true, Aimp2052("5.40.2714")), output, new List<string>());
                row = output.Find(delegate(UpdateCandidate x) { return x.Name == "AIMP"; });
                Check(row != null && row.Status == UpdateStatus.Error, "sigue con error");
                Eq(2, pedidos.FindAll(delegate(string x) { return x.Contains("aimp.ru"); }).Count, "una vez cada dirección, sin reintento: " + string.Join(" | ", pedidos.ToArray()));
            }
            finally { VendorProvider.FetchForTests = oldFetch; VendorProvider.RetryPauseMs = oldPause; }
        }

        /// <summary>Sin la página oficial, lo que winget da «Al día» no se muestra como al día.</summary>
        static void TestSinPaginaOficialNoEsAlDia2052()
        {
            var plan = new VendorPlan();
            plan.Check = VendorCatalog.Match("AIMP");
            plan.Latest = "www.aimp.ru no respondió en 20 s";
            var fab = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "AIMP", InstalledVersion = "5.40.2714", Status = UpdateStatus.Error, ProviderName = VendorProvider.ProviderId, ProviderTag = plan };
            plan.Programs.Add(Aimp2052("5.40.2714"));
            var wg = FilaWinget("AIMP", "AIMP.AIMP", "5.40.2714", "");
            wg.Status = UpdateStatus.AlDia; wg.Installable = false; wg.Detail = "Coincide con la última versión publicada en winget.";
            var all = new List<UpdateCandidate> { fab, wg };
            UpdateManager.DeduplicateVendor(all);
            Check(all.Count == 1 && all[0] == wg, "queda la fila de winget (la del fabricante con error sobra)");
            Check(wg.Status == UpdateStatus.NoVerificable && !wg.Recommended, "pero NO «Al día»: " + wg.Status);
            Check(wg.Detail.Contains("No se pudo leer la página oficial de AIMP (aimp.ru)") && wg.Detail.Contains("no respondió") && wg.Detail.Contains("puede ir atrasado"),
                  "dice por qué: " + wg.Detail);
            Check(wg.OfficialSourceError != null, "y queda anotado");
            // La explicación genérica de «sin verificar» no la pisa.
            ProgramHints.Annotate(all, new List<InstalledProgram> { Aimp2052("5.40.2714") });
            Check(wg.Detail.Contains("No se pudo leer la página oficial de AIMP"), "las pistas de «sin verificar» no la reemplazan: " + wg.Detail);

            // Lo que winget sí ofrece para actualizar sigue igual.
            var fab2 = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "AIMP", InstalledVersion = "5.40.2714", Status = UpdateStatus.Error, ProviderName = VendorProvider.ProviderId, ProviderTag = plan };
            var wg2 = FilaWinget("AIMP", "AIMP.AIMP", "5.40.2714", "5.40.2731");
            var all2 = new List<UpdateCandidate> { fab2, wg2 };
            UpdateManager.DeduplicateVendor(all2);
            Check(all2.Count == 1 && wg2.Status == UpdateStatus.Disponible && wg2.Installable, "winget con versión nueva: sigue disponible");
        }

        static void TestServidoresLentosPorDias2052()
        {
            string viejo = UnresponsiveHosts.PathForTests;
            string f = Path.Combine(Path.GetTempPath(), "act2052-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                UnresponsiveHosts.PathForTests = f;
                UnresponsiveHosts.ResetForTests();
                UnresponsiveHosts.Mark("www.aimp.ru");
                Check(UnresponsiveHosts.IsKnown("www.aimp.ru") && !UnresponsiveHosts.IsQuick("www.aimp.ru"), "una búsqueda sin respuesta: se anota, pero sigue con la espera completa");
                UnresponsiveHosts.Mark("www.aimp.ru");
                Eq(1, UnresponsiveHosts.Strikes("www.aimp.ru"), "el mismo día cuenta una vez");
                // Ayer también: dos días distintos → espera corta.
                File.WriteAllText(f, "go.acdsystems.com " + DateTime.UtcNow.AddDays(-1).ToString("yyyy-MM-dd") + " 1\r\nviejo.example " + DateTime.UtcNow.ToString("yyyy-MM-dd") + "\r\n");
                UnresponsiveHosts.ResetForTests();
                Check(!UnresponsiveHosts.IsQuick("go.acdsystems.com"), "un día: todavía no");
                UnresponsiveHosts.Mark("go.acdsystems.com");
                Check(UnresponsiveHosts.IsQuick("go.acdsystems.com") && UnresponsiveHosts.Strikes("go.acdsystems.com") == 2, "dos días distintos: una sola consulta con 5 s");
                Check(UnresponsiveHosts.IsKnown("viejo.example") && UnresponsiveHosts.Strikes("viejo.example") == 1, "lo anotado por la 2.0.47 (sin cuenta) vale un día");
                UnresponsiveHosts.ResetForTests();
                Check(UnresponsiveHosts.IsQuick("go.acdsystems.com"), "se guarda en el archivo (" + File.ReadAllText(f).Replace("\r\n", " | ") + ")");
                // La fuente oficial de un fabricante: nunca con la espera corta.
                UnresponsiveHosts.Protect("go.acdsystems.com");
                Check(!UnresponsiveHosts.IsQuick("go.acdsystems.com") && UnresponsiveHosts.IsKnown("go.acdsystems.com"), "protegida: espera completa");
                UnresponsiveHosts.Clear("go.acdsystems.com");
                Check(!UnresponsiveHosts.IsKnown("go.acdsystems.com"), "cuando responde, se olvida");
                Check(UnresponsiveHosts.QuickAfterDays == 2, "dos días");
                string raiz = Raiz();
                if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
                string http = Leer(raiz, "src/Actualizador.Engine/Updates/Http.cs");
                // 2.0.73: también si no respondió dos veces hace un rato (IsRecent, sólo en memoria).
                Check(http.Contains("bool knownSlow = UnresponsiveHosts.IsQuick(host) || recent;") && http.Contains("bool recent = UnresponsiveHosts.IsRecent(host);"),
                      "la consulta usa la espera corta sólo si corresponde");
                Check(http.Contains("else if (UnresponsiveHosts.IsKnown(host)) UnresponsiveHosts.Clear(host);"), "si responde con la espera completa, también se olvida");
                string vp = Leer(raiz, "src/Actualizador.Engine/Updates/VendorProvider.cs");
                Check(vp.Contains("ProtectSources(check);"), "las fuentes de los fabricantes se protegen al consultarlas");
            }
            finally
            {
                UnresponsiveHosts.PathForTests = viejo;
                UnresponsiveHosts.ResetForTests();
                try { File.Delete(f); } catch { }
            }
        }

        static void TestFallaPasajera2052()
        {
            Check(Http.IsTransient(NoRespondio2052("x.example")), "no respondió a tiempo: pasajera");
            Check(Http.IsTransient(new InvalidOperationException("envuelta", NoRespondio2052("x.example"))), "también envuelta (fabricantes)");
            Check(Http.IsTransient(new HttpFailureException("x respondió 503", null, 503, WebExceptionStatus.ProtocolError, true)), "503: pasajera");
            Check(!Http.IsTransient(new HttpFailureException("x respondió 404", null, 404, WebExceptionStatus.ProtocolError, false)), "404: no");
            Check(!Http.IsTransient(new HttpFailureException("certificado", null, 0, WebExceptionStatus.TrustFailure, false)), "certificado: no");
            Check(!Http.IsTransient(new InvalidOperationException("la página cambió")), "otra cosa: no");
            Check(Http.IsTransient(new TimeoutException()), "TimeoutException: sí");
        }

        /// <summary>Páginas oficiales: la que no respondió se vuelve a leer en la misma búsqueda.</summary>
        static void TestPaginasOficialesSeReintentan2052()
        {
            var oldFetch = SiteVersions.FetchForTests;
            var oldSources = SiteVersions.SourcesForTests;
            try
            {
                SiteVersions.SourcesForTests = new SourceList();
                int gom = 0;
                SiteVersions.FetchForTests = delegate(string u)
                {
                    if (u.Contains("gomlab")) { gom++; if (gom == 1) throw NoRespondio2052("www.gomlab.com"); return "<p>GOM Player 2.3.123 (2026-10-13)</p>"; }
                    return null;
                };
                var p = Gom("2.3.121.5401"); p.InfoUrl = "https://www.gomlab.com/";
                var fila = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "GOM Player", InstalledVersion = "2.3.121.5401", Status = UpdateStatus.AlDia, ProviderName = WingetProvider.ProviderId, ProviderTag = new WingetRow() };
                var filas = new List<UpdateCandidate> { fila };
                SiteVersions.Resolve(ContextoSimulado(true), filas, new List<InstalledProgram> { p }, new List<string>());
                Check(fila.Status == UpdateStatus.Disponible && fila.AvailableVersion == "2.3.123", "GOM: no respondió y se leyó al reintentar (" + fila.Status + " " + fila.AvailableVersion + ")");
                Eq(2, gom, "dos lecturas");
            }
            finally { SiteVersions.FetchForTests = oldFetch; SiteVersions.SourcesForTests = oldSources; }
        }

        static void TestOrigenQueFalla2052()
        {
            Func<string, ProcResult> s = delegate(string o) { return Salida(0, o); };
            Eq("winget", WingetProvider.FailedSource(s("Error al intentar actualizar el origen: winget\r\nNombre  Id  Versión")), "castellano: no se pudo actualizar");
            Eq("msstore", WingetProvider.FailedSource(s("Error al buscar en el origen, los resultados no se incluirán: msstore")), "castellano: búsqueda");
            Eq("winget", WingetProvider.FailedSource(s("Failed in attempting to update the source: winget")), "inglés");
            Eq("msstore", WingetProvider.FailedSource(s("Failed when searching source; results will not be included: msstore")), "inglés: búsqueda");
            Eq("winget", WingetProvider.FailedSource(s("Falha ao tentar atualizar a origem: winget")), "portugués");
            Eq(null, WingetProvider.FailedSource(s("Nombre Id Versión\r\n----\r\n7-Zip 7zip.7zip 25.01 26.00 winget")), "sin aviso: null");
            Eq(null, WingetProvider.FailedSource(new ProcResult()), "no arrancó: null");
        }

        /// <summary>winget compara con un catálogo viejo si no pudo actualizarlo: se actualiza y se repite.</summary>
        static void TestCatalogoDeWingetAlDia2052()
        {
            int oldPause = WingetProvider.SourceRetryPauseMs;
            try
            {
                WingetProvider.SourceRetryPauseMs = 1;
                WingetProvider.ForgetSourceRefreshForTests();
                var consultas = new List<string>();
                var wp = new WingetProvider { RefreshSourcesInTests = true };
                wp.SimulateVersion("1.29.380");
                bool actualizado = false;
                int sourceUpdates = 0;
                wp.QueryForTests = delegate(string args)
                {
                    consultas.Add(args);
                    if (args.StartsWith("source update"))
                    {
                        sourceUpdates++;
                        // La primera falla (la red ocupada); al reintentar, anda; la que pide la consulta, también.
                        if (sourceUpdates == 1) return Salida(0x8A15000F, "Error al intentar actualizar el origen: winget");
                        if (sourceUpdates >= 3) actualizado = true;
                        return Salida(0, "Actualizando todos los orígenes...\r\nHecho");
                    }
                    if (args.StartsWith("upgrade"))
                    {
                        var filas = new List<string[]> { new[] { "7-Zip 25.01 (x64)", "7zip.7zip", "25.01", "26.00", "winget" } };
                        if (actualizado) filas.Add(new[] { "AIMP", "AIMP.AIMP", "5.40.2714", "5.40.2731", "winget" });
                        string tabla = TablaWinget(CabWinget2021, filas.ToArray());
                        return Salida(0, (actualizado ? "" : "Error al intentar actualizar el origen: winget\r\n") + tabla);
                    }
                    if (args.StartsWith("list")) return Salida(0, TablaWinget(CabWinget2021, new[] { "AIMP", "AIMP.AIMP", "5.40.2714", "", "winget" }));
                    return Salida(0x8A150014, "");
                };
                var salida = new List<UpdateCandidate>();
                var notas = new List<string>();
                wp.Scan(ContextoSimulado(false), salida, notas);
                int primerUpgrade = consultas.FindIndex(delegate(string a) { return a.StartsWith("upgrade"); });
                Check(primerUpgrade > 0 && consultas.GetRange(0, primerUpgrade).FindAll(delegate(string a) { return a.StartsWith("source update"); }).Count == 2,
                      "antes de comparar se actualiza el catálogo, con un reintento: " + string.Join(" | ", consultas.ToArray()));
                Eq(2, consultas.FindAll(delegate(string a) { return a.StartsWith("upgrade"); }).Count, "winget avisó que no pudo actualizar el origen: se repitió la consulta");
                Check(salida.Exists(delegate(UpdateCandidate c) { return c.Identifier == "AIMP.AIMP" && c.Status == UpdateStatus.Disponible && c.AvailableVersion == "5.40.2731"; }),
                      "y aparece lo que faltaba (AIMP 5.40.2731), sin tener que buscar otra vez");
                Check(!notas.Exists(delegate(string n) { return n.Contains("ni al repetir"); }), "sin aviso: al repetir anduvo");

                // Una búsqueda enseguida (las vueltas de «todo de una vez»): no se vuelve a actualizar.
                consultas.Clear();
                wp.Scan(ContextoSimulado(false), new List<UpdateCandidate>(), new List<string>());
                Check(!consultas.Exists(delegate(string a) { return a.StartsWith("source update"); }), "dentro de los 10 minutos no se repite");
            }
            finally { WingetProvider.SourceRetryPauseMs = oldPause; WingetProvider.ForgetSourceRefreshForTests(); }
        }

        // ------------------------------------------------------------------ Descarga anticipada de winget

        static void TestDescargaAnticipadaReglas2052()
        {
            string sha = new string('a', 64);
            Eq(Path.Combine(@"T", "AIMP.AIMP.5.40.2731", sha), WingetProvider.ReusePath("T", "AIMP.AIMP", "5.40.2731", sha.ToUpperInvariant()),
               "%TEMP%\\WinGet\\<Id>.<Versión>\\<sha256>, como la busca winget");
            Eq(null, WingetProvider.ReusePath("T", "AIMP.AIMP", "..\\x", sha), "una versión que sale de la carpeta: no");
            Eq(null, WingetProvider.ReusePath("T", "AIMP.AIMP", "5.40", "no-es-un-hash"), "sin SHA-256: no");
            Eq(null, WingetProvider.ReusePath("T", "AIMP AIMP\" x", "5.40", sha), "Id raro: no");

            var c = FilaWinget("AIMP", "AIMP.AIMP", "5.40.2714", "5.40.2731");
            Check(WingetProvider.PrefetchEligible(c), "un paquete común del repositorio winget: sí");
            var store = FilaWinget("WhatsApp", "9NKSQGP7F2NH", "2.2.1", "2.3.0"); ((WingetRow)store.ProviderTag).Source = "msstore";
            Check(!WingetProvider.PrefetchEligible(store), "la Store: no (no hay archivo)");
            var equipo = FilaWinget("Teams", "Microsoft.Teams", "1", "2"); ((WingetRow)equipo.ProviderTag).MachineScope = true;
            Check(!WingetProvider.PrefetchEligible(equipo), "aprovisionado para todos: no");
            Check(!WingetProvider.PrefetchEligible(FilaWinget("App Installer", "Microsoft.AppInstaller", "1.28", "1.29")), "winget mismo: no");
            var portable = FilaWinget("X", "X.Y", "1", "2"); ((WingetRow)portable.ProviderTag).PortableCopy = true;
            Check(!WingetProvider.PrefetchEligible(portable), "copia portable: no");
            var recortado = FilaWinget("X", "X.Y", "1", "2"); ((WingetRow)recortado.ProviderTag).IdTruncated = true;
            Check(!WingetProvider.PrefetchEligible(recortado), "Id recortado: no");
            Check(!WingetProvider.PrefetchEligible(FilaWinget("X", "X.Y", "1", "")), "sin versión ofrecida: no");

            Eq("5.40.2731", WingetProvider.FoundVersion("Se encontró AIMP [AIMP.AIMP] Versión 5.40.2731\r\nDescargando https://x", "AIMP.AIMP"), "la versión que eligió winget");
            Eq(null, WingetProvider.FoundVersion("Se encontró Otro [Otro.Id] Versión 1.0", "AIMP.AIMP"), "de otro paquete: no");
            Check(WingetProvider.DownloadedNow("Encontrado X [X.Y] Versión 2\r\nDescargando https://ejemplo.com/x.exe\r\n  ██ 10 MB / 10 MB\r\nInstalado correctamente"), "bajó el instalador");
            Check(!WingetProvider.DownloadedNow("Encontrado X [X.Y] Versión 2\r\nIniciando instalación de paquete...\r\nInstalado correctamente"), "usó el ya bajado");

            string dir = Path.Combine(Path.GetTempPath(), "act2052-dl-" + Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(dir);
                Eq(null, WingetProvider.DownloadedInstaller(dir), "vacía: nada");
                File.WriteAllText(Path.Combine(dir, "AIMP.AIMP_5.40.2731.yaml"), "x");
                File.WriteAllText(Path.Combine(dir, "AIMP.AIMP_5.40.2731_Machine_X64_inno_en-US.exe"), "x");
                Eq(Path.Combine(dir, "AIMP.AIMP_5.40.2731_Machine_X64_inno_en-US.exe"), WingetProvider.DownloadedInstaller(dir), "el instalador, no el manifiesto");
                File.WriteAllText(Path.Combine(dir, "otro.msi"), "x");
                Eq(null, WingetProvider.DownloadedInstaller(dir), "dos archivos: no se adivina");
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        /// <summary>De punta a punta: mientras se instala uno, se bajan los siguientes y se dejan donde winget los busca.</summary>
        static void TestDescargaAnticipadaTanda2052()
        {
            string temp = Path.Combine(Path.GetTempPath(), "act2052-wg-" + Guid.NewGuid().ToString("N"));
            string oldTemp = WingetProvider.WingetTempForTests;
            try
            {
                WingetProvider.WingetTempForTests = temp;
                var bajadas = new List<string>();
                var colocados = new List<string>();
                var orden = new List<string>();
                var wp = new WingetProvider();
                wp.SimulateVersion("1.29.380");
                wp.DownloadForTests = delegate(string args, string folder)
                {
                    lock (bajadas) bajadas.Add(args);
                    string id = args.Substring(args.IndexOf("--id \"") + 6);
                    id = id.Substring(0, id.IndexOf('"'));
                    string v = args.Substring(args.IndexOf("--version \"") + 11);
                    v = v.Substring(0, v.IndexOf('"'));
                    File.WriteAllText(Path.Combine(folder, id + "_" + v + ".yaml"), "manifiesto");
                    File.WriteAllText(Path.Combine(folder, id + "_" + v + "_x64.exe"), "instalador de " + id);
                    return Salida(0, "Se encontró " + id + " [" + id + "] Versión " + v + "\r\nInstalador descargado: " + folder);
                };
                wp.RunForTests = delegate(string args)
                {
                    if (!args.StartsWith("upgrade")) return Salida(0x8A150014, "");
                    string id = args.Substring(args.IndexOf("--id \"") + 6);
                    id = id.Substring(0, id.IndexOf('"'));
                    lock (orden) orden.Add(id);
                    // Lo que haría winget: si el instalador ya está en su carpeta, lo usa (y lo mueve).
                    string dir = Directory.Exists(temp) ? Array.Find(Directory.GetDirectories(temp), delegate(string d) { return Path.GetFileName(d).StartsWith(id + "."); }) : null;
                    string[] files = dir != null ? Directory.GetFiles(dir) : new string[0];
                    if (files.Length == 1) { lock (colocados) colocados.Add(id); File.Delete(files[0]); return Salida(0, "Se encontró " + id + " [" + id + "] Versión 2\r\nInstalado correctamente"); }
                    return Salida(0, "Se encontró " + id + " [" + id + "] Versión 2\r\nDescargando https://ejemplo.com/" + id + ".exe\r\nInstalado correctamente");
                };
                var filas = new List<UpdateCandidate>();
                foreach (string id in new[] { "Uno.A", "Dos.B", "Tres.C", "Cuatro.D", "Cinco.E" }) filas.Add(FilaWinget(id, id, "1.0", "2.0"));
                var store = FilaWinget("Store", "9NKSQGP7F2NH", "1", "2"); ((WingetRow)store.ProviderTag).Source = "msstore";
                filas.Add(store);
                var progreso = new List<string>();
                wp.Install(ContextoSimulado(true), filas, delegate(UpdateCandidate x) { lock (progreso) progreso.Add(x.Name + ": " + x.Result); });
                Eq(6, orden.Count, "se instalaron todos, en orden: " + string.Join(", ", orden.ToArray()));
                Check(!bajadas.Exists(delegate(string a) { return a.Contains("9NKSQGP7F2NH"); }), "la Store no se baja por adelantado");
                Check(bajadas.TrueForAll(delegate(string a) { return a.StartsWith("download --id \"") && a.Contains("--exact --version \"2.0\"") && a.Contains("--download-directory"); }),
                      "«winget download» de la versión fijada: " + string.Join(" | ", bajadas.ToArray()));
                Check(colocados.Count >= 3, "winget encontró el instalador ya bajado en " + colocados.Count + " de 5 (" + string.Join(", ", colocados.ToArray()) + ")");
                Check(!Directory.Exists(temp) || Directory.GetFiles(temp, "*", SearchOption.AllDirectories).Length == 0, "al terminar no queda nada bajado");
                Check(filas.TrueForAll(delegate(UpdateCandidate x) { return x.Status != UpdateStatus.Fallida; }), "nada falló por la descarga anticipada");
            }
            finally
            {
                WingetProvider.WingetTempForTests = oldTemp;
                try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            }
        }

        // ------------------------------------------------------------------ Windows Update: las comunes juntas

        static UpdateCandidate FilaWu2052(string name, UpdateKind kind)
        {
            return new UpdateCandidate { Name = name, Kind = kind, Status = UpdateStatus.Pendiente, Installable = true, ProviderName = WindowsUpdateProvider.ProviderId, ProviderTag = new object() };
        }

        static void TestWindowsUpdateJuntas2052()
        {
            var acum = FilaWu2052("2026-11 Actualización acumulativa para Windows 11 Version 25H2 para sistemas basados en x64 (KB5070000) (26200.7300)", UpdateKind.WindowsUpdate);
            var defs = FilaWu2052("Actualización de inteligencia de seguridad para Microsoft Defender Antivirus - KB2267602 (versión 1.441.1.0)", UpdateKind.WindowsUpdate);
            var msrt = FilaWu2052("Herramienta de eliminación de software malintencionado de Windows x64 - v5.137 (KB890830)", UpdateKind.WindowsUpdate);
            var drv = FilaWu2052("Realtek - Audio - 6.0.9800.1", UpdateKind.Controlador);
            var pila = FilaWu2052("Actualización de la pila de servicio", UpdateKind.WindowsUpdate);
            var orden = new List<UpdateCandidate> { acum, defs, msrt, drv, pila };
            var juntas = WindowsUpdateProvider.BatchPlan(orden, delegate(UpdateCandidate c) { return c == pila; });
            Check(juntas.Count == 3 && juntas.Contains(defs) && juntas.Contains(msrt) && juntas.Contains(drv),
                  "juntas: definiciones, herramienta y controlador; la acumulativa y la exclusiva, de a una (" + string.Join(", ", juntas.ConvertAll(delegate(UpdateCandidate c) { return c.Name; }).ToArray()) + ")");

            var oldTogether = WindowsUpdateProvider.TogetherForTests;
            var oldOne = WindowsUpdateProvider.OneForTests;
            var oldExcl = WindowsUpdateProvider.ExclusiveForTests;
            try
            {
                WindowsUpdateProvider.ExclusiveForTests = delegate(UpdateCandidate c) { return false; };
                List<UpdateCandidate> recibidas = null;
                WindowsUpdateProvider.TogetherForTests = delegate(List<UpdateCandidate> l, Action<UpdateCandidate> ch)
                {
                    recibidas = new List<UpdateCandidate>(l);
                    foreach (var c in l) { c.Status = UpdateStatus.Instalada; c.Result = "Instalada correctamente (junto con las demás de Windows Update)"; ch(c); }
                    return null;
                };
                var items = new List<UpdateCandidate> { FilaWu2052("Controlador A", UpdateKind.Controlador), FilaWu2052("Controlador B", UpdateKind.Controlador), FilaWu2052(".NET 9.0.11", UpdateKind.WindowsUpdate) };
                new WindowsUpdateProvider().Install(ContextoSimulado(true), items, delegate(UpdateCandidate c) { });
                Check(recibidas != null && recibidas.Count == 3, "las tres en una sola instalación");
                Check(items.TrueForAll(delegate(UpdateCandidate c) { return c.Status == UpdateStatus.Instalada; }), "con el resultado de cada una");

                // Si la instalación conjunta falla, de a una.
                var unaPorUna = new List<string>();
                WindowsUpdateProvider.TogetherForTests = delegate(List<UpdateCandidate> l, Action<UpdateCandidate> ch) { throw new InvalidOperationException("0x80240FFF"); };
                WindowsUpdateProvider.OneForTests = delegate(UpdateCandidate c) { unaPorUna.Add(c.Name); c.Status = UpdateStatus.Instalada; return null; };
                items = new List<UpdateCandidate> { FilaWu2052("Controlador A", UpdateKind.Controlador), FilaWu2052("Controlador B", UpdateKind.Controlador) };
                new WindowsUpdateProvider().Install(ContextoSimulado(true), items, delegate(UpdateCandidate c) { });
                Eq(2, unaPorUna.Count, "falló la conjunta: se instalaron de a una");
                Check(items.TrueForAll(delegate(UpdateCandidate c) { return c.Status == UpdateStatus.Instalada; }), "y quedaron instaladas");
            }
            finally { WindowsUpdateProvider.TogetherForTests = oldTogether; WindowsUpdateProvider.OneForTests = oldOne; WindowsUpdateProvider.ExclusiveForTests = oldExcl; }
        }

        // ------------------------------------------------------------------ Todo de una vez

        static void TestTodoDeUnaVez2052()
        {
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            string app = "src/Actualizador.App/";
            string confirm = Leer(raiz, app + "InstallConfirmForm.cs");
            Check(confirm.Contains("chkRounds.Text = \"Todo de una vez:") && confirm.Contains("public bool Rounds"), "la confirmación tiene la casilla «Todo de una vez»");
            string prog = Leer(raiz, app + "Program.cs");
            Check(prog.Contains("public bool AllAtOnce = true;") && prog.Contains("Json.Str(o, \"todoDeUnaVez\") != \"false\"") && prog.Contains("d[\"todoDeUnaVez\"] = AllAtOnce;"),
                  "marcada de fábrica y se recuerda (opciones.json)");
            string ops = Leer(raiz, app + "MainForm.Operations.cs");
            Check(ops.Contains("settings.AllAtOnce,") && ops.Contains("updateManager.RepeatUntilDone = allAtOnce;"), "la ventana la usa");

            // Lo que estaba en la lista y no se marcó no se instala en las vueltas; lo que aparece recién, sí.
            var marcado = FilaWinget("7-Zip", "7zip.7zip", "25.01", "26.00"); marcado.Recommended = true;
            var sinMarcar = FilaWinget("VLC", "VideoLAN.VLC", "3.0.20", "3.0.21"); sinMarcar.Recommended = true;
            var attempted = new HashSet<string> { UpdateManager.RoundKey(marcado) };
            var declined = new HashSet<string> { UpdateManager.RoundKey(sinMarcar) };
            var nueva = FilaWinget("Microsoft Visual C++ 2015-2022", "Microsoft.VCRedist.2015+.x64", "14.40", "14.44"); nueva.Recommended = true;
            var sinMarcarOtraVez = FilaWinget("VLC", "VideoLAN.VLC", "3.0.20", "3.0.21"); sinMarcarOtraVez.Recommended = true;
            var vuelta = UpdateManager.NextRound(new List<UpdateCandidate> { sinMarcarOtraVez, nueva }, new HashSet<UpdateKind> { UpdateKind.Programa }, attempted, declined);
            Check(vuelta.Count == 1 && vuelta[0] == nueva, "en la vuelta: sólo lo nuevo (no VLC, que se dejó sin marcar)");
        }

        static void TestVersion2052()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.52") >= 0, "Actualizador 2.0.52 o posterior: " + AppInfo.Version);
        }
    }
}
