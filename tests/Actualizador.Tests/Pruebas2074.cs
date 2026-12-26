// Pruebas de la 2.0.74 (usuario, 26/12/2026, la computadora del cliente con el control de vulnerabilidades: «Urgente: Gpg4win (3.1.15),
// GNU Privacy Guard; Importante: Greenshot… esas no actualizan»).
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestGpg4win2074()
        {
            var check = VendorCatalog.Find("gpg4win");
            Check(check != null && check.Domain == "gpg4win.org" && check.Install == VendorInstall.SignedInstaller && Array.IndexOf(check.Signers, "g10 Code GmbH") >= 0 &&
                  check.Url.StartsWith("https://www.gpg4win.org/"), "Gpg4win desde su página oficial, con la firma de g10 Code GmbH");
            Check(check.Applies(new InstalledProgram { Name = "Gpg4win (3.1.15)", Version = "3.1.15", Publisher = "The Gpg4win Project" }) &&
                  check.Applies(new InstalledProgram { Name = "Gpg4win (5.1.2)", Version = "5.1.2" }) && check.Applies(new InstalledProgram { Name = "Gpg4win", Version = "4.4.1" }) &&
                  !check.Applies(new InstalledProgram { Name = "Gpg4win Beta", Version = "5.0.0" }) && !check.Applies(new InstalledProgram { Name = "GNU Privacy Guard", Version = "2.2.27" }),
                  "reconoce el nombre con la versión entre paréntesis, como lo registra Gpg4win");
            // La página de «gracias por descargar» (como la publicaba el 26/12/2026): el instalador, no su firma .sig.
            string page = "<p>If the download of Gpg4win 5.1.2 doesn't start automatically, <a href=\"https://files.gpg4win.org/gpg4win-5.1.2.exe\">click here</a>.</p>" +
                          "<a href=\"https://files.gpg4win.org/gpg4win-5.1.2.exe.sig\">OpenPGP signature</a>";
            string url;
            Eq("5.1.2", VendorCatalog.ParsePage(check, page, out url), "la versión de la página");
            Eq("https://files.gpg4win.org/gpg4win-5.1.2.exe", url, "el instalador que enlaza");
            string soloFirma = "<a href=\"https://files.gpg4win.org/gpg4win-5.1.2.exe.sig\">signature</a>";
            Check(VendorCatalog.ParsePage(check, soloFirma, out url) == null, "la firma .sig no se toma por el instalador");
            Check(check.SideBySide && check.NameHasVersion, "si quedara la de 32 bits al lado de la nueva, se quita la vieja");

            // GnuPG instalado por Gpg4win: se actualiza con él, no por separado.
            var g4w = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Gpg4win (3.1.15)", InstalledVersion = "3.1.15", AvailableVersion = "5.1.2", Status = UpdateStatus.Disponible, Installable = true, Recommended = true };
            var gpg = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "GNU Privacy Guard", InstalledVersion = "2.2.27", AvailableVersion = "2.5.24", Status = UpdateStatus.Disponible,
                                            Installable = true, Recommended = true, ProviderName = WingetProvider.ProviderId, InfoUrl = "https://gnupg.org/" };
            var programas = new List<InstalledProgram>
            {
                new InstalledProgram { Name = "Gpg4win (3.1.15)", Version = "3.1.15", InstallLocation = @"C:\Program Files (x86)\Gpg4win" },
                new InstalledProgram { Name = "GNU Privacy Guard", Version = "2.2.27", InstallLocation = @"C:\Program Files (x86)\GnuPG" }
            };
            var todas = new List<UpdateCandidate> { g4w, gpg };
            ListCleanup.Apply(todas, programas);
            Check(!gpg.Installable && !gpg.Recommended && gpg.NotFromHere && gpg.Status == UpdateStatus.Disponible && gpg.Detail.StartsWith("Lo instaló Gpg4win (3.1.15) y se actualiza con él") &&
                  gpg.Detail.Contains("(5.1.2)"), "GnuPG dice que se actualiza con Gpg4win: " + gpg.Detail);
            Check(g4w.Installable && g4w.Recommended, "Gpg4win sigue para actualizar");
            Eq(0, UpdateManager.MakeManualActionable(todas), "y no pasa a «abrir su página de descarga»");
            // GnuPG en otra carpeta de programas: es otra instalación, no se toca.
            var gpg64 = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "GNU Privacy Guard", InstalledVersion = "2.4.0", AvailableVersion = "2.5.24", Status = UpdateStatus.Disponible, Installable = true };
            var otros = new List<InstalledProgram> { programas[0], new InstalledProgram { Name = "GNU Privacy Guard", Version = "2.4.0", InstallLocation = @"C:\Program Files\GnuPG" } };
            ListCleanup.Apply(new List<UpdateCandidate> { g4w, gpg64 }, otros);
            Check(gpg64.Installable && !gpg64.NotFromHere, "la GnuPG de otra carpeta es otra instalación");
            // Sin Gpg4win, GnuPG suelta sigue como siempre.
            var sola = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "GNU Privacy Guard", InstalledVersion = "2.4.0", AvailableVersion = "2.5.24", Status = UpdateStatus.Disponible, Installable = true };
            ListCleanup.Apply(new List<UpdateCandidate> { sola }, null);
            Check(sola.Installable, "sin Gpg4win no cambia nada");

            // 2.0.73: los paquetes de Python que no se instalan desde acá tampoco pasan a «abrir su página» (antes PyPI quedaba como «página de descarga»).
            var py = PythonElsewhere.MakeCandidate(new ForeignPython { Owner = "aramirez", Dir = @"C:\Users\aramirez\AppData\Local\Programs\Python\Python313", Tag = "3.13" },
                                                   new StaticPackage { Name = "Jinja2", Version = "3.1.4" }, "3.1.6");
            var bloqueada = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "urllib3 (paquete de Python 3.13)", Status = UpdateStatus.Disponible, Installable = false,
                                                  ProviderName = PythonProvider.ProviderId, InfoUrl = "https://pypi.org/project/urllib3/" };
            var lista = new List<UpdateCandidate> { py, bloqueada };
            Eq(0, UpdateManager.MakeManualActionable(lista), "las filas de Python no se convierten en «abrir su página»");
            Check(py.ProviderName == PythonProvider.ProviderId && !py.Installable && bloqueada.ProviderName == PythonProvider.ProviderId, "y siguen siendo de Python");
        }

        static void TestGreenshotAbierto2074()
        {
            var ahora = new DateTime(2026, 12, 26, 16, 0, 0);
            string abierto = "El instalador del programa terminó con error. El instalador devolvió el código 1: se canceló o falló (en NSIS, «cancelado por el usuario»). " +
                             RunningPrograms.OpenHint("Greenshot.exe");
            Check(RepeatGuard.WasOpen(abierto) && RepeatGuard.WasOpen(WingetProvider.NothingChangedText("1.2.10.6", "Greenshot.exe", false)) &&
                  !RepeatGuard.WasOpen("Código de salida 1603"), "se reconoce la falla por estar abierto");
            var historial = new List<HistoryEntry>
            {
                Historia2028("Programas", "Greenshot 1.2.10.6", "1.3.328", UpdateStatus.Fallida, ahora.AddHours(-2), abierto),
                Historia2028("Programas", "Greenshot 1.2.10.6", "1.3.328", UpdateStatus.Fallida, ahora.AddHours(-1.5), abierto),
                Historia2028("Programas", "AIMP", "6.0", UpdateStatus.Fallida, ahora.AddHours(-2), "Código de salida 1603"),
                Historia2028("Programas", "AIMP", "6.0", UpdateStatus.Fallida, ahora.AddHours(-1.9), abierto),
            };
            var greenshot = Fila2028(UpdateKind.Programa, "Greenshot 1.2.10.6", "1.3.328");
            var aimp = Fila2028(UpdateKind.Programa, "AIMP", "6.0");
            RepeatGuard.Apply(new List<UpdateCandidate> { greenshot, aimp }, historial, ahora, delegate(DateTime d) { return false; });
            Check(greenshot.Recommended && !greenshot.ManualOnly && greenshot.Detail.Contains("estaba abierto") && greenshot.Detail.Contains("Cerrar los programas y apps abiertos"),
                  "Greenshot se vuelve a marcar solo (falló por estar abierto, no por el instalador): " + greenshot.Detail);
            Check(aimp.Recommended && !aimp.ManualOnly && aimp.Detail.Contains("estaba abierto"), "una falla de verdad y una por estar abierto: se reintenta, con la pista de cerrarlo: " + aimp.Detail);
            // Dos fallas de verdad siguen sin marcarse solas.
            var hist2 = new List<HistoryEntry>
            {
                Historia2028("Programas", "AIMP", "6.0", UpdateStatus.Fallida, ahora.AddHours(-2), "Código de salida 1603"),
                Historia2028("Programas", "AIMP", "6.0", UpdateStatus.Fallida, ahora.AddHours(-1.9), "Código de salida 1603"),
                Historia2028("Programas", "AIMP", "6.0", UpdateStatus.Fallida, ahora.AddHours(-1.8), abierto),
            };
            var aimp2 = Fila2028(UpdateKind.Programa, "AIMP", "6.0");
            RepeatGuard.Apply(new List<UpdateCandidate> { aimp2 }, hist2, ahora, delegate(DateTime d) { return false; });
            Check(!aimp2.Recommended && aimp2.ManualOnly && aimp2.Detail.StartsWith("Falló 2 veces"), "dos fallas de verdad: no se marca sola: " + aimp2.Detail);
            // La casilla de cerrar programas sigue viniendo marcada.
            string raiz = Raiz();
            if (raiz == null) return;
            string form = Leer(raiz, "src/Actualizador.App/InstallConfirmForm.cs");
            Check(form.Split(new[] { "chkClose.Checked = true;" }, StringSplitOptions.None).Length == 3, "«Cerrar los programas y apps abiertos» viene marcada");
        }

        static void TestVersion2074()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.74") >= 0, "Actualizador 2.0.74 o posterior: " + AppInfo.Version);
        }
    }
}
