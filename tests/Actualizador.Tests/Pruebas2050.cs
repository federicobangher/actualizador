// Pruebas de la 2.0.50. Diagnóstico del usuario (28/11/2026, 21:21, Pc1, con la 2.0.49): Logi Options+ seguía fallando («el instalador es
// de tipo "portable", que sólo puede instalar winget»), y GitHub limitó las consultas (UltiMaker Cura sin comparar, 7-Zip sin su SHA-256).
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        // El manifiesto real de winget-pkgs (Logitech.OptionsPlus 3.0.1024647), con la descarga apuntando a esta misma máquina.
        const string LogiManifiesto2050 =
            "PackageIdentifier: Logitech.OptionsPlus\n" +
            "PackageVersion: 3.0.1024647\n" +
            "InstallerType: portable\n" +
            "Scope: machine\n" +
            "InstallModes:\n- interactive\n- silent\n" +
            "InstallerSwitches:\n  Silent: /quiet\n  SilentWithProgress: /quiet\n  Custom: /analytics no\n" +
            "UpgradeBehavior: install\n" +
            "ElevationRequirement: elevatesSelf\n" +
            "ProductCode: '{850cdc16-85df-4052-b06e-4e3e9e83c5c6}'\n" +
            "Installers:\n" +
            "- Architecture: x64\n" +
            "  InstallerUrl: https://127.0.0.1/logioptionsplus_installer.exe\n" +
            "  InstallerSha256: EBDC8C4D9647A9D17652D2129563C4251D8C74ADEEE5D3DEDCA4551633437F7A\n" +
            "ManifestType: installer\nManifestVersion: 1.10.0\n";

        static void TestPortableQueEsInstalador2050()
        {
            var i = WingetManifest.Parse(LogiManifiesto2050).Installers[0];
            Check(i.MislabeledPortable && i.Type == "exe", "«portable» con interruptores de instalación: es un instalador (" + i.Type + ")");
            Eq("{850cdc16-85df-4052-b06e-4e3e9e83c5c6}", i.ProductCode, "ProductCode del manifiesto");
            bool msiexec; string why;
            string args = WingetRules.BuildArguments(i, "x.exe", false, null, out msiexec, out why);
            Check(args != null && args.Contains("/quiet"), "se instala en silencio con /quiet: " + (args ?? why));
            // Un portable de verdad (sin interruptores) sigue siendo portable.
            var p = WingetManifest.Parse(LogiManifiesto2050.Replace("InstallerSwitches:\n  Silent: /quiet\n  SilentWithProgress: /quiet\n  Custom: /analytics no\n", "")).Installers[0];
            Check(!p.MislabeledPortable && p.Type == "portable", "portable sin interruptores: sigue siendo portable");
            var z = WingetManifest.Parse(LogiManifiesto2050.Replace("logioptionsplus_installer.exe", "herramienta.zip")).Installers[0];
            Check(!z.MislabeledPortable, "y si no es un .exe, tampoco");
        }

        static void TestLogiEncima2050()
        {
            var oldManifest = WingetDirect.ManifestForTests;
            var oldPolicy = UpdateManager.PolicyForTests;
            try
            {
                UpdateManager.PolicyForTests = new Policy();
                WingetDirect.ManifestForTests = delegate(string u) { return u.Contains("/Logitech/OptionsPlus/3.0.1024647/") ? LogiManifiesto2050 : null; };
                foreach (bool mismo in new[] { true, false })
                {
                    string clave = mismo ? "{850CDC16-85DF-4052-B06E-4E3E9E83C5C6}" : "LogiOptionsPlus";
                    var logi = Registro(Uninst + clave, "Logi Options+", "2.9.1013853", "Logitech", @"C:\Program Files\LogiOptionsPlus\",
                                        "\"C:\\Program Files\\LogiOptionsPlus\\logioptionsplus_installer.exe\" /uninstall", null, null, false);
                    var wp = new WingetProvider();
                    wp.SimulateVersion("1.29.380");
                    wp.RunForTests = delegate(string args)
                    {
                        if (args.StartsWith("upgrade")) return Salida(WingetDirect.TechMismatch, "Se encontró una versión más reciente, pero la tecnología de instalación es diferente de la versión actual instalada.");
                        return Salida(0x8A150014, "");
                    };
                    var c = FilaWinget("Logi Options+", "Logitech.OptionsPlus", "2.9.1013853", "3.0.1024647");
                    wp.Install(ContextoSimulado(true, logi), new List<UpdateCandidate> { c }, delegate(UpdateCandidate x) { });
                    Check(!c.Result.Contains("sólo puede instalar winget"), (mismo ? "mismo producto" : "otra clave") + ": ya no se corta por «portable» (" + c.Result + ")");
                    if (mismo)
                        Check(c.Result.StartsWith("No se pudo bajar el instalador oficial de la versión nueva (no se tocó nada)"), "mismo producto: se actualiza encima, sin desinstalar (acá la descarga falla): " + c.Result);
                    else
                        Check(c.Result.Contains("no se desinstaló nada") || c.Result.Contains("no se encuentra su desinstalador"), "otra clave: va a la reinstalación verificada: " + c.Result);
                }
            }
            finally { WingetDirect.ManifestForTests = oldManifest; UpdateManager.PolicyForTests = oldPolicy; }
        }

        static void TestConsultasGuardadasDeGitHub2050()
        {
            Check(GitHubApiCache.Applies("https://api.github.com/repos/Ultimaker/Cura/releases/latest"), "releases/latest: sí");
            Check(GitHubApiCache.Applies("https://api.github.com/repos/x/y/releases?per_page=10"), "lista de versiones: sí");
            Check(!GitHubApiCache.Applies("https://api.github.com/repos/ip7z/7zip/releases/tags/26.06"), "releases/tags (de donde sale un SHA-256): nunca");
            Check(!GitHubApiCache.Applies("https://api.github.com/repos/microsoft/winget-pkgs/contents/manifests/x"), "catálogo de winget: nunca");
            Check(!GitHubApiCache.Applies("https://github.com/x/y/releases/latest") && !GitHubApiCache.Applies("http://api.github.com/repos/x/y/releases/latest"), "sólo la API por HTTPS");
            string dir = Path.Combine(Path.GetTempPath(), "act2050-" + Guid.NewGuid().ToString("N"));
            var oldDir = GitHubApiCache.DirForTests;
            var oldNow = GitHubApiCache.NowForTests;
            try
            {
                GitHubApiCache.DirForTests = dir;
                var ahora = new DateTime(2026, 11, 28, 21, 0, 0, DateTimeKind.Utc);
                GitHubApiCache.NowForTests = delegate { return ahora; };
                string url = "https://api.github.com/repos/Ultimaker/Cura/releases/latest";
                int consultas = 0;
                Func<string> bien = delegate { consultas++; return "{\"tag_name\":\"5.14.0\"}"; };
                Func<string> limite = delegate { consultas++; throw new HttpFailureException("api.github.com respondió 403 rate limit exceeded", null, 403, WebExceptionStatus.ProtocolError, false); };
                Eq("{\"tag_name\":\"5.14.0\"}", GitHubApiCache.Get(url, bien), "primera vez: consulta");
                Eq(1, consultas, "una consulta");
                ahora = ahora.AddMinutes(20);
                GitHubApiCache.Get(url, bien);
                Eq(1, consultas, "dentro de los 30 minutos: no se consulta");
                ahora = ahora.AddMinutes(20);
                Eq("{\"tag_name\":\"5.14.0\"}", GitHubApiCache.Get(url, limite), "pasado ese tiempo y con el límite: lo guardado");
                Eq(2, consultas, "se intentó consultar");
                ahora = ahora.AddDays(4);
                bool tiro = false;
                try { GitHubApiCache.Get(url, limite); } catch (HttpFailureException) { tiro = true; }
                Check(tiro, "lo guardado de más de 3 días no se usa");
                // Otro error (no el límite): no se disimula.
                ahora = ahora.AddDays(-4);
                Func<string> caida = delegate { throw new HttpFailureException("api.github.com respondió 404", null, 404, WebExceptionStatus.ProtocolError, false); };
                tiro = false;
                try { GitHubApiCache.Get(url, caida); } catch (HttpFailureException) { tiro = true; }
                Check(tiro, "un 404 sigue siendo un error");
                Check(GitHubApiCache.IsRateLimit(new HttpFailureException("x respondió 429 Too Many Requests", null, 429, WebExceptionStatus.ProtocolError, true)), "429 también es el límite");
            }
            finally
            {
                GitHubApiCache.DirForTests = oldDir; GitHubApiCache.NowForTests = oldNow;
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static void TestCarpetaProtegida2050()
        {
            if (!Actualizador.Core.SafePaths.Elevated)
                Check(Actualizador.Core.SafePaths.ProtectedMachineDirectory("Actualizador-github") == null, "sin elevar no hay carpeta protegida (no hay límite que proteger)");
            Check(Actualizador.Core.SafePaths.ProtectedMachineDirectory("..\\x") == null && Actualizador.Core.SafePaths.ProtectedMachineDirectory("a\\b") == null, "nombres con rutas: no");
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            string http = Leer(raiz, "src/Actualizador.Engine/Updates/Http.cs");
            Check(http.Contains("if (SafePaths.Elevated) return SafePaths.ProtectedMachineDirectory(\"Actualizador-github\");"), "elevado, las consultas guardadas van a la carpeta protegida");
            string sp = Leer(raiz, "src/Actualizador.Core/Util/SafePaths.cs");
            Check(sp.Contains("if (owner == null || !(owner.Equals(admins) || owner.Equals(system))) return null;") && sp.Contains("if (!acl.AreAccessRulesProtected) return null;"),
                  "si alguien la creó antes con sus permisos, no se usa");
        }

        static void TestFilaDeActualizador2050()
        {
            var c = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Actualizador" };
            ProgramRules.MarkSelf(c, "2.0.50", "2.0.50");
            Check(c.Detail.Contains("se actualiza solo") && !c.Detail.Contains("Instalar.cmd de esa versión"), "la fila de Actualizador dice que se actualiza solo: " + c.Detail);
        }

        static void TestVersion2050()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.50") >= 0, "Actualizador 2.0.50 o posterior: " + AppInfo.Version);
        }
    }
}
