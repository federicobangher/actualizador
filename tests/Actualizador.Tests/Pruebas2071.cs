// Pruebas de la 2.0.71 (usuario, 26/12/2026): «la opción de cerrar programa o app para actualizar tiene que aparecer siempre y no suele
// aparecer». La confirmación la escondía si en ese momento no veía nada abierto, y no veía: los navegadores, las apps de la Store,
// los MSI sin InstallLocation (Double Commander) ni lo de los fabricantes sin el nombre de su proceso en el catálogo.
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static InstalledProgram DobleComander2071()
        {
            const string codigo = "{0A534F6D-41DF-4E93-BC0B-ED1A00C7AD62}";
            return new InstalledProgram
            {
                Name = "Double Commander", Version = "1.2.12", Publisher = "Alexander Koblov", InstallLocation = "", IsWindowsInstaller = true,
                DisplayIcon = @"C:\WINDOWS\Installer\" + codigo + @"\ProductIcon", UninstallString = "MsiExec.exe /X" + codigo,
                RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + codigo
            };
        }

        static void TestCerrarSiempre2071()
        {
            var oldMsi = RunningPrograms.MsiFoldersForTests;
            var oldSnap = RunningPrograms.SnapshotForTests;
            try
            {
                RunningPrograms.MsiFoldersForTests = delegate(string code) { return new List<string> { @"C:\Program Files\Double Commander" }; };
                var dc = DobleComander2071();
                var carpetas = RunningPrograms.FoldersOf(dc);
                Check(carpetas.Count == 1 && carpetas[0] == @"C:\Program Files\Double Commander", "un MSI sin InstallLocation: la carpeta sale de Windows Installer: " + string.Join(" | ", carpetas.ToArray()));
                Eq("", RunningPrograms.FolderOf(dc), "con una sola carpeta (lo de antes) no había ninguna");
                var raro = new InstalledProgram { Name = "Raro", InstallLocation = @"C:\Program Files", DisplayIcon = @"C:\Windows\System32\shell32.dll,3" };
                Check(RunningPrograms.FoldersOf(raro).Count == 0, "Program Files o Windows nunca (se cerraría medio sistema)");

                var abiertos = new List<RunningProcess>
                {
                    new RunningProcess { Pid = 501, Name = "doublecmd.exe", Path = @"C:\Program Files\Double Commander\doublecmd.exe", SessionId = 1 },
                    new RunningProcess { Pid = 502, Name = "CalculatorApp.exe", Path = @"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator_11.2405.2.0_x64__8wekyb3d8bbwe\CalculatorApp.exe", SessionId = 1 },
                    new RunningProcess { Pid = 503, Name = "explorer.exe", Path = @"C:\Windows\explorer.exe", SessionId = 1 },
                    new RunningProcess { Pid = 504, Name = "spoolsv.exe", Path = @"C:\Program Files\Double Commander\spoolsv.exe", SessionId = 0, IsService = true }
                };
                RunningPrograms.SnapshotForTests = delegate { return abiertos; };
                Check(RunningPrograms.InFolders(abiertos, new List<string> { @"C:\Program Files\Double Commander", @"C:\Program Files\Double Commander" }).Count == 2, "sin repetir");

                // winget (Double Commander por MSI)
                var ctx = ContextoSimulado(true);
                ctx.Programs.Add(dc);
                ctx.ProgramsLoaded = true;
                var fila = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Double Commander", InstalledVersion = "1.2.12", AvailableVersion = "1.2.13",
                                                 ProviderName = WingetProvider.ProviderId,
                                                 ProviderTag = new WingetRow { Name = "Double Commander", Id = "alexx2000.DoubleCommander", Version = "1.2.12", Available = "1.2.13", Source = "winget" } };
                var abiertosDc = UpdateManager.RunningFor(ctx, fila, abiertos);
                Check(abiertosDc.Count == 1 && abiertosDc[0].Name == "doublecmd.exe", "winget: Double Commander abierto se ve (no el servicio): " + abiertosDc.Count);
                var conf = UpdateManager.FindRunning(ctx, new List<UpdateCandidate> { fila });
                Check(conf.Count == 1, "la confirmación lo ofrece cerrar");

                // de GitHub o de un fabricante sin el nombre del proceso en el catálogo
                var plan = new VendorPlan();
                plan.Programs.Add(dc);
                var filaGh = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Double Commander", ProviderName = VendorProvider.ProviderId, ProviderTag = plan };
                Check(UpdateManager.RunningFor(ctx, filaGh, abiertos).Count == 1, "de GitHub: también por sus carpetas");

                // app de la Store (winget msstore)
                Check(RunningPrograms.IsStorePackageFolder(@"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator_11.2405.2.0_x64__8wekyb3d8bbwe"), "carpeta de un paquete");
                Check(!RunningPrograms.IsStorePackageFolder(@"C:\Program Files\WindowsApps") && !RunningPrograms.IsStorePackageFolder(@"C:\Program Files\Calculadora"), "WindowsApps sola, o una carpeta común, no");
                ctx.Appx.Add(new AppxInfo { Name = "Microsoft.WindowsCalculator", DisplayName = "Calculadora de Windows", InstallLocation = @"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator_11.2405.2.0_x64__8wekyb3d8bbwe" });
                ctx.Appx.Add(new AppxInfo { Name = "Microsoft.VCLibs.140.00", DisplayName = "Calculadora de Windows", IsFramework = true, InstallLocation = @"C:\Program Files\WindowsApps\Microsoft.VCLibs.140.00_14.0.33519.0_x64__8wekyb3d8bbwe" });
                ctx.AppxLoaded = true;
                var app = new UpdateCandidate { Kind = UpdateKind.Store, Name = "Calculadora de Windows", ProviderName = WingetProvider.ProviderId,
                                                ProviderTag = new WingetRow { Name = "Calculadora de Windows", Id = "9WZDNCRFHVN5", Source = "msstore" } };
                Check(UpdateManager.CanBeOpen(app), "una app de la Store puede estar abierta");
                var abiertaApp = UpdateManager.RunningFor(ctx, app, abiertos);
                Check(abiertaApp.Count == 1 && abiertaApp[0].Name == "CalculatorApp.exe", "la app abierta se ve: " + abiertaApp.Count);
                Check(RunningPrograms.StoreAppFolders(ctx.Appx, "Calculadora de Windows").Count == 1, "los marcos de trabajo (VCLibs) no");

                Check(!UpdateManager.CanBeOpen(new UpdateCandidate { Kind = UpdateKind.WindowsUpdate }) && !UpdateManager.CanBeOpen(new UpdateCandidate { Kind = UpdateKind.Controlador }),
                      "Windows Update y los controladores no se «cierran»");
            }
            finally { RunningPrograms.MsiFoldersForTests = oldMsi; RunningPrograms.SnapshotForTests = oldSnap; }

            string raiz = Raiz();
            if (raiz == null) return;
            string dlg = Leer(raiz, "src/Actualizador.App/InstallConfirmForm.cs");
            Check(dlg.Contains("else if (selected != null && selected.Exists(UpdateManager.CanBeOpen))") && dlg.Contains("(ahora no hay ninguno abierto)"),
                  "la confirmación muestra la opción siempre que haya programas o apps, aunque ahora no haya nada abierto");
            string wg = Leer(raiz, "src/Actualizador.Engine/Updates/WingetProvider.Install.cs");
            Check(wg.Contains("string openNames = HandleRunning(ctx, c, prog, changed);") && wg.Contains("var open = UpdateManager.RunningFor(ctx, c, RunningPrograms.Snapshot());"),
                  "winget lo revisa otra vez justo antes de instalar cada uno, también las apps de la Store");
            string br = Leer(raiz, "src/Actualizador.Engine/Updates/BrowserProvider.cs");
            Check(br.Contains("if (CloseRunning && plan.Method != \"acerca\")") && br.Contains("RunningPrograms.CloseForInstall(ctx, c, RunningPrograms.In(RunningPrograms.Snapshot(), InstallFolder(c)), changed)"),
                  "los navegadores se cierran antes si se pidió");
            string um = Leer(raiz, "src/Actualizador.Engine/Updates/UpdateManager.cs");
            Check(um.Contains("if (br != null) { br.Interactive = Interactive; br.CloseRunning = CloseRunning; }"), "el pedido de cerrar llega a los navegadores");
            string vp = Leer(raiz, "src/Actualizador.Engine/Updates/VendorProvider.Install.cs");
            Check(vp.Contains("RunningPrograms.InFolders(RunningPrograms.Snapshot(), RunningPrograms.FoldersOf(plan.Program))"), "lo de los fabricantes y de GitHub, por sus carpetas");
            string auto = Leer(raiz, "src/Actualizador.Aviso/Automatica.cs");
            Check(auto.Contains("manager.CloseRunning = false;"), "la actualización automática sigue sin cerrar nada");
        }

        static void TestVersion2071()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.71") >= 0, "Actualizador 2.0.71 o posterior: " + AppInfo.Version);
        }
    }
}
