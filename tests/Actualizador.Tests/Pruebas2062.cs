// Pruebas de la 2.0.62 (usuario, 16/12/2026: «tarda mucho en hacer el escaneo de programas»). Registros del 10/12/2026:
// «Búsqueda de actualizaciones: 4 min 56 s (… Catálogo de Microsoft Update 4 min 50 s …)». El catálogo respondía páginas sin la lista
// ni «no hay resultados» y cada consulta se repetía dos veces (4 y 10 s de espera): 52 consultas, 41 dispositivos. En 14 búsquedas
// (23/11 al 10/12) sólo 1 de 464 consultas repetidas respondió bien.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using Actualizador.Core;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        /// <summary>Una página del catálogo con su error (la plantilla de siempre, sin la lista ni «no hay resultados»).</summary>
        const string PaginaErrorCatalogo2062 =
            "<!DOCTYPE html PUBLIC \"-//W3C//DTD XHTML 1.0 Strict//EN\" \"http://www.w3.org/TR/xhtml1/DTD/xhtml1-strict.dtd\">\n" +
            "<html><head><title>Microsoft Update Catalog</title><script>var x = 'no';</script></head><body>" +
            "<div>Microsoft Update Catalog</div><a>FAQ</a> | <a>help</a> <a>Search</a> <a>view basket ( 0 )</a>" +
            "<div id=\"errorPageDisplayedError\">The website has encountered a problem</div>" +
            "<span>Error number: 8DDD0024</span></body></html>";

        static string CarpetaTemporal2062()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sp2062-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        static UpdateContext ContextoCatalogo2062(params DriverInfo[] drivers)
        {
            var ctx = new UpdateContext();
            ctx.Os = new OsInfo(); ctx.Os.NativeArchitecture = "x64"; ctx.Os.Major = 10; ctx.Os.Build = 26100; ctx.Os.IsWindows = true;
            ctx.IsAdmin = false;
            ctx.Drivers.AddRange(drivers);
            ctx.DriversLoaded = true;
            return ctx;
        }

        static DriverInfo[] Dispositivos2062(int n)
        {
            var list = new List<DriverInfo>();
            for (int i = 0; i < n; i++)
                list.Add(Controlador("Dispositivo " + i, "Fabricante", "System", "1.0.0." + i, @"PCI\VEN_8086&DEV_A3" + (10 + i).ToString("X2") + "&SUBSYS_A3101849&REV_10"));
            return list.ToArray();
        }

        static void TestCatalogoSaludYPagina2062()
        {
            // --- El estado del catálogo en una búsqueda.
            var h = new CatalogHealth(false);
            Check(!h.Failure("x") && !h.Failure("x"), "dos fallas al empezar: se sigue consultando");
            Check(h.Failure("x") && h.Tripped, "la tercera sin ninguna respuesta válida: se deja de consultar");
            Check(!h.Failure("x"), "avisa una sola vez");

            h = new CatalogHealth(false);
            h.Success();
            Check(!h.Failure("a") && !h.Failure("b") && !h.Failure("c"), "con respuestas válidas antes, tres fallas seguidas no alcanzan");
            Check(h.Failure("d") && h.Tripped && h.LastProblem == "d", "la cuarta seguida sí (y se recuerda qué respondió)");

            h = new CatalogHealth(false);
            h.Success(); h.Failure("a"); h.Failure("b"); h.Failure("c"); h.Success(); h.Failure("e");
            Check(!h.Tripped && h.Ok == 2 && h.Failed == 4, "una respuesta válida en medio reinicia la cuenta");

            h = new CatalogHealth(true);
            Check(h.FailedRecently && h.Failure("x") && h.Tripped, "si falló hace menos de una hora, con la primera falla ya no se insiste");

            // --- Qué se anota de una página inválida (antes: los primeros 200 caracteres, que son el DOCTYPE de cualquier página).
            string d = CatalogRules.DescribeBadPage(PaginaErrorCatalogo2062);
            Check(d.Contains("error 8DDD0024") && d.Contains("página de error del catálogo"), "el número de error del catálogo: " + d);
            Check(d.Contains("The website has encountered a problem") && !d.Contains("view basket") && !d.Contains("var x"), "el texto visible, sin el encabezado común ni los scripts: " + d);
            Check(d.Contains(PaginaErrorCatalogo2062.Length + " caracteres"), "y el tamaño");
            Eq("página vacía", CatalogRules.DescribeBadPage("  "), "página vacía");
            string sinResultados = CatalogRules.DescribeBadPage(Muestra("catalogo_sin_resultados.html"));
            Check(sinResultados.StartsWith("«Search results for"), "en una página del catálogo, el texto empieza después del encabezado: " + sinResultados);
            Check(CatalogRules.DescribeBadPage(new string('x', 500)).Length < 300, "acotado");

            // --- Las consultas guardadas vencidas se conservan, pero sólo para cuando la fuente falla.
            string dir = CarpetaTemporal2062();
            string oldDir = QueryCache.DirectoryForTests;
            QueryCache.DirectoryForTests = dir;
            try
            {
                var q = QueryCache.Open("prueba2062", TimeSpan.FromHours(1), TimeSpan.FromDays(2));
                q.PutForTests("vieja", "v1", DateTime.UtcNow.AddHours(-5));
                q.PutForTests("muy-vieja", "v0", DateTime.UtcNow.AddDays(-3));
                q.Put("nueva", "v2");
                q.Save();
                var r = QueryCache.Open("prueba2062", TimeSpan.FromHours(1), TimeSpan.FromDays(2));
                string v;
                DateTime at;
                Check(r.TryGet("nueva", out v) && v == "v2", "la del momento, como siempre");
                Check(!r.TryGet("vieja", out v), "una vencida no es una respuesta");
                Check(r.TryGetStale("vieja", out v, out at) && v == "v1" && (DateTime.UtcNow - at).TotalHours > 4.9, "pero se conserva, con su fecha, para cuando la fuente falla");
                Check(!r.TryGetStale("muy-vieja", out v, out at), "más vieja que lo que se conserva: se descarta");
                var sinConservar = QueryCache.Open("prueba2062", TimeSpan.FromHours(1));
                Check(!sinConservar.TryGetStale("vieja", out v, out at), "abierta como antes (sin conservar), no hay vencidas");
            }
            finally { QueryCache.DirectoryForTests = oldDir; try { Directory.Delete(dir, true); } catch { } }
        }

        static void TestCatalogoConFallasNoDemora2062()
        {
            string dir = CarpetaTemporal2062();
            string oldDir = QueryCache.DirectoryForTests;
            QueryCache.DirectoryForTests = dir;
            CatalogDriverProvider.DiskInTests = true;
            int consultas = 0;
            CatalogDriverProvider.FetchForTests = delegate(string url) { System.Threading.Interlocked.Increment(ref consultas); return PaginaErrorCatalogo2062; };
            try
            {
                // 12 dispositivos, hasta 3 consultas cada uno (36): antes, 3 intentos por consulta con 14 s de espera entre ellos.
                var ctx = ContextoCatalogo2062(Dispositivos2062(12));
                var salida = new List<UpdateCandidate>();
                var notas = new List<string>();
                var reloj = Stopwatch.StartNew();
                new CatalogDriverProvider().Scan(ctx, salida, notas);
                reloj.Stop();
                var h = CatalogDriverProvider.LastHealthForTests;
                Check(h != null && h.Tripped && h.Ok == 0, "el catálogo con errores: se dejó de consultar");
                Check(consultas >= CatalogHealth.TripAtStartAfter && consultas <= CatalogHealth.TripAtStartAfter + 3,
                      "sólo las primeras consultas (" + consultas + " de 36; antes 108 con los reintentos)");
                Check(reloj.Elapsed < TimeSpan.FromSeconds(10), "y sin esperas entre intentos: " + reloj.Elapsed);
                Check(notas.Exists(delegate(string n) { return n.Contains("respondía con errores y se dejó de consultar para no demorar la búsqueda"); }), "la nota lo explica");
                Check(notas.Exists(delegate(string n) { return n.StartsWith("No se pudo consultar el catálogo para 12 controladores"); }), "y cuántos quedaron sin comparar (no había nada guardado)");
                Eq(0, salida.Count, "sin filas inventadas: siguen las de Windows Update");

                // La búsqueda siguiente, dentro de la hora: con la primera falla ya no se insiste.
                consultas = 0;
                new CatalogDriverProvider().Scan(ContextoCatalogo2062(Dispositivos2062(12)), new List<UpdateCandidate>(), new List<string>());
                h = CatalogDriverProvider.LastHealthForTests;
                Check(h.FailedRecently && h.Tripped, "recordó que el catálogo fallaba hace un rato");
                Check(consultas >= 1 && consultas <= 3, "una consulta por hilo como mucho: " + consultas);

                // Una falla suelta en medio de respuestas válidas no corta nada.
                Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                string vacia = Muestra("catalogo_sin_resultados.html");
                consultas = 0;
                CatalogDriverProvider.FetchForTests = delegate(string url)
                {
                    System.Threading.Interlocked.Increment(ref consultas);
                    return url.Contains(Uri.EscapeDataString(@"DEV_A315&SUBSYS")) ? PaginaErrorCatalogo2062 : vacia;
                };
                notas = new List<string>();
                salida = new List<UpdateCandidate>();
                new CatalogDriverProvider().Scan(ContextoCatalogo2062(Dispositivos2062(12)), salida, notas);
                h = CatalogDriverProvider.LastHealthForTests;
                Check(!h.Tripped && h.Ok > 0 && h.Failed == 2, "dos fallas sueltas: se siguió consultando (" + h.Ok + " válidas)");
                Eq(12, salida.Count, "los 12 comparados (el de las fallas, con su búsqueda por el chip)");
                Check(!notas.Exists(delegate(string n) { return n.Contains("se dejó de consultar"); }), "sin la nota de catálogo con errores");
            }
            finally
            {
                CatalogDriverProvider.FetchForTests = null;
                CatalogDriverProvider.DiskInTests = false;
                QueryCache.DirectoryForTests = oldDir;
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static void TestCatalogoUsaLoGuardado2062()
        {
            var intel = Controlador("Intel(R) Wireless-AC 9260 160MHz", "Intel", "Net", "23.60.0.10", @"PCI\VEN_8086&DEV_2526&SUBSYS_00148086&REV_29");
            string controladores = Muestra("catalogo_busqueda_controladores.html");
            bool s1, s2;
            var filas = CatalogRules.ParseSearch(controladores, out s1, out s2);
            string dir = CarpetaTemporal2062();
            string oldDir = QueryCache.DirectoryForTests;
            QueryCache.DirectoryForTests = dir;
            CatalogDriverProvider.DiskInTests = true;
            var pedidos = new List<string>();
            try
            {
                // Lo que el catálogo respondió hace 3 días (vencido: vale 24 horas) y la arquitectura de cada paquete.
                var q = QueryCache.Open("catalogo", CatalogDriverProvider.DiskCacheLife, CatalogDriverProvider.DiskCacheKeep);
                q.PutForTests("s:" + @"PCI\VEN_8086&DEV_2526&SUBSYS_00148086", CatalogDriverProvider.EncodeEntries(filas), DateTime.UtcNow.AddDays(-3));
                foreach (var e in filas)
                    q.PutForTests("a:" + e.Guid, e.Guid.EndsWith("6b02") ? "arm64" : "x64", DateTime.UtcNow.AddDays(-3));
                q.Save();

                CatalogDriverProvider.FetchForTests = delegate(string url) { lock (pedidos) pedidos.Add(url); return PaginaErrorCatalogo2062; };
                var salida = new List<UpdateCandidate>();
                var notas = new List<string>();
                new CatalogDriverProvider().Scan(ContextoCatalogo2062(intel), salida, notas);
                var fi = salida.Find(delegate(UpdateCandidate c) { return c.Name.StartsWith("Intel"); });
                Check(fi != null && fi.Status == UpdateStatus.Disponible && fi.AvailableVersion == "23.110.0.5",
                      "el catálogo con errores: Intel se comparó con lo que respondió hace 3 días (la 23.110.0.5)");
                var plan = fi != null ? fi.ProviderTag as CatalogPlan : null;
                Check(plan != null && plan.Entry.Guid.EndsWith("6b03") && plan.Arch == "x64", "con la arquitectura guardada: la de AMD64, no la de ARM64");
                Check(!pedidos.Exists(delegate(string u) { return u.Contains("ScopedViewInline.aspx"); }), "sin pedir las páginas de detalle");
                Check(notas.Exists(delegate(string n) { return n.Contains("1 controlador se comparó con lo que respondió desde el"); }), "la nota dice de cuándo es lo usado");
                Check(!notas.Exists(delegate(string n) { return n.StartsWith("No se pudo consultar el catálogo"); }), "no es un error para el usuario");

                // Con el tiempo agotado tampoco se espera: lo guardado alcanza.
                Check(CatalogDriverProvider.Budget <= TimeSpan.FromMinutes(3), "la comparación tiene un tope de 3 minutos (antes 8)");
                Check(CatalogDriverProvider.QueryTimeoutMs <= 20000, "cada consulta espera 20 s como mucho (antes 45)");
                Check(CatalogDriverProvider.DiskCacheLife >= TimeSpan.FromHours(24), "lo consultado vale 24 horas (antes 12)");
                Check(CatalogDriverProvider.DiskCacheKeep >= TimeSpan.FromDays(7), "y se conserva para cuando el catálogo falla");

                // Lo del momento se usa sin consultar.
                pedidos.Clear();
                var q2 = QueryCache.Open("catalogo", CatalogDriverProvider.DiskCacheLife, CatalogDriverProvider.DiskCacheKeep);
                q2.Put("s:" + @"PCI\VEN_8086&DEV_2526&SUBSYS_00148086&REV_29", CatalogDriverProvider.EncodeEntries(filas));
                q2.Save();
                salida = new List<UpdateCandidate>();
                new CatalogDriverProvider().Scan(ContextoCatalogo2062(intel), salida, new List<string>());
                Check(!pedidos.Exists(delegate(string u) { return u.Contains("Search.aspx"); }), "con la búsqueda guardada de hoy, no se consulta el catálogo");
                Check(salida.Exists(delegate(UpdateCandidate c) { return c.Status == UpdateStatus.Disponible && c.AvailableVersion == "23.110.0.5"; }), "y el resultado es el mismo");
            }
            finally
            {
                CatalogDriverProvider.FetchForTests = null;
                CatalogDriverProvider.DiskInTests = false;
                QueryCache.DirectoryForTests = oldDir;
                try { Directory.Delete(dir, true); } catch { }
            }

            // El código ya no repite las consultas con esperas.
            string raiz = Raiz();
            if (raiz != null)
            {
                string src = Leer(raiz, "src/Actualizador.Engine/Updates/CatalogDriverProvider.cs");
                Check(!src.Contains("Thread.Sleep(retry") && !src.Contains("; se repite\""), "sin el «se repite» con 4 y 10 s de espera");
            }
        }

        static void TestVersion2062()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.62") >= 0, "Actualizador 2.0.62 o posterior: " + AppInfo.Version);
        }
    }
}
