// Pruebas de la 2.0.61 (diagnóstico del usuario, 10/12/2026 17:54: «0 correctas, 3 con error»):
//  - Claude 18.35363.2.0 → 18.57950.2: winget dijo «Se instaló correctamente. Reinicie la aplicación para completar la actualización» y la
//    fila quedaba «Falló la instalación: no cambió nada». Es un paquete MSIX abierto: la versión nueva se aplica al cerrarlo.
//  - KB5143579: Windows Update devolvió «En curso» (ResultCode 1, HResult 0) y la fila decía «Falló la instalación: En curso (0x00000000)».
//  - Epic Games Launcher (instalado por usuario, la nueva sólo para el equipo): la fila aconsejaba «Desinstalalo… e instalalo de nuevo»,
//    y desinstalar Epic borra los juegos instalados.
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestReinicieLaAplicacion2061()
        {
            Check(WingetProvider.MentionsAppRestart("Se instaló correctamente. Reinicie la aplicación para completar la actualización."), "winget en castellano");
            Check(WingetProvider.MentionsAppRestart("Successfully installed. Restart the application to complete the upgrade."), "winget en inglés");
            Check(!WingetProvider.MentionsAppRestart("Successfully installed. Restart your PC to finish installation."), "reiniciar el EQUIPO no es reiniciar la aplicación");
            Check(!WingetProvider.MentionsAppRestart("Se instaló correctamente"), "sin pedir nada, no");
            Check(!WingetProvider.MentionsMachineRestart("Reinicie la aplicación para completar la actualización."), "y tampoco cuenta como reiniciar el equipo");

            // El flujo de la fila, como en el equipo del usuario: winget terminó con 0 y sigue la versión vieja.
            var claude = Registro(Uninst + "Claude", "Claude", "18.35363.2.0", "Anthropic", @"C:\Program Files\WindowsApps\Claude_18.35363.2.0_x64__abc",
                                  null, null, null, false);
            var wp = new WingetProvider();
            wp.SimulateVersion("1.30.320");
            wp.RunForTests = delegate(string args)
            {
                return Salida(0, "Encontrado Claude [Anthropic.Claude] Versión 18.57950.2\nEl hash del instalador se verificó correctamente\nIniciando instalación de paquete...\n" +
                                 "Se instaló correctamente. Reinicie la aplicación para completar la actualización.\n");
            };
            wp.ListForTests = delegate(string args)
            {
                return Salida(0, "Nombre Id               Versión      Disponible Origen\n----------------------------------------------------\nClaude Anthropic.Claude 18.35363.2.0 18.57950.2 winget\n");
            };
            var c = FilaWinget("Claude", "Anthropic.Claude", "18.35363.2.0", "18.57950.2");
            wp.Install(ContextoSimulado(true, claude), new List<UpdateCandidate> { c }, delegate(UpdateCandidate x) { });
            Check(c.Status == UpdateStatus.Pendiente, "no es «Falló la instalación»: queda pendiente de cerrar el programa (" + c.Status + ")");
            Check(c.Result.Contains("18.57950.2") && c.Result.Contains(WingetProvider.AppRestartMarker) && c.Result.Contains("Cerralo") && !c.Result.Contains("no cambió nada"),
                  "dice que se instaló y que se aplica al cerrarlo: " + c.Result);
            Eq("18.35363.2.0", c.InstalledVersion, "la instalada sigue siendo la vieja (no figura como al día)");

            // La búsqueda siguiente, con el programa todavía abierto: sigue en «Disponibles» (como lo ve Vigía), sin marcarse ni bajarse de nuevo.
            var ahora = new DateTime(2026, 12, 10, 18, 0, 0);
            var hist = new List<HistoryEntry> { new HistoryEntry { When = ahora.AddMinutes(-15), Kind = UpdateCandidate.KindText(UpdateKind.Programa), Name = "Claude",
                                                                   Offered = "18.57950.2", StatusCode = UpdateStatus.Pendiente.ToString(), Result = c.Result } };
            Check(RepeatGuard.IsAppRestartPending(hist[0]), "el historial la reconoce");
            var fila = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Claude", InstalledVersion = "18.35363.2.0", AvailableVersion = "18.57950.2",
                                             Status = UpdateStatus.Disponible, Installable = true, Recommended = true };
            var o = RepeatGuard.Apply(new List<UpdateCandidate> { fila }, hist, ahora, delegate(DateTime d) { return false; });
            Check(o.WaitingApp == 1 && fila.Status == UpdateStatus.Disponible && fila.ManualOnly && !fila.Recommended && fila.Detail.Contains(WingetProvider.AppRestartMarker),
                  "sigue en «Disponibles», no se marca sola y dice que ya se instaló: " + fila.Detail);
            // Si el equipo se reinició y sigue la vieja, no quedó: se dice eso.
            fila = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Claude", InstalledVersion = "18.35363.2.0", AvailableVersion = "18.57950.2",
                                         Status = UpdateStatus.Disponible, Installable = true, Recommended = true };
            o = RepeatGuard.Apply(new List<UpdateCandidate> { fila }, hist, ahora, delegate(DateTime d) { return true; });
            Check(o.Repeated == 1 && o.WaitingApp == 0 && fila.ManualOnly && fila.Detail.Contains("después de reiniciar"), "reiniciado y sigue la vieja: no quedó: " + fila.Detail);
            // Una versión más nueva publicada después: eso no aplica (otra oferta).
            fila = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Claude", InstalledVersion = "18.35363.2.0", AvailableVersion = "18.60000.1",
                                         Status = UpdateStatus.Disponible, Installable = true, Recommended = true };
            o = RepeatGuard.Apply(new List<UpdateCandidate> { fila }, hist, ahora, delegate(DateTime d) { return false; });
            Check(o.WaitingApp == 0 && !fila.ManualOnly && fila.Recommended, "otra versión ofrecida: se ofrece normal");
        }

        static void TestWindowsUpdateEnCurso2061()
        {
            Check(WindowsUpdateProvider.IsStillInstalling(1, 0), "«En curso» sin error");
            Check(!WindowsUpdateProvider.IsStillInstalling(4, unchecked((int)0x800F081F)), "un error es un error");
            Check(!WindowsUpdateProvider.IsStillInstalling(2, 0), "correcta no es «en curso»");
            var old = WindowsUpdateProvider.RebootPendingForTests;
            try
            {
                WindowsUpdateProvider.RebootPendingForTests = delegate { return false; };
                var c = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "2026-12 Actualización de seguridad (KB5143579) (26300.10251)", InstalledVersion = "No instalada" };
                WindowsUpdateProvider.ApplyInstallResult(c, 1, 0, false, "");
                Check(c.Status == UpdateStatus.Pendiente && c.Result.Contains("sigue instalando") && !c.Result.Contains("0x00000000"),
                      "antes «Falló la instalación: En curso (0x00000000)»; ahora pendiente: " + c.Result);
                Eq("No instalada", c.InstalledVersion, "no se da por instalada");

                WindowsUpdateProvider.RebootPendingForTests = delegate { return true; };
                c = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "KB", InstalledVersion = "No instalada" };
                WindowsUpdateProvider.ApplyInstallResult(c, 1, 0, false, "");
                Check(c.Status == UpdateStatus.RequiereReinicio && c.Result.Contains("al reiniciar"), "con un reinicio pendiente: se termina al reiniciar: " + c.Result);

                c = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "KB" };
                WindowsUpdateProvider.ApplyInstallResult(c, 4, unchecked((int)0x800F081F), false, "");
                Check(c.Status == UpdateStatus.Fallida && c.Result.Contains("0x800F081F"), "un error sigue siendo error: " + c.Result);
                c = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "KB" };
                WindowsUpdateProvider.ApplyInstallResult(c, 2, 0, true, "");
                Check(c.Status == UpdateStatus.RequiereReinicio && c.Result.StartsWith("Instalada; requiere reiniciar"), "correcta con reinicio, como siempre");
            }
            finally { WindowsUpdateProvider.RebootPendingForTests = old; }
        }

        static void TestEpicNoSeDesinstala2061()
        {
            Check(ProgramRules.UninstallRemovesContent("Epic Games Launcher", null) != null, "Epic Games Launcher pierde los juegos al desinstalarse");
            Check(ProgramRules.UninstallRemovesContent("Cualquier nombre", "EpicGames.EpicGamesLauncher") != null, "también por su identificador de winget");
            Check(ProgramRules.UninstallRemovesContent("Steam", "Valve.Steam") != null, "Steam también");
            Check(ProgramRules.UninstallRemovesContent("Epic Online Services", "EpicGames.EpicOnlineServices") == null, "Epic Online Services no (no tiene juegos)");
            Check(ProgramRules.UninstallRemovesContent("LibreOffice", null) == null, "los demás, no");

            const string real = "winget no tiene una actualización aplicable a lo instalado (alcance equipo/usuario, arquitectura, tecnología de instalación o versión de Windows " +
                                "distintos). La versión nueva sólo se publica para instalar en todo el equipo y el programa está instalado sólo para tu usuario (es un MSI: " +
                                "instalarlo así dejaría dos copias). Desinstalalo desde Configuración › Aplicaciones e instalalo de nuevo (como administrador)";
            string epic = ProgramRules.SafeAdvice("Epic Games Launcher", "EpicGames.EpicGamesLauncher", real);
            Check(!epic.Contains("Desinstalalo") && epic.Contains("No lo desinstales") && epic.Contains("juegos") && epic.Contains("se actualiza solo") &&
                  epic.Contains("sólo para tu usuario") && epic.Contains("Ignorar esta versión"), "Epic: el motivo queda, el consejo de desinstalar no: " + epic);
            Eq(real, ProgramRules.SafeAdvice("LibreOffice", "TheDocumentFoundation.LibreOffice", real), "para los demás, el texto tal cual");
            string arch = ProgramRules.SafeAdvice("Steam", "Valve.Steam", ProgramRules.ArchitectureBlockedText("2.10.91.91", "x86", "x64", "Valve.Steam"));
            Check(!arch.Contains("desinstalá la versión") && arch.Contains("No lo desinstales"), "también el de la arquitectura: " + arch);

            string why;
            var epicMsi = Registro(Uninst + "{A2FB1E1A-55D9-4511-A0BF-DEAD0493FBBC}", "Epic Games Launcher", "0.132.0", "Epic Games, Inc.", @"C:\Program Files (x86)\Epic Games\",
                                   "MsiExec.exe /X{A2FB1E1A-55D9-4511-A0BF-DEAD0493FBBC}", null, null, true);
            Check(ProgramRules.PlanUninstall(epicMsi, false, out why) == null && why.Contains("juegos"), "Actualizador nunca lo desinstala solo: " + why);
            Check(OldCopies.Remove(null, epicMsi, null) != null, "ni como «copia vieja»");
            var otro = Registro(Uninst + "{11111111-2222-3333-4444-555555555555}", "Otro", "1.0", "X", @"C:\Program Files\Otro\", "MsiExec.exe /X{11111111-2222-3333-4444-555555555555}", null, null, true);
            Check(ProgramRules.PlanUninstall(otro, false, out why) != null, "los demás se siguen pudiendo desinstalar cuando hace falta");
        }

        static void TestVersion2061()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.61") >= 0, "Actualizador 2.0.61 o posterior: " + AppInfo.Version);
        }
    }
}
