// Pruebas de la 2.0.77 (diagnóstico del usuario, 26/12/2026 19:35: Epic Games Launcher 0.139.0 «falló 3 veces» al actualizar a la
// 1.3.210.0; el usuario: «en la página oficial está la aplicación nueva»). La 0.139.0 es la app nueva de Epic; la 1.3.210.0 de winget es
// el launcher anterior, con el mismo nombre y editor.
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static InstalledProgram EpicNuevo2077(string version)
        {
            return new InstalledProgram
            {
                Name = "Epic Games Launcher", Version = version, Publisher = "Epic Games, Inc.", Scope = "Usuario actual",
                RegistryKey = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Uninstall\EpicGamesLauncher",
                InstallLocation = @"C:\Users\Pc6\AppData\Local\Epic Games\Launcher"
            };
        }

        const string NotasEpic2077 = "<header>Epic Games Launcher Preview</header><h1>Release notes</h1>" +
            "<h2>Version 0.139.0</h2><span>Dec 18, 2026</span><ul><li>Update You can now refresh your Library manually</li></ul>" +
            "<h2>Version 0.137.0</h2><span>Dec 16, 2026</span><h2>Version 0.136.1</h2><span>Dec 15, 2026</span>" +
            "<p>Version 0.120.0: A downloaded launcher update will now install when your computer is idle.</p>";

        static void TestEpicNuevo2077()
        {
            var viejo = new InstalledProgram
            {
                Name = "Epic Games Launcher", Version = "1.3.93.0", Publisher = "Epic Games, Inc.", Scope = "Equipo", IsWindowsInstaller = true,
                RegistryKey = @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\{F2D4B2E1-0000-0000-0000-000000000000}",
                InstallLocation = @"C:\Program Files (x86)\Epic Games\Launcher"
            };
            Check(VendorCatalog.EpicLauncherIsNew(EpicNuevo2077("0.139.0")) && !VendorCatalog.EpicLauncherIsNew(viejo), "se distingue la app nueva (0.x, por usuario) del launcher anterior (1.x)");
            var check = VendorCatalog.Find("epic-games-launcher-nuevo");
            Check(check != null && check.Applies(EpicNuevo2077("0.139.0")) && !check.Applies(viejo) && check.Install == VendorInstall.None && check.SameMajorOnly,
                  "la entrada del catálogo es sólo para la app nueva y no instala nada (se actualiza sola)");
            string url;
            Eq("0.139.0", VendorCatalog.ParsePage(check, NotasEpic2077, out url), "la última de sus notas de versión (aunque la app se llame «Preview»)");
            Check(VendorCatalog.MajorOf("1.3.210.0") == 1 && VendorCatalog.MajorOf("0.139.0") == 0 && VendorCatalog.MajorOf("v24.17.0") == 24 && VendorCatalog.MajorOf("abc") == -1, "versión mayor");

            var old = VendorProvider.FetchForTests;
            try
            {
                VendorProvider.FetchForTests = delegate(string u) { return u == check.Url ? NotasEpic2077 : null; };
                var ctx = ContextoSimulado(true, EpicNuevo2077("0.139.0"));
                var filas = new List<UpdateCandidate>();
                new VendorProvider().Scan(ctx, filas, new List<string>());
                var fila = filas.Find(delegate(UpdateCandidate c) { return c.Name == "Epic Games Launcher"; });
                Check(fila != null && fila.Status == UpdateStatus.AlDia, "Epic 0.139.0: al día con su página oficial: " + (fila == null ? "sin fila" : fila.Status + " · " + fila.Detail));

                // La fila de winget (el launcher anterior, «1.3.210.0») se quita y la del fabricante lo explica.
                var wg = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Epic Games Launcher", InstalledVersion = "0.139.0", AvailableVersion = "1.3.210.0", Status = UpdateStatus.Disponible,
                                               Installable = true, Recommended = true, ProviderName = WingetProvider.ProviderId, Identifier = "EpicGames.EpicGamesLauncher" };
                var todas = new List<UpdateCandidate> { wg, fila };
                UpdateManager.DeduplicateVendor(todas);
                Check(todas.Count == 1 && todas[0] == fila && fila.Detail.Contains("winget ofrece la 1.3.210.0, que es el launcher anterior"),
                      "una sola fila, que explica lo de winget: " + string.Join(" | ", todas.ConvertAll(delegate(UpdateCandidate c) { return c.ProviderName + ": " + c.Detail; }).ToArray()));

                // Las fallas de antes (al intentar la 1.3.210.0) no la vuelven «pendiente».
                var hist = new List<HistoryEntry> { Historia2028("Programas", "Epic Games Launcher", "1.3.210.0", UpdateStatus.Fallida, DateTime.Now.AddMinutes(-10), "winget no tiene una actualización aplicable a lo instalado") };
                Eq(0, RepeatGuard.KeepFailedPending(todas, hist, DateTime.Now, ""), "no queda «Disponible» por las fallas del launcher anterior");
                Check(fila.Status == UpdateStatus.AlDia, "sigue al día");

                // Una versión más vieja: disponible, sin instalarse desde acá (se actualiza sola), con su página.
                var ctx2 = ContextoSimulado(true, EpicNuevo2077("0.137.0"));
                var filas2 = new List<UpdateCandidate>();
                new VendorProvider().Scan(ctx2, filas2, new List<string>());
                var vieja = filas2.Find(delegate(UpdateCandidate c) { return c.Name == "Epic Games Launcher"; });
                Check(vieja != null && vieja.Status == UpdateStatus.Disponible && vieja.AvailableVersion == "0.139.0" && !vieja.Installable && vieja.Detail.Contains("se actualiza sola"),
                      "0.137.0: disponible la 0.139.0, que la app instala sola: " + (vieja == null ? "" : vieja.Detail));

                // Sin poder leer la página oficial, igual no se ofrece el launcher anterior.
                VendorProvider.FetchForTests = delegate(string u) { throw new Exception("sin conexión"); };
                var filas3 = new List<UpdateCandidate>();
                new VendorProvider().Scan(ContextoSimulado(true, EpicNuevo2077("0.139.0")), filas3, new List<string>());
                var error = filas3.Find(delegate(UpdateCandidate c) { return c.Name == "Epic Games Launcher"; });
                var wg2 = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Epic Games Launcher", InstalledVersion = "0.139.0", AvailableVersion = "1.3.210.0", Status = UpdateStatus.Disponible,
                                                Installable = true, Recommended = true, ProviderName = WingetProvider.ProviderId, Identifier = "EpicGames.EpicGamesLauncher" };
                var todas3 = new List<UpdateCandidate> { wg2, error };
                UpdateManager.DeduplicateVendor(todas3);
                Check(error != null && error.Status == UpdateStatus.Error && todas3.Count == 1 && todas3[0] == wg2 && !wg2.Installable && !wg2.Recommended &&
                      wg2.Status == UpdateStatus.NoVerificable && wg2.Detail.Contains("launcher anterior") && UpdateManager.MakeManualActionable(todas3) == 0,
                      "sin la página oficial: «sin verificar», nunca el launcher anterior: " + wg2.Status + " · " + wg2.Detail);

                // El launcher anterior (1.x, para todo el equipo) sigue con winget como siempre.
                VendorProvider.FetchForTests = delegate(string u) { return u == check.Url ? NotasEpic2077 : null; };
                var filas4 = new List<UpdateCandidate>();
                new VendorProvider().Scan(ContextoSimulado(true, viejo), filas4, new List<string>());
                Check(!filas4.Exists(delegate(UpdateCandidate c) { return c.Name == "Epic Games Launcher"; }), "el launcher anterior no lo toma esta entrada");
            }
            finally { VendorProvider.FetchForTests = old; }
        }

        static void TestVersion2077()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.77") >= 0, "Actualizador 2.0.77 o posterior: " + AppInfo.Version);
        }
    }
}
