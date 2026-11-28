// Pruebas de la 2.0.48. Diagnósticos del usuario (28/11/2026, 20:16 y 20:23, equipo Pc1): GridCraft, PdfCraft y WordCraft (MSI 1603,
// «pass ALLUSERS=1»); Logi Options+ (2.9 → 3.0, otro tipo de instalador y sin desinstalación silenciosa registrada); GameInput y Visual
// C++ con 1618 justo después del SDK de .NET; Outlook y Teams «Acceso denegado» al aprovisionar, que en la búsqueda siguiente ya estaban.
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        const string LogArtCraft2048 =
            "MSI (c) (A4:5C) [19:49:26:901]: Product: GridCraft -- This app is already installed for everyone. Choose Everyone to update it, or pass ALLUSERS=1 to msiexec. Uninstall that copy before changing who it is installed for.\r\n" +
            "Action ended 19:49:26: LaunchConditions. Return value 3.\r\n" +
            "MSI (c) (A4:5C) [19:49:27:101]: Product: GridCraft -- Installation operation failed.\r\n";

        const string SalidaArtCraft2048 =
            "Encontrado GridCraft [ArtCraft.GridCraft] Versión 0.19.1\r\nIniciando instalación de paquete...\r\nError del instalador con el código de salida: 1603\r\n" +
            "El registro del instalador está disponible en: C:\\Users\\Pc1\\AppData\\Local\\Packages\\Microsoft.DesktopAppInstaller_8wekyb3d8bbwe\\LocalState\\DiagOutputDir\\ArtCraft.GridCraft.0.19.1-26-11-28-19-49-26.log\r\n";

        static void TestTodosLosUsuarios2048()
        {
            Check(MsiLogAnalyzer.AsksForAllUsers(MsiLogAnalyzer.Analyze(LogArtCraft2048)), "el registro pide ALLUSERS=1");
            Check(!MsiLogAnalyzer.AsksForAllUsers(MsiLogAnalyzer.Analyze("MSI (c) (A4:5C) [19:49:26:901]: Product: X -- A newer version of X is already installed.\r\n")), "otro motivo: no");
            Check(!MsiLogAnalyzer.AsksForAllUsers((MsiDiagnosis)null), "sin registro: no");
            var oldLog = MsiLogAnalyzer.LogForTests;
            try
            {
                MsiLogAnalyzer.LogForTests = delegate(string path) { return path.EndsWith("ArtCraft.GridCraft.0.19.1-26-11-28-19-49-26.log") ? LogArtCraft2048 : null; };
                var prog = Registro(Uninst + "{5D9E3A51-7C0B-4C55-9E8A-1F0A2B3C4D5E}", "GridCraft", "0.18.0", "Learning Machines LLC", @"C:\Program Files\GridCraft\",
                                    "MsiExec.exe /X{5D9E3A51-7C0B-4C55-9E8A-1F0A2B3C4D5E}", null, null, true);
                foreach (string alcance in new[] { "Equipo", "Usuario" })
                {
                    prog.Scope = alcance;
                    var pedidos = new List<string>();
                    var wp = new WingetProvider();
                    wp.SimulateVersion("1.29.380");
                    wp.RunForTests = delegate(string args)
                    {
                        pedidos.Add(args);
                        if (args.StartsWith("upgrade") && args.Contains("--custom")) return Salida(0, "Instalado correctamente");
                        if (args.StartsWith("upgrade")) return Salida(0x8A150049, SalidaArtCraft2048);
                        return Salida(0x8A150014, "");
                    };
                    var c = FilaWinget("GridCraft", "ArtCraft.GridCraft", "0.18.0", "0.19.1");
                    wp.Install(ContextoSimulado(true, prog), new List<UpdateCandidate> { c }, delegate(UpdateCandidate x) { });
                    string conAll = pedidos.Find(delegate(string a) { return a.Contains("--custom \"ALLUSERS=1\""); });
                    if (alcance == "Equipo")
                    {
                        Check(conAll != null && conAll.Contains("--id \"ArtCraft.GridCraft\""), "instalado para todos: se repite con ALLUSERS=1 (" + string.Join(" | ", pedidos.ToArray()) + ")");
                        Check(!c.Result.Contains("1603"), "y ya no queda el 1603: " + c.Status + " " + c.Result);
                    }
                    else Check(conAll == null, "instalado para el usuario: no se fuerza para todos");
                }
            }
            finally { MsiLogAnalyzer.LogForTests = oldLog; }
        }

        static void TestOtraInstalacionEnCurso2048()
        {
            Check(WingetProvider.IsInstallInProgress(0x8A150102, ""), "winget 0x8A150102");
            Check(WingetProvider.IsInstallInProgress(0x8A150049, "Ya hay otra instalación en curso. Inténtelo de nuevo más tarde.\r\nError del instalador con el código de salida: 1618"), "MSI 1618");
            Check(!WingetProvider.IsInstallInProgress(0x8A150049, "Error del instalador con el código de salida: 1603"), "1603: no");
            Check(!WingetProvider.IsInstallInProgress(0, ""), "éxito: no");
            var oldBusy = MsiBusy.BusyForTests;
            int oldPoll = MsiBusy.PollMsForTests;
            try
            {
                int consultas = 0;
                MsiBusy.BusyForTests = delegate { consultas++; return consultas < 3; };
                MsiBusy.PollMsForTests = 5;
                var pedidos = new List<string>();
                var wp = new WingetProvider();
                wp.SimulateVersion("1.29.380");
                wp.RunForTests = delegate(string args)
                {
                    pedidos.Add(args);
                    if (!args.StartsWith("upgrade")) return Salida(0x8A150014, "");
                    return pedidos.FindAll(delegate(string a) { return a.StartsWith("upgrade"); }).Count == 1
                        ? Salida(0x8A150102, "Ya hay otra instalación en curso. Inténtelo de nuevo más tarde.\r\nError del instalador con el código de salida: 1618")
                        : Salida(0, "Instalado correctamente");
                };
                var c = FilaWinget("Microsoft GameInput", "Microsoft.GameInput", "4.0.306.0", "4.1.315");
                wp.Install(ContextoSimulado(true), new List<UpdateCandidate> { c }, delegate(UpdateCandidate x) { });
                Eq(2, pedidos.FindAll(delegate(string a) { return a.StartsWith("upgrade"); }).Count, "se esperó y se repitió una vez");
                Check(consultas >= 3, "esperó a que Windows Installer quedara libre (" + consultas + " consultas)");
                Check(c.Status != UpdateStatus.Fallida, "y se actualizó: " + c.Status + " " + c.Result);
            }
            finally { MsiBusy.BusyForTests = oldBusy; MsiBusy.PollMsForTests = oldPoll; }
            Check(MsiBusy.MutexName == @"Global\_MSIExecute" && MsiBusy.MaxWaitMs == 600000, "el mutex de Windows Installer, hasta 10 minutos");
        }

        static void TestLogiOptions2048()
        {
            // Lo que documenta Logitech: «logioptionsplus_installer.exe /quiet /uninstall».
            Eq("/uninstall /quiet", ProgramRules.KnownSilentUninstall(@"C:\Program Files\LogiOptionsPlus\logioptionsplus_installer.exe", "/uninstall"), "agrega /quiet");
            Eq("/uninstall /quiet", ProgramRules.KnownSilentUninstall("\"C:\\Program Files\\LogiOptionsPlus\\logioptionsplus_installer.exe\"", ""), "agrega los dos");
            Check(ProgramRules.KnownSilentUninstall(@"C:\X\otro.exe", "/uninstall") == null, "otro desinstalador: no se inventa nada");
            var logi = Registro(Uninst + "LogiOptionsPlus", "Logi Options+", "2.9.1013853", "Logitech", @"C:\Program Files\LogiOptionsPlus\",
                                "\"C:\\Program Files\\LogiOptionsPlus\\logioptionsplus_installer.exe\" /uninstall", null, null, false);
            string why;
            var plan = ProgramRules.PlanUninstall(logi, false, out why);
            Check(plan != null && plan.Args == "/uninstall /quiet", "Logi Options+ se desinstala en silencio: " + (plan != null ? plan.Args : why));

            // Un desinstalador sin forma silenciosa: con alguien frente a la pantalla se usa su ventana (sólo para él).
            var otro = Registro(Uninst + "Raro", "Programa Raro", "1.0", "Raro SA", @"C:\Program Files\Raro\", "\"C:\\Program Files\\Raro\\desinstalar.exe\"", null, null, false);
            Check(ProgramRules.PlanUninstall(otro, false, out why) == null && ProgramRules.PlanUninstall(otro, true, out why) != null, "sin silencio, con ventana sí");
            var oldPolicy = UpdateManager.PolicyForTests;
            var oldManifest = WingetDirect.ManifestForTests;
            try
            {
                UpdateManager.PolicyForTests = new Policy();
                WingetDirect.ManifestForTests = delegate(string u) { return null; };   // sin internet: no hay manifiesto
                foreach (bool sinNadie in new[] { false, true })
                {
                    var avisos = new List<string>();
                    var wp = new WingetProvider { Unattended = sinNadie };
                    wp.SimulateVersion("1.29.380");
                    wp.RunForTests = delegate(string args)
                    {
                        if (args.StartsWith("upgrade")) return Salida(WingetDirect.TechMismatch, "Se encontró una versión más reciente, pero la tecnología de instalación es diferente de la versión actual instalada.");
                        return Salida(0x8A150014, "");
                    };
                    var c = FilaWinget("Programa Raro", "Raro.Programa", "1.0", "2.0");
                    wp.Install(ContextoSimulado(true, otro), new List<UpdateCandidate> { c }, delegate(UpdateCandidate x) { avisos.Add(x.Result ?? ""); });
                    if (!sinNadie)
                        Check(avisos.Exists(delegate(string r) { return r.Contains("Su desinstalador no tiene modo silencioso: confirmá la desinstalación en su ventana"); }),
                              "con alguien: se abre el desinstalador (" + c.Result + ")");
                    else
                        Check(c.Result.Contains("su desinstalador no tiene modo silencioso") && c.Result.Contains("sin nadie frente a la pantalla"), "sin nadie: se dice por qué (" + c.Result + ")");
                    Check(!wp.Interactive, "el proveedor vuelve a como estaba");
                }
            }
            finally { UpdateManager.PolicyForTests = oldPolicy; WingetDirect.ManifestForTests = oldManifest; }
        }

        static void TestAprovisionadoAunqueAviseError2048()
        {
            Check(WingetProvider.AllAtLeast(new List<string> { "1.2026.1026.100" }, "1.2026.1026.100"), "quedó la ofrecida");
            Check(WingetProvider.AllAtLeast(new List<string> { "1.2026.1101.0", "1.2026.1026.100" }, "1.2026.1026.100"), "o más nuevas");
            Check(!WingetProvider.AllAtLeast(new List<string> { "1.2026.1026.100", "1.2023.1011.100" }, "1.2026.1026.100"), "si queda la vieja: no");
            Check(!WingetProvider.AllAtLeast(new List<string>(), "1.2026.1026.100") && !WingetProvider.AllAtLeast(null, "1.0"), "que no figure no alcanza");
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            string m = Leer(raiz, "src/Actualizador.Engine/Updates/WingetProvider.Machine.cs");
            int iCheck = m.IndexOf("if (AllAtLeast(after, c.AvailableVersion))", StringComparison.Ordinal);
            int iFail = m.IndexOf("al aprovisionarlo directamente, Windows respondió: \" + Fmt.Truncate(error, 300)", StringComparison.Ordinal);
            Check(iCheck > 0 && iFail > iCheck, "antes de dar la falla se pregunta qué versión quedó");
        }

        static void TestVersion2048()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.48") >= 0, "Actualizador 2.0.48 o posterior: " + AppInfo.Version);
        }
    }
}
