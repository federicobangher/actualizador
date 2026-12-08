// Pruebas de la 2.0.59. Diagnósticos del usuario (08/12/2026 18:10 y 18:19): «algunos da error y otros abre la página para descargar».
// Telegram Desktop 7.5.2 (GitHub) y UltiMaker Cura 5.14.1 abrían su página; balenaEtcher 2.1.12 se instalaba pero daba error; la
// acumulativa KB5135566 fallaba con 0x800F081F.
using System;
using System.Collections.Generic;
using System.IO;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        const string TgRepo2059 = "telegramdesktop/tdesktop";

        static string TgAsset2059(string name, string sha)
        {
            return "{\"name\":\"" + name + "\",\"browser_download_url\":\"https://github.com/" + TgRepo2059 + "/releases/download/v7.5.2/" + name + "\",\"size\":1000" +
                   (sha != null ? ",\"digest\":\"sha256:" + sha + "\"" : "") + "}";
        }

        /// <summary>La lista de versiones de Telegram: la 7.5.2 con los archivos que se pasen y la 7.5.1 (para que la numeración coincida).</summary>
        static string TgReleases2059(params string[] assets752)
        {
            return "[{\"tag_name\":\"v7.5.2\",\"html_url\":\"https://github.com/" + TgRepo2059 + "/releases/tag/v7.5.2\",\"prerelease\":false,\"draft\":false,\"assets\":[" +
                   string.Join(",", assets752) + "]}," +
                   "{\"tag_name\":\"v7.5.1\",\"html_url\":\"https://github.com/" + TgRepo2059 + "/releases/tag/v7.5.1\",\"prerelease\":false,\"draft\":false,\"assets\":[]}]";
        }

        /// <summary>Los archivos reales de Telegram 7.5.2 (nombres nuevos: «td-setup-win-x64-…»).</summary>
        static string[] TgAssetsReales2059()
        {
            return new[]
            {
                TgAsset2059("td-portable-win-arm-7.5.2.zip", "38a5e245b99b286548b696aa9d7d1ca0f6f03bdb0795f696c6394d82784eccc7"),
                TgAsset2059("td-portable-win-x64-7.5.2.zip", "12d30e921985fe59bf07d261bba0f50d26cf42b2512880290e58518349e453ef"),
                TgAsset2059("td-setup-linux-x64-7.5.2.tar.xz", "c7a750dab53ae250e778d7b9ed2980fc81c78b5e5330ba1343c121e98fc0406b"),
                TgAsset2059("td-setup-mac-7.5.2.dmg", "aeecdbbe2e2a3be1b2c7099d2ba368a5e39160951b5641560a73908408d6a6ed"),
                TgAsset2059("td-setup-win-arm-7.5.2.exe", "56753e91abf2aab3e28678a94808c95f900783ea46537a2a8918e2aba2c6535a"),
                TgAsset2059("td-setup-win-x64-7.5.2.exe", "9e8a7906fcdc01a058595f3dcf1733f428750a7f56f49173d6270640e6c61009"),
                TgAsset2059("td-setup-win-x86-7.5.2.exe", "8e777b38f53f1569af6bcfa982f451675fd06afac1196b95e2e29a2deb153973"),
            };
        }

        static InstalledProgram Telegram2059()
        {
            return new InstalledProgram
            {
                Name = "Telegram Desktop", Version = "7.5.1", Publisher = "Telegram FZ-LLC", Architecture = "x64", Scope = "Usuario actual",
                InstallLocation = @"C:\Users\Pc\AppData\Roaming\Telegram Desktop\", DisplayIcon = @"C:\Users\Pc\AppData\Roaming\Telegram Desktop\Telegram.exe",
                UninstallString = "\"C:\\Users\\Pc\\AppData\\Roaming\\Telegram Desktop\\unins000.exe\"",
                RegistryKey = @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{53F49750-6209-4FBF-9CA8-7A333C87D1ED}_is1"
            };
        }

        const string TgManifest2059 = "PackageIdentifier: Telegram.TelegramDesktop\nPackageVersion: 7.5.1\nInstallers:\n- Architecture: x64\n  InstallerType: inno\n" +
                                      "  InstallerUrl: https://github.com/telegramdesktop/tdesktop/releases/download/v7.5.1/tsetup-x64.7.5.1.exe\n" +
                                      "  InstallerSha256: 0000000000000000000000000000000000000000000000000000000000000000\nManifestType: installer\n";

        /// <summary>Los nombres de archivo nuevos de Telegram: el de x64 para x64, y «arm» es ARM (no «sin arquitectura»).</summary>
        static void TestInstaladoresTelegram2059()
        {
            var rel = GitHubRules.ParseReleaseList(TgReleases2059(TgAssetsReales2059()))[0];
            var x64 = GitHubRules.PickAsset(rel, "x64", false);
            Eq("td-setup-win-x64-7.5.2.exe", x64 != null ? x64.Name : null, "x64: td-setup-win-x64");
            Eq("9e8a7906fcdc01a058595f3dcf1733f428750a7f56f49173d6270640e6c61009", x64 != null ? x64.Sha256 : null, "con el SHA-256 que publica GitHub");
            var x86 = GitHubRules.PickAsset(rel, "x86", false);
            Eq("td-setup-win-x86-7.5.2.exe", x86 != null ? x86.Name : null, "x86: td-setup-win-x86");
            var arm = GitHubRules.PickAsset(rel, "arm64", false);
            Eq("td-setup-win-arm-7.5.2.exe", arm != null ? arm.Name : null, "ARM64: td-setup-win-arm");
            Check(GitHubRules.HasWindowsInstaller(rel), "la versión tiene instalador de Windows");

            // Si en una PC x64 sólo estuviera el de ARM, no se elige: antes «arm» contaba como «sin arquitectura» y se podía instalar ARM en x64.
            var soloArm = GitHubRules.ParseReleaseList(TgReleases2059(TgAsset2059("td-setup-win-arm-7.5.2.exe", new string('a', 64))))[0];
            Check(GitHubRules.PickAsset(soloArm, "x64", false) == null, "x64 con sólo el instalador de ARM: ninguno");
            foreach (string n in new[] { "app-arm-1.0.exe", "app_arm.exe", "App-ARM64-1.0.exe", "app-aarch64.exe" })
            {
                var r = GitHubRules.ParseReleaseList(TgReleases2059(TgAsset2059(n, new string('a', 64))))[0];
                Check(GitHubRules.PickAsset(r, "x64", false) == null && GitHubRules.PickAsset(r, "arm64", false) != null, "«" + n + "» es de ARM");
            }
            foreach (string n in new[] { "Farmer-setup-1.0.exe", "alarm-clock-setup.exe", "Harmony-1.0-setup.exe" })
            {
                var r = GitHubRules.ParseReleaseList(TgReleases2059(TgAsset2059(n, new string('a', 64))))[0];
                Check(GitHubRules.PickAsset(r, "x64", false) != null, "«" + n + "» no es de ARM (la palabra sólo es «arm» entre separadores)");
            }

            // Recién publicada: todavía sin los instaladores de Windows (sólo Mac y Linux, o nada).
            var recien = GitHubRules.ParseReleaseList(TgReleases2059(TgAsset2059("td-setup-mac-7.5.2.dmg", new string('b', 64)),
                                                                     TgAsset2059("td-portable-win-x64-7.5.2.zip", new string('c', 64))))[0];
            Check(!GitHubRules.HasWindowsInstaller(recien), "sólo Mac y el portable: sin instalador de Windows");
            Check(!GitHubRules.HasWindowsInstaller(GitHubRules.ParseReleaseList(TgReleases2059())[0]), "sin archivos: sin instalador");
        }

        /// <summary>
        /// La lista guardada (6 horas) era de cuando la 7.5.2 recién se publicaba, sin sus archivos: se vuelve a consultar y se instala desde acá.
        /// </summary>
        static void TestListaGuardadaSinInstalador2059()
        {
            string dir = Path.Combine(Path.GetTempPath(), "act2059-cache-" + Guid.NewGuid().ToString("N"));
            string oldDir = QueryCache.DirectoryForTests;
            var pedidas = new List<string>();
            try
            {
                QueryCache.DirectoryForTests = dir;
                var cache = QueryCache.Open("github-versiones", TimeSpan.FromHours(6));
                // Lo que se guardó en la búsqueda anterior: la 7.5.2 sólo con el de Mac.
                cache.Put(TgRepo2059, TgReleases2059(TgAsset2059("td-setup-mac-7.5.2.dmg", new string('b', 64))));
                cache.Save();
                ReleaseCrossCheck.CacheForTests = cache;
                ReleaseCrossCheck.FetchForTests = delegate(string u)
                {
                    pedidas.Add(u);
                    if (u.Contains("winget-pkgs") || u.Contains("raw.githubusercontent.com")) return u.Contains("installer.yaml") ? TgManifest2059 : TgManifest2059;
                    if (u.StartsWith("https://api.github.com/repos/" + TgRepo2059 + "/releases?")) return TgReleases2059(TgAssetsReales2059());
                    return null;
                };
                var tg = Telegram2059();
                var ctx = ContextoSimulado(false, tg);
                var fila = AlDiaWinget204(tg.Name, "Telegram.TelegramDesktop", "7.5.1");
                var notas = new List<string>();
                ReleaseCrossCheck.Resolve(ctx, new List<UpdateCandidate> { fila }, ctx.Programs, notas);
                Check(pedidas.Exists(delegate(string u) { return u.StartsWith("https://api.github.com/repos/" + TgRepo2059 + "/releases?"); }),
                      "la versión guardada no tenía su instalador: se vuelve a consultar GitHub");
                Eq(UpdateStatus.Disponible, fila.Status, "Telegram 7.5.2: disponible");
                Eq("7.5.2", fila.AvailableVersion, "la 7.5.2");
                var plan = fila.ProviderTag as VendorPlan;
                Check(fila.ProviderName == VendorProvider.ProviderId && fila.Installable && plan != null, "se instala desde acá, no se abre la página (" + fila.ProviderName + ": " + fila.Detail + ")");
                Check(plan != null && plan.InstallerUrl.EndsWith("/td-setup-win-x64-7.5.2.exe") && plan.InstallerSha256 == "9e8a7906fcdc01a058595f3dcf1733f428750a7f56f49173d6270640e6c61009",
                      "el instalador de x64 con su SHA-256");
                string guardada;
                Check(cache.TryGet(TgRepo2059, out guardada) && guardada.Contains("td-setup-win-x64-7.5.2.exe"), "y se guarda la lista nueva");

                // Con la lista guardada completa, no se vuelve a consultar.
                pedidas.Clear();
                var fila2 = AlDiaWinget204(tg.Name, "Telegram.TelegramDesktop", "7.5.1");
                ReleaseCrossCheck.Resolve(ctx, new List<UpdateCandidate> { fila2 }, ctx.Programs, new List<string>());
                Check(!pedidas.Exists(delegate(string u) { return u.Contains("/releases?"); }), "con el instalador guardado: no se consulta de nuevo");
                Check(fila2.ProviderName == VendorProvider.ProviderId && fila2.Installable, "y se instala desde acá");
            }
            finally
            {
                ReleaseCrossCheck.FetchForTests = null;
                ReleaseCrossCheck.CacheForTests = null;
                QueryCache.DirectoryForTests = oldDir;
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        /// <summary>Si en la búsqueda no estaba el instalador, al actualizar se vuelve a buscar en GitHub antes de abrir la página.</summary>
        static void TestReintentoAlActualizar2059()
        {
            var tg = Telegram2059();
            var ctx = ContextoSimulado(false, tg);
            var recien = GitHubRules.ParseReleaseList(TgReleases2059(TgAsset2059("td-setup-mac-7.5.2.dmg", new string('b', 64))));
            var fila = AlDiaWinget204(tg.Name, "Telegram.TelegramDesktop", "7.5.1");
            Eq(ReleaseCrossCheck.Outcome.Lagging, ReleaseCrossCheck.Apply(ctx, fila, tg, TgRepo2059, recien), "la 7.5.2 se ofrece");
            Check(fila.ProviderName == SiteProvider.ProviderId && fila.ProviderTag is ReleaseCrossCheck.LateRelease, "sin instalador todavía: abre la página, pero recuerda volver a buscar");
            Check(fila.Recommended && fila.Installable, "se marca con lo demás");
            Check(fila.Detail.Contains("se vuelve a buscar el instalador en GitHub"), "el detalle lo explica");

            bool abrio = false;
            var oldOpen = SiteProvider.OpenForTests;
            try
            {
                SiteProvider.OpenForTests = delegate(string u) { abrio = true; };
                // Al actualizar ya está publicado: se instala verificado.
                ReleaseCrossCheck.FetchForTests = delegate(string u) { return u.StartsWith("https://api.github.com/repos/" + TgRepo2059 + "/releases?") ? TgReleases2059(TgAssetsReales2059()) : null; };
                Check(ReleaseCrossCheck.RetryAtInstall(ctx, fila), "al actualizar ya está el instalador");
                var plan = fila.ProviderTag as VendorPlan;
                Check(fila.ProviderName == VendorProvider.ProviderId && plan != null && plan.InstallerUrl.EndsWith("td-setup-win-x64-7.5.2.exe"), "pasa a instalarse verificado");
                Check(!abrio, "no se abrió ninguna página");

                // Si sigue sin estar, queda como antes: al instalar se abre la página.
                var fila2 = AlDiaWinget204(tg.Name, "Telegram.TelegramDesktop", "7.5.1");
                ReleaseCrossCheck.Apply(ctx, fila2, tg, TgRepo2059, recien);
                ReleaseCrossCheck.FetchForTests = delegate(string u) { return TgReleases2059(TgAsset2059("td-setup-mac-7.5.2.dmg", new string('b', 64))); };
                Check(!ReleaseCrossCheck.RetryAtInstall(ctx, fila2), "todavía sin instalador");
                Check(fila2.ProviderName == SiteProvider.ProviderId && fila2.ProviderTag is ReleaseCrossCheck.LateRelease, "sigue abriendo la página");
                new SiteProvider().Install(ctx, new List<UpdateCandidate> { fila2 }, delegate(UpdateCandidate x) { });
                Check(abrio && fila2.Status == UpdateStatus.Pendiente, "y la abre");

                // Lo que no es por falta del archivo (se instala al lado, otro usuario…) no se reintenta.
                var cura = Cura204("5.13.0");
                var fc = AlDiaWinget204(cura.Name, "Ultimaker.Cura", "5.13.0");
                var rels = GitHubRules.ParseReleaseList(File.ReadAllText(Path.Combine(samples, "github_releases_cura.json")).Replace("\"5.13.0\"", "\"5.13.1\""));
                // (la de la muestra renombrada: 5.13.1 estable, con la 5.13.0 del catálogo para la numeración)
                var lista = new List<GitHubRelease>(rels);
                lista.Add(GitHubRules.ParseReleaseList("[{\"tag_name\":\"5.13.0\",\"prerelease\":false,\"assets\":[]}]")[0]);
                ReleaseCrossCheck.Apply(ContextoSimulado(true, cura), fc, cura, "Ultimaker/Cura", lista);
                Check(!(fc.ProviderTag is ReleaseCrossCheck.LateRelease), "Cura con winget (se instala al lado): no queda para reintentar (" + fc.Detail + ")");
            }
            finally { SiteProvider.OpenForTests = oldOpen; ReleaseCrossCheck.FetchForTests = null; }
        }

        static InstalledProgram Etcher2059(string name, string version, string folder, string key)
        {
            return new InstalledProgram
            {
                Name = name, Version = version, Publisher = "Balena Ltd. <hello@balena.io>", Architecture = "x64", Scope = "Usuario actual",
                InstallLocation = @"C:\Users\Pc6\AppData\Local\" + folder,
                UninstallString = "\"C:\\Users\\Pc6\\AppData\\Local\\" + folder + "\\Update.exe\" --uninstall",
                QuietUninstallCommand = "\"C:\\Users\\Pc6\\AppData\\Local\\" + folder + "\\Update.exe\" --uninstall -s",
                RegistryKey = @"HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + key
            };
        }

        /// <summary>La copia que deja al lado el instalador nuevo: cuál es, cuál no, y cómo se desinstala.</summary>
        static void TestCopiaAnterior2059()
        {
            var vieja = Etcher2059("balenaEtcher", "2.1.9", "balena_etcher", "balena_etcher");
            var nueva = Etcher2059("Etcher", "2.1.12", "etcher", "etcher");
            Check(OldCopies.SameProduct(vieja, nueva), "«balenaEtcher» y «Etcher», del mismo editor: el mismo producto");
            Check(!OldCopies.SameProduct(vieja, new InstalledProgram { Name = "Etcher", Publisher = "Otro editor" }), "otro editor: no");
            Check(!OldCopies.SameProduct(Cura204("5.14.0"), new InstalledProgram { Name = "UltiMaker Cura Connect", Publisher = "Otro" }), "otro producto: no");
            Check(OldCopies.SameProduct(Cura204("5.14.0"), Cura204("5.14.1")), "Cura 5.14.0 y 5.14.1: el mismo");
            Eq("sevenzip", OldCopies.NameKey("Seven Zip 26.06 (x64)"), "el nombre sin versión ni arquitectura");

            var antes = new List<InstalledProgram> { vieja };
            var ahora = new List<InstalledProgram> { vieja, nueva };
            InstalledProgram fresh;
            Check(OldCopies.LeftBehind(ahora, antes, vieja, "2.1.12", null, out fresh) == vieja && fresh == nueva, "la 2.1.12 en una entrada nueva: la 2.1.9 quedó al lado");
            Check(OldCopies.LeftBehind(ahora, ahora, vieja, "2.1.12", null, out fresh) == null, "si la otra ya estaba antes de instalar (otra copia a propósito): no se toca");
            Check(OldCopies.LeftBehind(new List<InstalledProgram> { nueva }, antes, vieja, "2.1.12", null, out fresh) == null, "la vieja ya no está: nada que hacer");
            Check(OldCopies.LeftBehind(new List<InstalledProgram> { vieja, Etcher2059("Etcher", "2.1.10", "etcher", "etcher") }, antes, vieja, "2.1.12", null, out fresh) == null,
                  "la entrada nueva no llegó a la versión: no se toca la vieja");

            // Squirrel (apps de Electron): «Update.exe --uninstall -s».
            Eq("--uninstall -s", ProgramRules.KnownSilentUninstall(@"C:\Users\a\AppData\Local\x\Update.exe", "--uninstall"), "Squirrel en silencio");
            Eq("--uninstall -s", ProgramRules.KnownSilentUninstall(@"C:\Users\a\AppData\Local\x\Update.exe", "--uninstall -s"), "sin repetir -s");
            Eq(null, ProgramRules.KnownSilentUninstall(@"C:\x\Update.exe", "--processStart x.exe"), "otro uso de Update.exe: no");

            var oldRun = OldCopies.RunForTests; var oldNow = OldCopies.ProgramsNowForTests; var oldExists = OldCopies.FileExistsForTests; int oldWait = OldCopies.WaitMs;
            try
            {
                var instaladas = new List<InstalledProgram> { vieja, nueva };
                string exe = null, args = null; bool comoUsuario = false;
                OldCopies.ProgramsNowForTests = delegate { return new List<InstalledProgram>(instaladas); };
                OldCopies.FileExistsForTests = delegate(string f) { return true; };
                OldCopies.WaitMs = 50; OldCopies.PollMs = 10;
                OldCopies.RunForTests = delegate(string e, string a, bool u) { exe = e; args = a; comoUsuario = u; instaladas.Remove(vieja); var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };
                Eq(null, OldCopies.Remove(ContextoSimulado(true, vieja), vieja, null), "se desinstaló");
                Check(exe != null && exe.EndsWith(@"balena_etcher\Update.exe") && args == "--uninstall -s", "con su desinstalador en silencio (" + exe + " " + args + ")");
                Check(comoUsuario, "es del usuario: se ejecuta como el usuario, no como administrador");

                // Del equipo: como administrador; sin administrador, no.
                var curaVieja = Cura204("5.14.0");
                instaladas = new List<InstalledProgram> { curaVieja };
                OldCopies.RunForTests = delegate(string e, string a, bool u) { exe = e; args = a; comoUsuario = u; instaladas.Clear(); var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };
                Eq(null, OldCopies.Remove(ContextoSimulado(true, curaVieja), curaVieja, null), "Cura vieja desinstalada");
                Check(args == "/S" && !comoUsuario, "NSIS en silencio (/S), como administrador");
                Check(OldCopies.Remove(ContextoSimulado(false, curaVieja), curaVieja, null).Contains("administrador"), "sin administrador no se puede (y lo dice)");

                // El desinstalador termina pero la entrada sigue: se dice.
                instaladas = new List<InstalledProgram> { curaVieja };
                OldCopies.RunForTests = delegate(string e, string a, bool u) { var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };
                Check((OldCopies.Remove(ContextoSimulado(true, curaVieja), curaVieja, null) ?? "").Contains("sigue figurando"), "si sigue en «Aplicaciones», lo dice");
                OldCopies.FileExistsForTests = delegate(string f) { return false; };
                Check((OldCopies.Remove(ContextoSimulado(true, curaVieja), curaVieja, null) ?? "").Contains("no se encuentra su desinstalador"), "sin desinstalador: lo dice");
            }
            finally { OldCopies.RunForTests = oldRun; OldCopies.ProgramsNowForTests = oldNow; OldCopies.FileExistsForTests = oldExists; OldCopies.WaitMs = oldWait; OldCopies.PollMs = 2000; }
        }

        /// <summary>balenaEtcher 2.1.9 → 2.1.12 con winget: la nueva quedó como «Etcher»; es correcta y se quita la copia vieja.</summary>
        static void TestEtcherAlLado2059()
        {
            var oldReg = WingetProvider.RegistryVersionForTests;
            bool oldPrefetch = WingetProvider.PrefetchEnabled;
            var oldRun = OldCopies.RunForTests; var oldNow = OldCopies.ProgramsNowForTests; var oldExists = OldCopies.FileExistsForTests; int oldWait = OldCopies.WaitMs;
            try
            {
                WingetProvider.PrefetchEnabled = false;
                var vieja = Etcher2059("balenaEtcher", "2.1.9", "balena_etcher", "balena_etcher");
                var nueva = Etcher2059("Etcher", "2.1.12", "etcher", "etcher");
                var instaladas = new List<InstalledProgram> { vieja, nueva };
                WingetProvider.RegistryVersionForTests = delegate(InstalledProgram p) { return "2.1.12"; };
                OldCopies.ProgramsNowForTests = delegate { return new List<InstalledProgram>(instaladas); };
                OldCopies.FileExistsForTests = delegate(string f) { return true; };
                OldCopies.WaitMs = 50; OldCopies.PollMs = 10;
                string desinstalo = null;
                OldCopies.RunForTests = delegate(string e, string a, bool u) { desinstalo = e + " " + a; instaladas.Remove(vieja); var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };
                var wp = new WingetProvider();
                wp.SimulateVersion("1.29.380");
                wp.RunForTests = delegate(string a)
                {
                    if (a.StartsWith("upgrade")) return Salida(0, "Se encontró balenaEtcher [Balena.Etcher] Versión 2.1.12\r\nInstalado correctamente");
                    return Salida(0x8A150014, "");
                };
                var fila = FilaWinget("balenaEtcher", "Balena.Etcher", "2.1.9", "2.1.12");
                wp.Install(ContextoSimulado(false, vieja), new List<UpdateCandidate> { fila }, delegate(UpdateCandidate x) { });
                Eq(UpdateStatus.Instalada, fila.Status, "actualizada (antes: «los archivos siguen en la 2.1.9») — " + fila.Result);
                Check(desinstalo != null && desinstalo.Contains(@"balena_etcher\Update.exe") && desinstalo.EndsWith("--uninstall -s"), "se desinstaló la copia vieja en silencio (" + desinstalo + ")");
                Check(fila.Result.Contains("«Etcher»") && fila.Result.Contains("Se desinstaló la 2.1.9"), "la fila lo dice: " + fila.Result);
                Check(!instaladas.Contains(vieja), "queda sólo la 2.1.12");
            }
            finally
            {
                WingetProvider.RegistryVersionForTests = oldReg; WingetProvider.PrefetchEnabled = oldPrefetch;
                OldCopies.RunForTests = oldRun; OldCopies.ProgramsNowForTests = oldNow; OldCopies.FileExistsForTests = oldExists; OldCopies.WaitMs = oldWait; OldCopies.PollMs = 2000;
            }
        }

        /// <summary>Cura 5.14.0 → 5.14.1: se instala desde acá (GitHub, mismo firmante) y se desinstala la vieja.</summary>
        static void TestCuraSeActualiza2059()
        {
            var check = VendorCatalog.Find("ultimaker-cura");
            string latest = "{\"tag_name\":\"5.14.1\",\"prerelease\":false,\"draft\":false,\"html_url\":\"https://github.com/Ultimaker/Cura/releases/tag/5.14.1\",\"assets\":[" +
                            "{\"name\":\"UltiMaker-Cura-5.14.1-win64-X64.exe\",\"browser_download_url\":\"https://github.com/Ultimaker/Cura/releases/download/5.14.1/UltiMaker-Cura-5.14.1-win64-X64.exe\",\"size\":1,\"digest\":\"sha256:" + new string('e', 64) + "\"}," +
                            "{\"name\":\"UltiMaker-Cura-5.14.1-win64-X64.msi\",\"browser_download_url\":\"https://github.com/Ultimaker/Cura/releases/download/5.14.1/UltiMaker-Cura-5.14.1-win64-X64.msi\",\"size\":1,\"digest\":\"sha256:" + new string('f', 64) + "\"}," +
                            "{\"name\":\"UltiMaker-Cura-5.14.1-macos-ARM64.dmg\",\"browser_download_url\":\"https://github.com/Ultimaker/Cura/releases/download/5.14.1/UltiMaker-Cura-5.14.1-macos-ARM64.dmg\",\"size\":1}]}";
            var oldFetch = VendorProvider.FetchForTests;
            var oldNow = VendorProvider.ProgramsNowForTests;
            var oldRun = OldCopies.RunForTests; var oldNowC = OldCopies.ProgramsNowForTests; var oldExists = OldCopies.FileExistsForTests; int oldWait = OldCopies.WaitMs;
            try
            {
                int consultas = 0;
                VendorProvider.FetchForTests = delegate(string u) { if (u == check.Url) { consultas++; return latest; } return null; };
                var vieja = Cura204("5.14.0");
                var ctx = ContextoSimulado(true, vieja);
                var outV = new List<UpdateCandidate>();
                new VendorProvider().Scan(ctx, outV, new List<string>());
                var row = outV.Find(delegate(UpdateCandidate c) { return c.Name == vieja.Name; });
                Check(row != null && row.Status == UpdateStatus.Disponible && row.AvailableVersion == "5.14.1", "Cura 5.14.0: disponible la 5.14.1");
                var plan = row != null ? row.ProviderTag as VendorPlan : null;
                Check(row != null && row.Installable && row.Recommended, "se instala desde acá (antes abría ultimaker.com): " + (row != null ? row.Detail : ""));
                Check(plan != null && plan.InstallerUrl.EndsWith("UltiMaker-Cura-5.14.1-win64-X64.exe") && plan.InstallerSha256 == new string('e', 64),
                      "el instalador .exe de x64 (Cura se instaló con NSIS) con el SHA-256 de GitHub");
                Check(row != null && row.Detail.Contains("mismo fabricante que el programa instalado") && row.Detail.Contains("se desinstala sola la vieja"), "el detalle dice cómo");
                Eq(1, consultas, "con el instalador a la vista no se vuelve a consultar");

                // Instalado con Windows Installer: el .msi.
                var viejaMsi = Cura204("5.14.0");
                viejaMsi.IsWindowsInstaller = true;
                viejaMsi.UninstallString = "MsiExec.exe /X{4CA5C253-9D8B-4DCE-9715-6DC6C7DA3613}";
                viejaMsi.RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{4CA5C253-9D8B-4DCE-9715-6DC6C7DA3613}";
                var outM = new List<UpdateCandidate>();
                new VendorProvider().Scan(ContextoSimulado(true, viejaMsi), outM, new List<string>());
                var pm = outM.Count > 0 ? outM[0].ProviderTag as VendorPlan : null;
                Check(pm != null && pm.InstallerUrl != null && pm.InstallerUrl.EndsWith(".msi"), "instalado con MSI: el .msi");

                // Instalada la nueva: se desinstala la vieja.
                var nueva = Cura204("5.14.1");
                var instaladas = new List<InstalledProgram> { vieja, nueva };
                VendorProvider.ProgramsNowForTests = delegate { return new List<InstalledProgram>(instaladas); };
                OldCopies.ProgramsNowForTests = delegate { return new List<InstalledProgram>(instaladas); };
                OldCopies.FileExistsForTests = delegate(string f) { return true; };
                OldCopies.WaitMs = 50; OldCopies.PollMs = 10;
                string desinstalo = null;
                OldCopies.RunForTests = delegate(string e, string a, bool u) { desinstalo = e + " " + a; instaladas.Remove(vieja); var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };
                row.Status = UpdateStatus.Instalada;
                row.Result = "Actualizada correctamente";
                new VendorProvider().RemoveOldSideBySide(ctx, row, plan, delegate(UpdateCandidate x) { });
                Check(desinstalo != null && desinstalo.Contains(@"UltiMaker Cura 5.14.0\uninstall.exe") && desinstalo.EndsWith("/S"), "se desinstaló la 5.14.0 en silencio (" + desinstalo + ")");
                Check(row.Result.StartsWith("Actualizada correctamente") && row.Result.Contains("Se desinstaló la 5.14.0"), "la fila lo dice: " + row.Result);
                Eq(UpdateStatus.Instalada, row.Status, "sigue actualizada");
                Eq("5.14.1", VendorProvider.InstalledVersionNowForTests(ctx, plan), "la versión instalada ahora: la de la entrada nueva");

                // Si falló la instalación, no se toca la vieja.
                desinstalo = null;
                instaladas = new List<InstalledProgram> { vieja };
                row.Status = UpdateStatus.Fallida;
                new VendorProvider().RemoveOldSideBySide(ctx, row, plan, delegate(UpdateCandidate x) { });
                Check(desinstalo == null, "instalación fallida: la vieja queda");
            }
            finally
            {
                VendorProvider.FetchForTests = oldFetch; VendorProvider.ProgramsNowForTests = oldNow;
                OldCopies.RunForTests = oldRun; OldCopies.ProgramsNowForTests = oldNowC; OldCopies.FileExistsForTests = oldExists; OldCopies.WaitMs = oldWait; OldCopies.PollMs = 2000;
            }
        }

        /// <summary>Un instalador del catálogo sin firmante fijo sólo se acepta si el catálogo dice que vale el de lo instalado.</summary>
        static void TestFirmanteDelCatalogo2059()
        {
            foreach (var c in VendorCatalog.BuiltIn)
                if (c.Install == VendorInstall.SignedInstaller && (c.Signers == null || c.Signers.Length == 0))
                    Check(c.SignerFromInstalled && c.Id == "ultimaker-cura", c.Id + ": sin firmante fijo sólo Cura (el mismo firmante que lo instalado)");
        }

        /// <summary>KB5135566 con 0x800F081F: se repara con DISM y se vuelve a instalar.</summary>
        static void TestRepararWindowsUpdate2059()
        {
            Check(WindowsUpdateProvider.NeedsComponentRepair(unchecked((int)0x800F081F)), "0x800F081F: se repara con DISM");
            Check(WindowsUpdateProvider.NeedsComponentRepair(unchecked((int)0x80073712)), "0x80073712: también");
            Check(!WindowsUpdateProvider.NeedsComponentRepair(unchecked((int)0x80070070)), "disco lleno: no");
            Check(!WindowsUpdateProvider.NeedsComponentRepair(unchecked((int)0x800F0922)), "0x800F0922 (partición reservada, VPN): no");

            var oldRepair = WindowsUpdateProvider.RepairForTests;
            var oldRetry = WindowsUpdateProvider.RetryForTests;
            try
            {
                var kb = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "2026-12 Actualización de seguridad (KB5135566) (26300.10248)", Status = UpdateStatus.Fallida,
                                               Result = "Error (0x800F081F): faltan o están dañados archivos de componentes de Windows" };
                var otra = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "Otra", Status = UpdateStatus.Fallida, Result = "Error (0x80070070)" };
                var wu = new WindowsUpdateProvider();
                wu.RememberForTests(kb, unchecked((int)0x800F081F));
                wu.RememberForTests(otra, unchecked((int)0x80070070));
                Eq(1, wu.NeedingRepair(new List<UpdateCandidate> { kb, otra }).Count, "sólo la de archivos de componentes");
                int reparaciones = 0;
                var reintentadas = new List<string>();
                WindowsUpdateProvider.RepairForTests = delegate { reparaciones++; var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };
                WindowsUpdateProvider.RetryForTests = delegate(UpdateCandidate c) { reintentadas.Add(c.Name); c.Status = UpdateStatus.RequiereReinicio; c.Result = "Instalada; requiere reiniciar"; };
                wu.RepairAndRetry(ContextoSimulado(true), new List<UpdateCandidate> { kb, otra }, delegate(UpdateCandidate x) { });
                Eq(1, reparaciones, "DISM una vez");
                Eq(1, reintentadas.Count, "se reintenta sólo la que falló por eso");
                Eq(UpdateStatus.RequiereReinicio, kb.Status, "KB5135566 instalada");
                Check(kb.Result.Contains("DISM") && kb.Result.Contains("0x800F081F"), "la fila dice que se reparó: " + kb.Result);
                Eq(UpdateStatus.Fallida, otra.Status, "la otra sigue con su error");

                // DISM no puede (sin Windows Update): lo dice y qué hacer.
                var kb2 = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "KB2", Status = UpdateStatus.Fallida, Result = "Error (0x800F081F): faltan archivos" };
                var wu2 = new WindowsUpdateProvider();
                wu2.RememberForTests(kb2, unchecked((int)0x800F081F));
                reintentadas.Clear();
                WindowsUpdateProvider.RepairForTests = delegate { var r = new ProcResult(); r.Started = true; r.ExitCode = unchecked((int)0x800F081F); return r; };
                wu2.RepairAndRetry(ContextoSimulado(true), new List<UpdateCandidate> { kb2 }, delegate(UpdateCandidate x) { });
                Eq(0, reintentadas.Count, "sin reparar no se reintenta");
                Check(kb2.Status == UpdateStatus.Fallida && kb2.Result.Contains("intentó repararlo solo con DISM") && kb2.Result.Contains("no pudo bajar"), "lo dice: " + kb2.Result);

                // Reparó, pero vuelve a fallar: reiniciar.
                var kb3 = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "KB3", Status = UpdateStatus.Fallida, Result = "Error (0x800F081F)" };
                var wu3 = new WindowsUpdateProvider();
                wu3.RememberForTests(kb3, unchecked((int)0x800F081F));
                WindowsUpdateProvider.RepairForTests = delegate { var r = new ProcResult(); r.Started = true; r.ExitCode = 0; return r; };
                WindowsUpdateProvider.RetryForTests = delegate(UpdateCandidate c) { c.Status = UpdateStatus.Fallida; c.Result = "Error (0x800F081F)"; };
                wu3.RepairAndRetry(ContextoSimulado(true), new List<UpdateCandidate> { kb3 }, delegate(UpdateCandidate x) { });
                Check(kb3.Result.Contains("volvió a fallar") && kb3.Result.Contains("reiniciá"), "lo dice: " + kb3.Result);
            }
            finally { WindowsUpdateProvider.RepairForTests = oldRepair; WindowsUpdateProvider.RetryForTests = oldRetry; }
        }

        static void TestVersion2059()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.59") >= 0, "Actualizador 2.0.59 o posterior: " + AppInfo.Version);
        }
    }
}
