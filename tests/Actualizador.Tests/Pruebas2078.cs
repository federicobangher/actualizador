// Pruebas de la 2.0.78 (usuario, 27/12/2026, con un video: «cada vez que abro el programa busca actualizaciones; eso sólo tiene que hacerlo
// 1 vez por día cuando se inicia, si no vuelve lenta la computadora; tiene que buscar una vez al día y sí ir avisando si hay
// actualizaciones»; y «Ghostscript 9.53.3 también no actualiza»).
using System;
using System.Collections.Generic;
using System.IO;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestUnaBusquedaPorDia2078()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pruebas2078-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            var old = AutoUpdate.ResultFolderForTests;
            try
            {
                AutoUpdate.ResultFolderForTests = dir;
                var ahora = DateTime.Now;
                Check(AutoUpdate.TodayResult(AutoUpdate.ViaAutomatic, ahora) == null && AutoUpdate.NewestToday(ahora) == null && AutoUpdate.ReviewSkipToday(ahora) == null,
                      "sin búsqueda anotada: se busca");
                var pendientes = new List<PendingItem>
                {
                    new PendingItem { Name = "AnyDesk", Kind = UpdateKind.Programa, Installed = "9.0.1", Available = "9.6.4" },
                    new PendingItem { Name = "pip (paquete de Python 3.13)", Kind = UpdateKind.Programa, Installed = "26.3", Available = "26.3.1", InRegistry = false }
                };
                var cuando = ahora.AddMinutes(-30).ToUniversalTime();
                AutoUpdate.SaveResult(AutoUpdate.ViaAutomatic, cuando, 3, pendientes);
                var hoy = AutoUpdate.TodayResult(AutoUpdate.ViaAutomatic, ahora);
                Check(hoy != null && hoy.Installed == 3 && hoy.Pending.Count == 2 && hoy.Pending[1].Name == "pip (paquete de Python 3.13)" && !hoy.Pending[1].InRegistry &&
                      hoy.Pending[0].Available == "9.6.4" && Math.Abs((hoy.SearchedUtc - cuando).TotalSeconds) < 1, "se anota y se lee lo de hoy");
                Check(AutoUpdate.ReviewSkipToday(ahora) != null && AutoUpdate.ReviewSkipToday(ahora).Contains("se busca una vez por día"),
                      "la revisión programada no repite la búsqueda del día: " + AutoUpdate.ReviewSkipToday(ahora));
                Check(AutoUpdate.TodayResult(AutoUpdate.ViaAutomatic, ahora.AddDays(1)) == null, "al otro día se vuelve a buscar");
                // Lo que se actualizó después se saca, sin cambiar cuándo se buscó.
                AutoUpdate.UpdatePending(AutoUpdate.ViaAutomatic, pendientes.GetRange(0, 1));
                hoy = AutoUpdate.TodayResult(AutoUpdate.ViaAutomatic, ahora);
                Check(hoy.Pending.Count == 1 && Math.Abs((hoy.SearchedUtc - cuando).TotalSeconds) < 1, "lo pendiente se actualiza");

                string titulo, sub;
                AutoUpdate.WindowSummary(hoy, out titulo, out sub);
                string hora = hoy.SearchedLocal.ToString("HH:mm");
                Check(titulo == "Queda 1 por actualizar" && sub.StartsWith("Búsqueda de hoy a las " + hora + ": AnyDesk.") &&
                      sub.Contains("Además se actualizaron 3 solas") && sub.Contains("tocá «Buscar actualizaciones»"), "la ventana lo muestra sin buscar: " + titulo + " — " + sub);
                AutoUpdate.WindowSummary(new AutoUpdate.DayResult { SearchedUtc = cuando, Installed = 1 }, out titulo, out sub);
                Check(titulo == "Todo está al día ✓" && sub.Contains(": todo al día; se actualizó 1 sola.") && sub.Contains("vuelve a buscar solo mañana"), "todo al día: " + titulo + " — " + sub);

                // La revisión programada anota el suyo; la ventana muestra el más nuevo.
                AutoUpdate.SaveResult(AutoUpdate.ViaScheduled, ahora.AddMinutes(-5).ToUniversalTime(), 0, new List<PendingItem>());
                var nuevo = AutoUpdate.NewestToday(ahora);
                Check(nuevo != null && nuevo.Pending.Count == 0, "la ventana muestra la búsqueda más nueva de hoy");
                Check(AutoUpdate.ParseResult("{\"buscado\": \"no\"}") == null && AutoUpdate.ParseResult("basura") == null && AutoUpdate.ParseResult("") == null, "un archivo dañado no cuenta");
            }
            finally
            {
                AutoUpdate.ResultFolderForTests = old;
                try { Directory.Delete(dir, true); } catch { }
            }

            string raiz = Raiz();
            if (raiz == null) return;
            string auto = Leer(raiz, "src/Actualizador.Aviso/Automatica.cs");
            string aviso = Leer(raiz, "src/Actualizador.Aviso/Program.cs");
            string ventana = Leer(raiz, "src/Actualizador.App/MainForm.Updates.cs");
            Check(!auto.Contains("OpenActualizador(\"--actualizaciones\")") && auto.Contains("menu.Items.Add(\"Abrir Actualizador\", null, delegate { OpenActualizador(\"\"); });") &&
                  auto.Contains("EventHandler open = delegate { OpenActualizador(\"\"); };"), "el ícono junto al reloj abre la ventana sin buscar");
            Check(!aviso.Contains("OpenActualizador(outcome != null ? \"--actualizaciones\" : \"\")") && aviso.Contains("AutoUpdate.ReviewSkipToday(DateTime.Now)") &&
                  aviso.Contains("AutoUpdate.SaveResult(AutoUpdate.ViaScheduled"), "la revisión programada: una vez por día, anota lo suyo y abre sin buscar");
            int antes = auto.IndexOf("var today = AutoUpdate.TodayResult(AutoUpdate.ViaAutomatic, DateTime.Now);", StringComparison.Ordinal);
            int run = auto.IndexOf("using (var run = new AutomaticRun(settings, today))", StringComparison.Ordinal);
            Check(antes > 0 && run > antes && auto.Contains("AutoUpdate.SaveResult(AutoUpdate.ViaAutomatic, DateTime.UtcNow, ok, pending);"),
                  "al iniciar Windows, si hoy ya buscó, no busca de nuevo: sólo recuerda lo que quedó");
            Check(ventana.Contains("else if (!Scanned && TodaySummary() != null)"), "la ventana muestra lo de hoy antes de buscar");
            string principal = Leer(raiz, "src/Actualizador.App/MainForm.cs");
            Check(principal.Contains("if (startArgs.Contains(\"--actualizaciones\") || startArgs.Contains(\"--todo\")) StartUpdateScan();"),
                  "la ventana sólo busca sola si se lo pide quien la abre (ya nadie lo hace salvo al volver a abrirse como administrador para buscar)");
        }

        static void TestGhostscript2078()
        {
            var gs = VendorCatalog.Find("ghostscript");
            Check(gs != null && gs.Domain == "ghostscript.com" && gs.Install == VendorInstall.None && gs.SideBySide, "Ghostscript con su página oficial, sin bajar nada de GitHub");
            var instalado = new InstalledProgram
            {
                Name = "GPL Ghostscript", Version = "9.53.3", Publisher = "Artifex Software Inc.", Scope = "Equipo",
                RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\GPL Ghostscript 9.53.3", InstallLocation = @"C:\Program Files\gs\gs9.53.3"
            };
            Check(gs.Applies(instalado) && gs.Applies(new InstalledProgram { Name = "GPL Ghostscript 10.08.1", Version = "10.08.1" }) &&
                  !gs.Applies(new InstalledProgram { Name = "GPL Ghostscript Lite Viewer", Version = "1.0" }), "lo reconoce como lo registra el instalador");
            string pagina = "<p>Please update Ghostscript.</p><p>The latest release is Ghostscript 10.08.1 (2026-12-09).</p><p>Ghostscript 10.07.1 (2026-05-19)</p>";
            string url;
            Eq("10.08.1", VendorCatalog.ParsePage(gs, pagina, out url), "la última de su página oficial");
            var old = VendorProvider.FetchForTests;
            try
            {
                VendorProvider.FetchForTests = delegate(string u) { return u == gs.Url ? pagina : null; };
                var filas = new List<UpdateCandidate>();
                new VendorProvider().Scan(ContextoSimulado(true, instalado), filas, new List<string>());
                var fila = filas.Find(delegate(UpdateCandidate c) { return c.Name == "GPL Ghostscript"; });
                Check(fila != null && fila.Status == UpdateStatus.Disponible && fila.AvailableVersion == "10.08.1" && fila.Detail.Contains("Ghostscript AGPL Release"),
                      "9.53.3: aparece la 10.08.1 (antes «No figura en winget»): " + (fila == null ? "sin fila" : fila.Status + " · " + fila.Detail));
                var lista = new List<UpdateCandidate> { fila };
                Eq(1, UpdateManager.MakeManualActionable(lista), "se puede marcar para abrir su página de descargas");
                Check(lista[0].Installable && lista[0].ProviderName == SiteProvider.ProviderId && (lista[0].InfoUrl ?? "").StartsWith("https://www.ghostscript.com/"),
                      "y abre ghostscript.com: " + lista[0].InfoUrl);
            }
            finally { VendorProvider.FetchForTests = old; }
        }

        static void TestVersion2078()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.78") >= 0, "Actualizador 2.0.78 o posterior: " + AppInfo.Version);
        }
    }
}
