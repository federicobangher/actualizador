// Pruebas de la 2.0.80 (diagnóstico del usuario, 31/12/2026 00:32, Windows 11 26H2 con la 2.0.79).
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestClaudeSeActualizaSola2080()
        {
            // Claude 19.39161.4.0 → 19.56994.1: winget falló cuatro veces en el mes (0x80070002) y la app se fue actualizando sola.
            var claude = Fila2028(UpdateKind.Programa, "Claude", "19.56994.1");
            claude.InstalledVersion = "19.39161.4.0";
            claude.Identifier = "Anthropic.Claude";
            claude.ProviderName = WingetProvider.ProviderId;
            claude.Installable = true;
            claude.Recommended = true;
            claude.Status = UpdateStatus.Disponible;
            var zoom = Fila2028(UpdateKind.Programa, "Zoom Workplace (64-bit)", "7.3.55624");
            zoom.InstalledVersion = "7.2.51704";
            zoom.Identifier = "Zoom.Zoom";
            zoom.ProviderName = WingetProvider.ProviderId;
            zoom.Installable = true;
            zoom.Recommended = true;
            zoom.Status = UpdateStatus.Disponible;
            var ignorada = Fila2028(UpdateKind.Programa, "Claude", "19.56994.1");
            ignorada.Identifier = "Anthropic.Claude";
            ignorada.ProviderName = WingetProvider.ProviderId;
            ignorada.Installable = true;
            ignorada.Status = UpdateStatus.Disponible;
            ignorada.IgnoredBy = "usuario";
            var lista = new List<UpdateCandidate> { claude, zoom, ignorada };

            Eq(1, SelfUpdatingApps.Apply(lista), "sólo la fila de Claude cambia (la ignorada y Zoom no)");
            Check(!claude.Installable && !claude.Recommended && claude.NotFromHere && claude.Status == UpdateStatus.Disponible,
                  "Claude: sin marcar y sin instalarse desde acá, pero sigue desactualizada");
            Check(claude.Detail.StartsWith("Claude se actualiza sola: según Anthropic, busca una versión nueva cada cuatro horas") && claude.Detail.Contains("0x80070002"),
                  "dice por qué: " + claude.Detail);
            Check(UpdateGroups.Of(claude) == UpdateGroup.Opcional && !UpdateGroups.KnownOutdated(claude), "va a «Disponibles», no a «Al día»");
            Check(zoom.Installable && zoom.Recommended && ignorada.Installable, "lo demás no se toca");
            Eq(0, UpdateManager.MakeManualActionable(new List<UpdateCandidate> { claude }), "no abre ninguna página");
            Check(!claude.Installable, "sigue sin instalarse desde acá");
            var queda = AutoUpdate.Remaining(new List<UpdateCandidate> { claude, zoom });
            Check(queda.Count == 1 && queda[0].Name == zoom.Name, "el aviso no la recuerda cada media hora");
            Check(SelfUpdatingApps.NoteFor("anthropic.claude") != null && SelfUpdatingApps.NoteFor("Anthropic.ClaudeCode") == null, "por su identificador exacto de winget");

            string raiz = Raiz();
            if (raiz == null) return;
            string gestor = Leer(raiz, "src/Actualizador.Engine/Updates/UpdateManager.cs");
            Check(gestor.IndexOf("SelfUpdatingApps.Apply(all)", StringComparison.Ordinal) > 0 &&
                  gestor.IndexOf("SelfUpdatingApps.Apply(all)", StringComparison.Ordinal) < gestor.IndexOf("int manuales = MakeManualActionable(all);", StringComparison.Ordinal),
                  "se aplica en cada búsqueda, antes de decidir qué abre su página");
        }

        static void TestCopilotYaActualizado2080()
        {
            // «Copilot (para todos los usuarios)»: winget como servicio respondió «no hay una actualización aplicable» porque la misma
            // instalación ya se había actualizado en la fila del usuario. Ya ve la 159.0.4402.78: no es una falla.
            var oldSys = SystemWinget.RunForTests;
            var oldExe = WingetProvider.OfficialExeForTests;
            var oldProv = WingetProvider.ProvisionForTests;
            try
            {
                var w = new WingetRow { Name = "Copilot", Id = "Microsoft.CopilotEXE", Version = "159.0.4402.55", Available = "159.0.4402.78", Source = "winget" };
                var output = new List<UpdateCandidate>();
                WingetProvider.AddMachineRows(new List<WingetRow> { w }, null, null, output, true);
                var c = output[0];
                int directas = 0;
                WingetProvider.OfficialExeForTests = delegate(string u, string a) { directas++; return 0; };
                WingetProvider.ProvisionForTests = delegate(string u) { directas++; return Salida(0, "PROV-OK"); };
                SystemWinget.RunForTests = delegate(string args)
                {
                    if (args.StartsWith("upgrade")) return Salida(0x8A15002B, "No se encontró ninguna actualización aplicable.");
                    return Salida(0, TablaWinget(CabWinget2021, new[] { "Copilot", "Microsoft.CopilotEXE", "159.0.4402.78", "", "winget" }));
                };
                var wp = new WingetProvider();
                wp.SimulateVersion("1.30.320");
                wp.Install(ContextoSimulado(true), new List<UpdateCandidate> { c }, delegate(UpdateCandidate x) { });
                Check(c.Status == UpdateStatus.AlDia && directas == 0 && c.InstalledVersion == "159.0.4402.78" &&
                      c.Result.StartsWith("Ya estaba en la 159.0.4402.78 para todo el equipo"), "ya estaba actualizada, no falló: " + c.Status + " · " + c.Result);

                // Si todavía se ve la vieja, sigue por el aprovisionamiento como antes.
                output.Clear();
                WingetProvider.AddMachineRows(new List<WingetRow> { new WingetRow { Name = "Copilot", Id = "Microsoft.CopilotEXE", Version = "159.0.4402.55", Available = "159.0.4402.78", Source = "winget" } }, null, null, output, true);
                c = output[0];
                SystemWinget.RunForTests = delegate(string args)
                {
                    if (args.StartsWith("upgrade")) return Salida(0x8A15002B, "");
                    return Salida(0, TablaWinget(CabWinget2021, new[] { "Copilot", "Microsoft.CopilotEXE", "159.0.4402.55", "", "winget" }));
                };
                wp.Install(ContextoSimulado(true), new List<UpdateCandidate> { c }, delegate(UpdateCandidate x) { });
                Check(c.Status != UpdateStatus.AlDia && c.Status != UpdateStatus.Instalada || directas > 0, "con la vieja a la vista no se da por actualizada: " + c.Status + " · " + c.Result);
            }
            finally { SystemWinget.RunForTests = oldSys; WingetProvider.OfficialExeForTests = oldExe; WingetProvider.ProvisionForTests = oldProv; }
        }

        static void TestErroresDeWindowsConCodigo2080()
        {
            // Microsoft.UI.Xaml.2.8 para todos los usuarios: el error quedaba en «Excepción al llamar a "Wait"… "Se han producido uno o
            // varios errores."». Ahora sale el error de Windows de adentro, con su código.
            string guion = WingetProvider.StageAndProvisionScript(@"C:\Windows\Temp\Actualizador-x\x.appx", "Microsoft.UI.Xaml.2.8_8wekyb3d8bbwe");
            Check(guion.Contains("$e=$_.Exception.GetBaseException()") && guion.Contains("-not ($e -is [System.Management.Automation.RuntimeException])") &&
                  guion.Contains("('{0:X8}' -f $e.HResult)") && guion.IndexOf('"') < 0, "el error de adentro, con su código y sin comillas dobles: " + guion);
            string prov = WingetProvider.ProvisionScript(@"C:\Windows\Temp\Actualizador-x\x.appx");
            Check(prov.Contains("'PROV-ERR: '+$_.Exception.Message.Trim()+' (0x'+('{0:X8}' -f $_.Exception.HResult)+')'") && prov.Contains("$newer=-2147009274"),
                  "Add-AppxProvisionedPackage también dice el código: " + prov);
        }

        static void TestVersion2080()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.80") >= 0, "Actualizador 2.0.80 o posterior: " + AppInfo.Version);
        }
    }
}
