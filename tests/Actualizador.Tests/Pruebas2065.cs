// Pruebas de la 2.0.65: auditoría completa (usuario, 17/12/2026: «hiciste una auditoría y relevamiento full? — sí, hacelo»).
// Lo que salió de revisar el código, los analizadores de .NET y un mes de registros del usuario (11/11 al 16/12/2026):
// - «winget source update --accept-source-agreements --disable-interactivity» falló SIEMPRE (0x8A150002, argumentos no válidos: 138
//   veces): el catálogo de winget nunca se actualizó antes de buscar (2.0.52) y la reparación de orígenes tampoco andaba;
// - el Catálogo de Microsoft Update respondía «Too many search requests. Please wait a few minutes»: ahora se deja de consultar enseguida;
// - un error repetido en la ventana abría un aviso dentro de otro hasta cerrar el programa de golpe;
// - el aviso de «variables quitadas» (__COMPAT_LAYER=RunAsAdmin, normal al abrir como administrador) salía en cada apertura.
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestOrigenesDeWinget2065()
        {
            int oldPause = WingetProvider.SourceRetryPauseMs;
            try
            {
                WingetProvider.SourceRetryPauseMs = 1;
                WingetProvider.ForgetSourceRefreshForTests();
                var consultas = new List<string>();
                var wp = new WingetProvider { RefreshSourcesInTests = true };
                wp.SimulateVersion("1.29.380");
                wp.QueryForTests = delegate(string args)
                {
                    consultas.Add(args);
                    // Lo que respondió winget 1.29.380 en el equipo del usuario: «source» con opciones que no acepta → 0x8A150002.
                    if (args.StartsWith("source ")) return args.Contains("--") ? Salida(0x8A150002, "Argumentos de línea de comandos no válidos") : Salida(0, "Actualizando todos los orígenes...\r\nHecho");
                    if (args.StartsWith("upgrade")) return Salida(0, TablaWinget(CabWinget2021, new[] { "7-Zip 25.01 (x64)", "7zip.7zip", "25.01", "26.00", "winget" }));
                    if (args.StartsWith("list")) return Salida(0, TablaWinget(CabWinget2021, new[] { "7-Zip 25.01 (x64)", "7zip.7zip", "25.01", "", "winget" }));
                    return Salida(0x8A150014, "");
                };
                wp.Scan(ContextoSimulado(false), new List<UpdateCandidate>(), new List<string>());
                var fuentes = consultas.FindAll(delegate(string a) { return a.StartsWith("source "); });
                Check(!fuentes.Exists(delegate(string a) { return a.Contains("--accept-source-agreements"); }), "«source» nunca con --accept-source-agreements (no lo acepta): " + string.Join(" | ", fuentes.ToArray()));
                Check(fuentes.Count == 2 && fuentes[0] == "source update --disable-interactivity" && fuentes[1] == "source update",
                      "con --disable-interactivity y, como tampoco lo aceptó, sin opciones: " + string.Join(" | ", fuentes.ToArray()));

                // La vez siguiente va directo con lo que anduvo (sin el intento inválido).
                consultas.Clear();
                WingetProvider.ForgetSourceRefreshTimeForTests();
                wp.Scan(ContextoSimulado(false), new List<UpdateCandidate>(), new List<string>());
                fuentes = consultas.FindAll(delegate(string a) { return a.StartsWith("source "); });
                Check(fuentes.Count == 1 && fuentes[0] == "source update", "recuerda las opciones que acepta: " + string.Join(" | ", fuentes.ToArray()));

                // Un winget que sí acepta --disable-interactivity lo usa (sin preguntas que dejen la consulta esperando).
                WingetProvider.ForgetSourceRefreshForTests();
                consultas.Clear();
                wp.QueryForTests = delegate(string args)
                {
                    consultas.Add(args);
                    if (args.StartsWith("source ")) return args.Contains("--accept-source-agreements") ? Salida(0x8A150002, "") : Salida(0, "Hecho");
                    if (args.StartsWith("upgrade") || args.StartsWith("list")) return Salida(0, TablaWinget(CabWinget2021, new[] { "7-Zip 25.01 (x64)", "7zip.7zip", "25.01", "", "winget" }));
                    return Salida(0x8A150014, "");
                };
                wp.Scan(ContextoSimulado(false), new List<UpdateCandidate>(), new List<string>());
                fuentes = consultas.FindAll(delegate(string a) { return a.StartsWith("source "); });
                Check(fuentes.Count == 1 && fuentes[0] == "source update --disable-interactivity", "acepta --disable-interactivity: una sola vez y con esa opción");

                // winget viejo (antes de la 1.4, sin --disable-interactivity): sin opciones de entrada.
                WingetProvider.ForgetSourceRefreshForTests();
                consultas.Clear();
                var viejo = new WingetProvider { RefreshSourcesInTests = true };
                viejo.SimulateVersion("1.3.2091");
                viejo.QueryForTests = wp.QueryForTests;
                viejo.Scan(ContextoSimulado(false), new List<UpdateCandidate>(), new List<string>());
                fuentes = consultas.FindAll(delegate(string a) { return a.StartsWith("source "); });
                Check(fuentes.Count >= 1 && fuentes[0] == "source update", "winget viejo: «source update» solo");

                string raiz = Raiz();
                if (raiz != null)
                {
                    string src = Leer(raiz, "src/Actualizador.Engine/Updates/WingetProvider.cs");
                    Check(!src.Contains("\"source update\" + CommonArgs") && !src.Contains("\"source reset --name winget --force\" + CommonArgs") &&
                          src.Contains("RunSource(\"source reset --name winget --force\", 300000)"), "la reparación de orígenes también usa las opciones que acepta winget");
                }
            }
            finally { WingetProvider.SourceRetryPauseMs = oldPause; WingetProvider.ForgetSourceRefreshForTests(); }
        }

        const string PaginaLimiteCatalogo2065 =
            "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">\n" +
            "<html><head><title>Microsoft Update Catalog</title></head><body><a>view basket ( 0 )</a>" +
            "<span>\"PCI\\VEN_8086&amp;DEV_A304\" Too many search requests. Please wait a few minutes and try again.</span></body></html>";

        static void TestCatalogoPideEsperar2065()
        {
            Check(CatalogRules.IsThrottled("«…» Too many search requests. Please wait a few minutes and try again.") && !CatalogRules.IsThrottled("We did not find any results") &&
                  !CatalogRules.IsThrottled(null), "se reconoce el aviso de límite de consultas");
            string d = CatalogRules.DescribeBadPage(PaginaLimiteCatalogo2065);
            Check(d.Contains("límite de consultas del catálogo") && d.Contains("Too many search requests"), "y el registro lo dice: " + d);

            string dir = CarpetaTemporal2062();
            string oldDir = QueryCache.DirectoryForTests;
            QueryCache.DirectoryForTests = dir;
            CatalogDriverProvider.DiskInTests = true;
            int consultas = 0;
            string vacia = Muestra("catalogo_sin_resultados.html");
            // Las primeras 8 consultas andan; después, el límite (como el 16/12/2026: 23 válidas y después «Too many search requests»).
            CatalogDriverProvider.FetchForTests = delegate(string url)
            {
                int n = System.Threading.Interlocked.Increment(ref consultas);
                return n <= 8 ? vacia : PaginaLimiteCatalogo2065;
            };
            try
            {
                var notas = new List<string>();
                new CatalogDriverProvider().Scan(ContextoCatalogo2062(Dispositivos2062(12)), new List<UpdateCandidate>(), notas);
                var h = CatalogDriverProvider.LastHealthForTests;
                Check(h.Tripped && h.WasThrottled && h.Ok == 8, "el catálogo pidió esperar: se deja de consultar");
                Check(h.Failed >= 1 && h.Failed <= CatalogDriverProvider.WorkersFor(false), "con la primera respuesta de límite (más las que ya estaban en camino): " + h.Failed);
                Check(notas.Exists(delegate(string n) { return n.Contains("pidió esperar unos minutos (límite de consultas)"); }), "la nota lo dice así");
            }
            finally
            {
                CatalogDriverProvider.FetchForTests = null;
                CatalogDriverProvider.DiskInTests = false;
                QueryCache.DirectoryForTests = oldDir;
                try { System.IO.Directory.Delete(dir, true); } catch { }
            }
        }

        static void TestAuditoriaVentanaYEntorno2065()
        {
            Check(ProcessRunner.IsRoutineCompatLayer("__COMPAT_LAYER", "~ RUNASADMIN"), "«~ RUNASADMIN» (abrir como administrador desde el acceso directo) es lo normal");
            Check(ProcessRunner.IsRoutineCompatLayer("__COMPAT_LAYER", "RunAsInvoker HighDpiAware"), "capas comunes de la pestaña «Compatibilidad»");
            Check(!ProcessRunner.IsRoutineCompatLayer("__COMPAT_LAYER", "~ RUNASADMIN ShimDeAlguien"), "con otra capa, sí es un aviso");
            Check(!ProcessRunner.IsRoutineCompatLayer("COR_PROFILER", "RUNASADMIN") && !ProcessRunner.IsRoutineCompatLayer("__COMPAT_LAYER", " "), "otra variable o vacía: aviso");

            string raiz = Raiz();
            if (raiz == null) return;
            string prog = Leer(raiz, "src/Actualizador.App/Program.cs");
            Check(prog.Contains("if (Interlocked.Exchange(ref showingError, 1) == 1) return;") && prog.Contains("TimeSpan.FromMinutes(1)) return;"),
                  "un solo aviso de error a la vez, y el mismo error repetido no se vuelve a mostrar enseguida");
            Check(prog.Contains("if (ProcessRunner.RemovedAtStartupIsRoutine) Log.Info(ProcessRunner.RemovedAtStartup);"), "la compatibilidad normal se anota como información");
            string aviso = Leer(raiz, "src/Actualizador.Aviso/Program.cs");
            Check(aviso.Contains("Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);") && aviso.Contains("Log.Error(\"Aviso: excepción no controlada\""),
                  "el aviso junto al reloj anota sus errores");
            Check(Leer(raiz, "src/Actualizador.Cli/Program.cs").Contains("AppDomain.CurrentDomain.UnhandledException += delegate"), "la consola también");
        }

        static void TestVersion2065()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.65") >= 0, "Actualizador 2.0.65 o posterior: " + AppInfo.Version);
        }
    }
}
