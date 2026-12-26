// Pruebas de la 2.0.75 (usuario, 26/12/2026: «Microsoft Teams classic: Microsoft lo discontinuó y no hay versión nueva. Hay que
// desinstalarlo junto con Teams Machine-Wide Installer; el Teams nuevo ya está instalado. Actualizador lo muestra Al día y está mal»).
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        // Como en la computadora del cliente (diagnóstico de las 15:29).
        static InstalledProgram TeamsClasico2075()
        {
            return new InstalledProgram
            {
                Name = "Microsoft Teams classic", Version = "1.8.00.27654", Publisher = "Microsoft Corporation", Scope = "Usuario actual",
                RegistryKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\Teams",
                UninstallString = "\"C:\\Users\\soportetecnico\\AppData\\Local\\Microsoft\\Teams\\Update.exe\" --uninstall"
            };
        }

        static InstalledProgram TeamsMaquina2075()
        {
            return new InstalledProgram
            {
                Name = "Teams Machine-Wide Installer", Version = "1.4.0.4167", Publisher = "Microsoft Corporation", Scope = "Equipo", IsWindowsInstaller = true,
                RegistryKey = @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{731F6BAA-A986-45A4-8936-7C3AAAAA760B}",
                UninstallString = "MsiExec.exe /I{731F6BAA-A986-45A4-8936-7C3AAAAA760B}"
            };
        }

        static void TestTeamsClasico2075()
        {
            Check(RetiredProvider.RuleFor(TeamsClasico2075()) != null && RetiredProvider.RuleFor(TeamsMaquina2075()) != null, "se reconocen Teams classic y su instalador para el equipo");
            var viejoSinClassic = new InstalledProgram { Name = "Microsoft Teams", Version = "1.6.00.4472", UninstallString = @"C:\Users\x\AppData\Local\Microsoft\Teams\Update.exe --uninstall" };
            var nuevoComoPrograma = new InstalledProgram { Name = "Microsoft Teams", Version = "26334.1708.5530.6563" };
            var addin = new InstalledProgram { Name = "Microsoft Teams Meeting Add-in for Microsoft Office", Version = "1.26.25904" };
            Check(RetiredProvider.RuleFor(viejoSinClassic) != null, "el clásico registrado como «Microsoft Teams» 1.x con su Update.exe, también");
            Check(RetiredProvider.RuleFor(nuevoComoPrograma) == null && RetiredProvider.RuleFor(addin) == null &&
                  RetiredProvider.RuleFor(new InstalledProgram { Name = "Microsoft Teams (personal)", Version = "26149.701.4759.8860" }) == null,
                  "el Teams nuevo, el personal y el complemento de Outlook no se tocan");

            var ctx = ContextoSimulado(true);
            ctx.Programs.Add(TeamsClasico2075());
            ctx.Programs.Add(TeamsMaquina2075());
            ctx.Programs.Add(addin);
            ctx.Appx.Add(new AppxInfo { Name = "MSTeams", Version = "26334.1708.5530.6563", FamilyName = "MSTeams_8wekyb3d8bbwe" });
            var filas = new List<UpdateCandidate>();
            var notas = new List<string>();
            new RetiredProvider().Scan(ctx, filas, notas);
            Check(filas.Count == 2, "dos filas para desinstalar: " + filas.Count);
            var clasico = filas.Find(delegate(UpdateCandidate c) { return c.Name == "Microsoft Teams classic"; });
            var maquina = filas.Find(delegate(UpdateCandidate c) { return c.Name == "Teams Machine-Wide Installer"; });
            Check(clasico != null && clasico.Status == UpdateStatus.Disponible && clasico.Installable && clasico.Recommended && clasico.AvailableVersion == RetiredProvider.RemoveText &&
                  clasico.Detail.Contains("1/7/2025") && clasico.Detail.Contains("El Teams nuevo ya está instalado (Microsoft Teams 26334.1708.5530.6563)"),
                  "Teams classic: no «Al día», para desinstalar, marcado (el nuevo está): " + (clasico == null ? "" : clasico.Detail));
            Check(maquina != null && maquina.Installable && maquina.Recommended && maquina.Detail.Contains("Se desinstala primero"), "Machine-Wide Installer, también");
            Check(UpdateGroups.Of(clasico) == UpdateGroup.ParaActualizar, "aparece en «Para actualizar»");
            Check(notas.Exists(delegate(string n) { return n.StartsWith("2 programas instalados están discontinuados"); }), "y se dice en la búsqueda: " + string.Join(" | ", notas.ToArray()));

            // Las filas de winget («Al día», «convive con…») se reemplazan por la de desinstalar.
            var todas = new List<UpdateCandidate>(filas);
            todas.Add(new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Microsoft Teams classic", InstalledVersion = "1.8.00.27654", AvailableVersion = "1.8.00.27654", Status = UpdateStatus.AlDia, ProviderName = WingetProvider.ProviderId });
            todas.Add(new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Teams Machine-Wide Installer", InstalledVersion = "1.4.0.4167", Status = UpdateStatus.AlDia, ProviderName = WingetProvider.ProviderId });
            todas.Add(new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Microsoft Teams", InstalledVersion = "26334.1708.5530.6563", Status = UpdateStatus.AlDia, ProviderName = WingetProvider.ProviderId });
            Eq(2, RetiredProvider.Supersede(todas), "se quitan las dos filas de winget");
            Check(todas.Count == 3 && todas.Exists(delegate(UpdateCandidate c) { return c.Name == "Microsoft Teams" && c.ProviderName == WingetProvider.ProviderId; }), "el Teams nuevo queda como estaba");

            // Desinstalar: primero el de todo el equipo (si no, vuelve a instalar el clásico), con msiexec como administrador; el de la cuenta,
            // con su Update.exe y como el usuario.
            var oldRun = OldCopies.RunForTests;
            var oldNow = OldCopies.ProgramsNowForTests;
            var oldExists = OldCopies.FileExistsForTests;
            try
            {
                var instalados = new List<InstalledProgram> { TeamsClasico2075(), TeamsMaquina2075() };
                var llamadas = new List<string>();
                OldCopies.FileExistsForTests = delegate(string f) { return true; };
                OldCopies.ProgramsNowForTests = delegate { return new List<InstalledProgram>(instalados); };
                OldCopies.RunForTests = delegate(string e, string a, bool comoUsuario)
                {
                    llamadas.Add(System.IO.Path.GetFileName(e.Replace('\\', '/')) + " " + a + (comoUsuario ? " [usuario]" : " [admin]"));
                    instalados.RemoveAt(a.Contains("{731F6BAA") ? 1 : 0);
                    var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r;
                };
                var man = new UpdateManager(new IUpdateProvider[] { new RetiredProvider() });
                man.HistoryPath = "";
                man.RepeatUntilDone = false;
                var rep = UpdateSession.Create(ctx);
                rep.Updates.AddRange(filas);
                man.Install(ctx, rep, new List<UpdateCandidate> { clasico, maquina }, false, delegate(UpdateCandidate x) { });
                Check(llamadas.Count == 2 && llamadas[0].StartsWith("msiexec.exe /x {731F6BAA-A986-45A4-8936-7C3AAAAA760B} /qn") && llamadas[0].EndsWith("[admin]") &&
                      llamadas[1] == "Update.exe --uninstall -s [usuario]", "en orden y en silencio: " + string.Join(" | ", llamadas.ToArray()));
                Check(clasico.Status == UpdateStatus.Instalada && maquina.Status == UpdateStatus.Instalada && clasico.InstalledVersion == "(desinstalado)" &&
                      clasico.Result.StartsWith("Se desinstaló"), "quedan desinstalados: " + clasico.Status + " · " + clasico.Result);
                var hist = UpdateHistory.FromBatch(new List<UpdateCandidate> { clasico }, new Dictionary<UpdateCandidate, string> { { clasico, "1.8.00.27654" } }, DateTime.Now, "interfaz", true);
                Check(hist.Count == 1 && hist[0].To == "(desinstalado)", "el historial dice «→ (desinstalado)»: " + (hist.Count > 0 ? hist[0].To : ""));
            }
            finally { OldCopies.RunForTests = oldRun; OldCopies.ProgramsNowForTests = oldNow; OldCopies.FileExistsForTests = oldExists; }

            // Sin el Teams nuevo: se muestra para desinstalar, pero no se marca solo.
            var ctx2 = ContextoSimulado(true);
            ctx2.Programs.Add(TeamsClasico2075());
            var sinNuevo = new List<UpdateCandidate>();
            new RetiredProvider().Scan(ctx2, sinNuevo, new List<string>());
            Check(sinNuevo.Count == 1 && sinNuevo[0].Installable && !sinNuevo[0].Recommended && sinNuevo[0].Detail.Contains("Antes, instalá el Teams nuevo"),
                  "sin el Teams nuevo, no se marca solo y dice qué instalar: " + (sinNuevo.Count > 0 ? sinNuevo[0].Detail : ""));
            // De otra cuenta: no se desinstala desde acá (correría con otro usuario).
            var otra = TeamsClasico2075();
            otra.Scope = @"Usuario PC\aramirez";
            var ctx3 = ContextoSimulado(true);
            ctx3.Programs.Add(otra);
            var deOtra = new List<UpdateCandidate>();
            new RetiredProvider().Scan(ctx3, deOtra, new List<string>());
            Check(deOtra.Count == 1 && !deOtra[0].Installable && deOtra[0].NotFromHere && deOtra[0].Detail.Contains("otra cuenta (PC\\aramirez)") &&
                  UpdateManager.MakeManualActionable(deOtra) == 0, "el de otra cuenta se explica y no se toca: " + (deOtra.Count > 0 ? deOtra[0].Detail : ""));
            Check(Actualizador.Core.Security.Policy.SourceIds.Length > 0 && Array.IndexOf(Actualizador.Core.Security.Policy.SourceIds, RetiredProvider.ProviderId) >= 0, "la empresa lo puede apagar por política");
        }

        static void TestVersion2075()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.75") >= 0, "Actualizador 2.0.75 o posterior: " + AppInfo.Version);
        }
    }
}
