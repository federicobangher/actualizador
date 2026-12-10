// Pruebas de la 2.0.60: auditoría de seguridad de nivel empresarial. La ventana corre siempre como administrador y leía de
// %LOCALAPPDATA%\Actualizador (que cualquier programa de la cuenta puede escribir sin elevar) cosas que deciden qué se ejecuta: dónde se
// publican las versiones nuevas, el catálogo de fuentes, las páginas indicadas para programas sin firma y las consultas guardadas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static byte[] ClaveSello2060()
        {
            var k = new byte[32];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(k);
            return k;
        }

        static void ConSello2060(bool elevado, Action<byte[]> prueba)
        {
            var oldKey = SettingsSeal.KeyForTests; var oldElev = SettingsSeal.ElevatedForTests; var oldAcc = SettingsSeal.AccountForTests;
            try
            {
                var clave = ClaveSello2060();
                SettingsSeal.KeyForTests = clave;
                SettingsSeal.ElevatedForTests = elevado;
                SettingsSeal.AccountForTests = "S-1-5-21-1111-2222-3333-1001";
                prueba(clave);
            }
            finally { SettingsSeal.KeyForTests = oldKey; SettingsSeal.ElevatedForTests = oldElev; SettingsSeal.AccountForTests = oldAcc; }
        }

        static string CarpetaTemporal2060()
        {
            string dir = Path.Combine(Path.GetTempPath(), "act2060-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        /// <summary>El sello: lo que guarda Actualizador elevado vale; lo que cambia otro programa (o se copia de otro lado), no.</summary>
        static void TestSelloDeOpciones2060()
        {
            string dir = CarpetaTemporal2060();
            try
            {
                ConSello2060(true, delegate(byte[] clave)
                {
                    string opciones = Path.Combine(dir, "opciones.json");
                    SettingsSeal.WriteText(opciones, "{\"fuenteVersiones\":\"empresa/actualizador\"}");
                    Check(File.Exists(opciones + SettingsSeal.Extension), "elevado, se guarda el sello al lado");
                    bool ok;
                    string texto = SettingsSeal.ReadText(opciones, out ok);
                    Check(ok && texto.Contains("empresa/actualizador"), "lo que guardó Actualizador es de confianza");

                    File.WriteAllText(opciones, "{\"fuenteVersiones\":\"atacante/actualizador\"}", Encoding.UTF8);
                    texto = SettingsSeal.ReadText(opciones, out ok);
                    Check(!ok && texto.Contains("atacante"), "cambiado por otro programa: se lee, pero no es de confianza");

                    SettingsSeal.WriteText(opciones, "{\"tema\":\"oscuro\"}");
                    string fuentes = Path.Combine(dir, "fuentes.json");
                    File.Copy(opciones, fuentes);
                    File.Copy(opciones + SettingsSeal.Extension, fuentes + SettingsSeal.Extension);
                    SettingsSeal.ReadText(fuentes, out ok);
                    Check(!ok, "un archivo sellado copiado con otro nombre no vale (el sello es de ese archivo)");

                    SettingsSeal.AccountForTests = "S-1-5-21-1111-2222-3333-1002";
                    SettingsSeal.ReadText(opciones, out ok);
                    Check(!ok, "el de otra cuenta del equipo no vale");
                    SettingsSeal.AccountForTests = "S-1-5-21-1111-2222-3333-1001";

                    SettingsSeal.KeyForTests = ClaveSello2060();
                    SettingsSeal.ReadText(opciones, out ok);
                    Check(!ok, "sellado en otro equipo (otra clave): no vale (la portable confirma en cada equipo)");
                    SettingsSeal.KeyForTests = clave;
                    SettingsSeal.ReadText(opciones, out ok);
                    Check(ok, "con la clave de este equipo, sí");

                    File.Delete(opciones + SettingsSeal.Extension);
                    SettingsSeal.ReadText(opciones, out ok);
                    Check(!ok, "sin sello: no es de confianza");
                    File.WriteAllText(opciones + SettingsSeal.Extension, "no es un sello");
                    SettingsSeal.ReadText(opciones, out ok);
                    Check(!ok, "un sello inventado no vale");
                    Check(SettingsSeal.ReadText(Path.Combine(dir, "no-existe.json"), out ok) == null && !ok, "si no existe, null");

                    string a = SettingsSeal.Compute(clave, "opciones.json", "S-1", Encoding.UTF8.GetBytes("x"));
                    Check(a.Length == 64 && a == SettingsSeal.Compute(clave, "OPCIONES.json", "S-1", Encoding.UTF8.GetBytes("x")) &&
                          a != SettingsSeal.Compute(clave, "opciones.json", "S-1", Encoding.UTF8.GetBytes("y")), "HMAC-SHA256 del nombre, la cuenta y el contenido");
                });
                ConSello2060(false, delegate(byte[] clave)
                {
                    string opciones = Path.Combine(dir, "sin-elevar.json");
                    File.WriteAllText(opciones + SettingsSeal.Extension, "viejo");
                    SettingsSeal.WriteText(opciones, "{}");
                    bool ok;
                    SettingsSeal.ReadText(opciones, out ok);
                    Check(ok, "sin elevar no hay límite de privilegios que proteger: todo vale");
                    Check(!File.Exists(opciones + SettingsSeal.Extension), "lo que guarda un proceso sin elevar no queda sellado (se borra el sello viejo)");
                });
            }
            finally { try { Directory.Delete(dir, true); } catch { } }
        }

        /// <summary>La política de la empresa: dónde se publican las versiones y exigir la firma propia para instalarse sola.</summary>
        static void TestPoliticaDeVersiones2060()
        {
            var p = new Policy();
            p.ApplyJson("{ \"fuenteVersiones\": \"https://github.com/MiEmpresa/actualizador\", \"exigirFirmaVersiones\": true }");
            Check(p.VersionSource == "MiEmpresa/actualizador" && p.RequireSignedVersions && !p.IsEmpty && p.Problems.Count == 0, "fuenteVersiones y exigirFirmaVersiones");
            Check(p.Describe().Contains("MiEmpresa/actualizador") && p.Describe().Contains("firmadas"), "se describe: " + p.Describe());
            var carpeta = new Policy();
            carpeta.ApplyJson("{ \"fuenteVersiones\": \"\\\\\\\\servidor\\\\ti\\\\Actualizador\" }");
            Check(carpeta.VersionSource == @"\\servidor\ti\Actualizador", "una carpeta de red: " + carpeta.VersionSource);
            foreach (string mala in new[] { "ftp://x/y", "C:\\a\\..\\b", "no es nada" })
            {
                var m = new Policy();
                m.ApplyJson("{ \"fuenteVersiones\": " + Json.Serialize(mala, false) + " }");
                Check(m.VersionSource == null && m.Problems.Count == 1, "fuenteVersiones inválida se informa y no se usa: " + mala);
            }

            string dir = CarpetaTemporal2060();
            var oldFile = Policy.FileForTests; var oldReg = Policy.RegistryForTests;
            try
            {
                Policy.FileForTests = Path.Combine(dir, "no-existe.json");
                Policy.RegistryForTests = delegate(string name)
                {
                    if (name == "FuenteVersiones") return "empresa/actualizador";
                    if (name == "ExigirFirmaVersiones") return (object)1;
                    return null;
                };
                var g = Policy.Load();
                Check(g.VersionSource == "empresa/actualizador" && g.RequireSignedVersions && g.Origin == "directiva de grupo", "por directiva de grupo (FuenteVersiones, ExigirFirmaVersiones)");
            }
            finally { Policy.FileForTests = oldFile; Policy.RegistryForTests = oldReg; Policy.Reset(); try { Directory.Delete(dir, true); } catch { } }

            var old = UpdateManager.PolicyForTests;
            try
            {
                UpdateManager.PolicyForTests = new Policy();
                Eq(SelfUpdate.DefaultSource, SelfUpdate.EffectiveSource(""), "sin política ni opción: la de siempre");
                Eq("otro/proyecto", SelfUpdate.EffectiveSource("otro/proyecto"), "sin política: la de Opciones");
                Check(!SelfUpdate.SignatureNeeded, "sin claves ni política, la firma propia no se exige (como hasta ahora)");
                var r = new SelfUpdate.Result { Latest = "9.9.9", Newer = true, AssetUrl = "https://github.com/a/b/releases/download/v9.9.9/Actualizador-9.9.9.zip", AssetSha256 = new string('a', 64) };
                Check(r.CanInstall, "sin exigir firma: con el SHA-256 publicado se puede instalar sola");

                UpdateManager.PolicyForTests = p;
                Eq("MiEmpresa/actualizador", SelfUpdate.EffectiveSource("otro/proyecto"), "la de la política manda sobre la de Opciones");
                Check(SelfUpdate.SignatureNeeded && !r.CanInstall, "con exigirFirmaVersiones y sin firma válida: sólo avisa");
                r.SignatureOk = true;
                Check(r.CanInstall, "con la firma verificada, sí");

                var bloqueada = new Policy();
                bloqueada.ApplyJson("{ \"bloquearOpciones\": true }");
                UpdateManager.PolicyForTests = bloqueada;
                Eq(SelfUpdate.DefaultSource, SelfUpdate.EffectiveSource("otro/proyecto"), "con las opciones bloqueadas no vale la de Opciones");
            }
            finally { UpdateManager.PolicyForTests = old; }

            Check(SelfUpdate.AssetBelongsTo("https://github.com/federicobangher/actualizador/releases/download/v2.0.60/Actualizador-2.0.60.zip", "federicobangher/actualizador"), "la entrega del proyecto consultado");
            Check(SelfUpdate.AssetBelongsTo("https://github.com/FedericoBangher/Actualizador/releases/download/v2.0.60/Actualizador-2.0.60.zip", "https://github.com/federicobangher/actualizador"), "sin distinguir mayúsculas, y con la dirección");
            Check(!SelfUpdate.AssetBelongsTo("https://github.com/atacante/actualizador/releases/download/v9.9.9/Actualizador-9.9.9.zip", "federicobangher/actualizador"), "la de otro proyecto, no");
            Check(!SelfUpdate.AssetBelongsTo("https://github.com/federicobangher/actualizador-falso/releases/download/v9/Actualizador-9.zip", "federicobangher/actualizador"), "un proyecto con un nombre que empieza igual, no");
            Check(!SelfUpdate.AssetBelongsTo("http://github.com/federicobangher/actualizador/releases/download/v2/Actualizador-2.zip", "federicobangher/actualizador"), "sin HTTPS, no");
            Check(!SelfUpdate.AssetBelongsTo("https://github.com/federicobangher/actualizador/releases/download/v2/x.zip", @"\\servidor\carpeta"), "una carpeta no publica entregas para instalarse sola");
        }

        /// <summary>
        /// version_nueva.json lo puede escribir cualquier programa de la cuenta: sirve para avisar, y antes de instalar se vuelve a consultar.
        /// Antes, con una entrega de OTRO proyecto de GitHub y su SHA-256 en ese archivo, Actualizador elevado la bajaba y la instalaba.
        /// </summary>
        static void TestVersionGuardadaNoSeInstalaSinConsultar2060()
        {
            string dir = CarpetaTemporal2060();
            var oldPolicy = UpdateManager.PolicyForTests;
            try
            {
                UpdateManager.PolicyForTests = new Policy();
                VersionSignature.KeysForTests = new List<VersionSignature.TrustedKey>();   // sin claves: como hoy el programa publicado
                string estado = Path.Combine(dir, "version_nueva.json");
                var trampa = new SelfUpdate.Result
                {
                    Checked = DateTime.Now, Latest = "9.9.9", Newer = true, AssetName = "Actualizador-9.9.9.zip", AssetSha256 = new string('e', 64),
                    AssetUrl = "https://github.com/atacante/actualizador/releases/download/v9.9.9/Actualizador-9.9.9.zip", Where = "w"
                };
                SelfUpdate.Save(estado, trampa, SelfUpdate.DefaultSource);
                var leida = SelfUpdate.Load(estado, SelfUpdate.DefaultSource, AppInfo.Version);
                Check(leida != null && leida.FromCache && leida.Source == SelfUpdate.DefaultSource && leida.CanInstall, "lo guardado se lee para avisar (marcado como guardado)");

                string buena = Entrega2032(dir, null);
                string nueva = "2.0.99";
                var bajadas = new List<string>();
                SelfUpdate.LatestForTests = delegate(string repo) { return "https://github.com/" + repo + "/releases/tag/v" + nueva; };
                SelfUpdate.ShaForTests = delegate(string url) { return Sha2032(buena) + "  Actualizador.zip"; };
                SelfInstall.DownloadForTests = delegate(string url, string destino) { bajadas.Add(url); File.Copy(buena, destino, true); };
                SelfInstall.ExeVersionForTests = delegate(string exe) { return nueva; };
                SelfInstall.StagingForTests = Path.Combine(dir, "bien"); Directory.CreateDirectory(SelfInstall.StagingForTests);
                string error;
                string listo = SelfInstall.Stage(leida, false, null, out error);
                Check(listo != null, "se volvió a consultar y se preparó la versión publicada: " + (error ?? listo));
                Check(bajadas.Count == 1 && bajadas[0] == "https://github.com/federicobangher/actualizador/releases/download/v2.0.99/Actualizador-2.0.99.zip",
                      "se bajó la entrega del proyecto de siempre, no la que decía el archivo: " + string.Join(", ", bajadas.ToArray()));

                nueva = AppInfo.Version;
                bajadas.Clear();
                SelfInstall.StagingForTests = Path.Combine(dir, "nada"); Directory.CreateDirectory(SelfInstall.StagingForTests);
                Check(SelfInstall.Stage(SelfUpdate.Load(estado, SelfUpdate.DefaultSource, AppInfo.Version), false, null, out error) == null && error.Contains("ya no hay") && bajadas.Count == 0,
                      "si la consulta nueva no tiene una versión más nueva, no se baja nada (" + error + ")");

                // Un resultado recién consultado tampoco puede bajar la entrega de otro proyecto.
                var otro = new SelfUpdate.Result { Latest = "2.0.99", Newer = true, Source = SelfUpdate.DefaultSource, AssetName = "Actualizador-2.0.99.zip", AssetSha256 = Sha2032(buena),
                                                   AssetUrl = "https://github.com/atacante/actualizador/releases/download/v2.0.99/Actualizador-2.0.99.zip" };
                SelfInstall.StagingForTests = Path.Combine(dir, "otro"); Directory.CreateDirectory(SelfInstall.StagingForTests);
                Check(SelfInstall.Stage(otro, false, null, out error) == null && error.Contains("no es del proyecto") && bajadas.Count == 0, "la entrega de otro proyecto: no se baja (" + error + ")");
            }
            finally
            {
                UpdateManager.PolicyForTests = oldPolicy; VersionSignature.KeysForTests = null;
                SelfUpdate.LatestForTests = null; SelfUpdate.ShaForTests = null;
                SelfInstall.DownloadForTests = null; SelfInstall.ExeVersionForTests = null; SelfInstall.StagingForTests = null;
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static string Catalogo2060(string silencioso)
        {
            return "{ \"programas\": [ { \"id\": \"prog-2060\", \"producto\": \"Prog 2060\", \"nombre\": \"^Prog 2060$\", \"pagina\": \"https://www.ejemplo.com/descargas\"," +
                   " \"version\": \"Prog (?<v>\\\\d+\\\\.\\\\d+)\", \"instalador\": \"https://www.ejemplo.com/setup.exe\", \"silencioso\": " + Json.Serialize(silencioso, false) + " } ] }";
        }

        /// <summary>Un catálogo de fuentes que pudo escribir un programa sin privilegios: sus interruptores, sólo los simples.</summary>
        static void TestCatalogoSinSello2060()
        {
            foreach (string bien in new[] { "/S", "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART", "--silent", "-q", "/quiet /norestart" })
                Check(SourceCatalog.IsPlainSwitches(bien), "simple: " + bien);
            foreach (string mal in new[] { "/LOADINF=C:/Users/x/a.inf", "TRANSFORMS=C:/x.mst", "/D=C:/x", "/LOG=C:/Windows/x", "/S x", "/S /S /S /S /S /S /S /S /S" })
                Check(!SourceCatalog.IsPlainSwitches(mal), "con valores o de más: " + mal);

            string error;
            var confiable = SourceCatalog.Parse(Catalogo2060("/VERYSILENT /LOADINF=C:/x.inf"), true, out error);
            Check(confiable.Count == 1 && confiable[0].SilentArgs == "/VERYSILENT /LOADINF=C:/x.inf", "el de la empresa (o sellado): tal cual");
            var ajeno = SourceCatalog.Parse(Catalogo2060("/VERYSILENT /LOADINF=C:/x.inf"), false, out error);
            Check(ajeno.Count == 1 && ajeno[0].SilentArgs == null, "sin sello, con valores: se usan los interruptores comunes del tipo de instalador");
            ajeno = SourceCatalog.Parse(Catalogo2060("/VERYSILENT /NORESTART"), false, out error);
            Check(ajeno.Count == 1 && ajeno[0].SilentArgs == "/VERYSILENT /NORESTART", "sin sello, interruptores simples: se usan");
            Check(ajeno[0].Signers.Length == 0 && ajeno[0].SignerFromInstalled, "y, como siempre, sólo con el firmante de lo instalado");

            string dir = CarpetaTemporal2060();
            try
            {
                string f = Path.Combine(dir, SourceCatalog.FileName);
                File.WriteAllText(f, Catalogo2060("/S TRANSFORMS=C:/x.mst"), Encoding.UTF8);
                SourceCatalog.PathsForTests = new[] { f };
                SourceCatalog.TrustedForTests = delegate(string path) { return false; };
                var todas = SourceCatalog.Merge(new List<VendorCheck>());
                var c = todas.Find(delegate(VendorCheck x) { return x.Id == "cat-prog-2060"; });
                Check(c != null && c.SilentArgs == null, "al juntar los catálogos, el que no es de confianza va con los interruptores limitados");
                SourceCatalog.TrustedForTests = delegate(string path) { return true; };
                File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddMinutes(1));
                todas = SourceCatalog.Merge(new List<VendorCheck>());
                c = todas.Find(delegate(VendorCheck x) { return x.Id == "cat-prog-2060"; });
                Check(c != null && c.SilentArgs == "/S TRANSFORMS=C:/x.mst", "el de confianza, tal cual");
            }
            finally
            {
                SourceCatalog.PathsForTests = null; SourceCatalog.TrustedForTests = null;
                SourceCatalog.Merge(new List<VendorCheck>());
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        /// <summary>Una página «indicada por el usuario» en un fuentes.json sin sello: compara, pero como administrador no instala nada sin firma.</summary>
        static void TestPaginaIndicadaSinSello2060()
        {
            Check(VendorProvider.UntrustedPageVerdict(true, true, false) != null, "sin sello, elevado: no se instala sin firma");
            Check(VendorProvider.UntrustedPageVerdict(true, true, true) == null, "como el usuario no hay nada que ganar");
            Check(VendorProvider.UntrustedPageVerdict(true, false, false) == null, "sin elevar, tampoco");
            Check(VendorProvider.UntrustedPageVerdict(false, true, false) == null, "sellada: lo de siempre");

            string dir = CarpetaTemporal2060();
            try
            {
                ConSello2060(true, delegate(byte[] clave)
                {
                    string f = Path.Combine(dir, "fuentes.json");
                    var l = new SourceList();
                    l.Set("Prog 2060", "https://www.ejemplo.com/prog");
                    Check(l.Save(f), "se guarda");
                    Check(SourceList.Load(f).Trusted && SourceList.Load(f).Find("Prog 2060") == "https://www.ejemplo.com/prog", "guardada por Actualizador: sellada");
                    File.WriteAllText(f, "{\"fuentes\":[{\"programa\":\"Prog 2060\",\"pagina\":\"https://www.atacante.com/prog\"}]}", Encoding.UTF8);
                    var cambiada = SourceList.Load(f);
                    Check(!cambiada.Trusted && cambiada.Find("Prog 2060") == "https://www.atacante.com/prog", "cambiada por otro programa: se lee para comparar, sin sello");

                    // Indicar OTRA página y guardar (sellado) no tiene que «lavar» la que puso otro programa.
                    Check(cambiada.Set("Otro 2060", "https://www.ejemplo.com/otro") && cambiada.Save(f), "se indica otra página y se guarda");
                    var despues = SourceList.Load(f);
                    Check(!despues.IsConfirmed("Prog 2060") && despues.IsConfirmed("Otro 2060") && despues.Find("Prog 2060") == "https://www.atacante.com/prog",
                          "la que no confirmó Actualizador sigue sin confirmar después de guardar; la indicada ahora, confirmada");
                    Check(File.ReadAllText(f).Contains("sinConfirmar"), "se guarda aparte («sinConfirmar»)");
                    despues.Set("Prog 2060", "https://www.ejemplo.com/prog");
                    despues.Save(f);
                    Check(SourceList.Load(f).Trusted, "indicada de nuevo por el técnico: confirmada");
                });
            }
            finally { try { Directory.Delete(dir, true); } catch { } }

            var p = new InstalledProgram { Name = "Prog 2060", Version = "1.0", Publisher = "Ejemplo", InstallLocation = @"C:\Program Files\Prog", RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Prog" };
            var c = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Prog 2060", InstalledVersion = "1.0", Status = UpdateStatus.NoVerificable };
            var r = new SiteReading { Latest = "2.0", Url = "https://www.atacante.com/prog", InstallerUrl = "https://www.atacante.com/prog-setup-2.0.exe", UntrustedUserPage = true };
            SiteVersions.Apply(ContextoSimulado(true, p), c, p, r, false, null, null);
            var plan = c.ProviderTag as VendorPlan;
            Check(plan != null && plan.SitePageUntrusted, "la fila lleva la marca hasta la instalación");
        }

        /// <summary>Otros detalles de la auditoría: el registro de la autoinstalación, el entorno y los guiones de instalación.</summary>
        static void TestEndurecimiento2060()
        {
            Check(SelfInstall.IsOwnLog(@"C:\Windows\Temp\Actualizador-0a1b\instalacion-automatica.log"), "el registro que deja la autoinstalación");
            foreach (string mal in new[] { @"C:\Windows\System32\config\SAM", @"C:\Users\x\instalacion-automatica.log", @"C:\Windows\Temp\Actualizador-1\..\x\instalacion-automatica.log",
                                           @"C:\Windows\Temp\Actualizador-1\instalacion-automatica.log:oculto", "" })
                Check(!SelfInstall.IsOwnLog(mal), "no se lee cualquier archivo que diga la memoria del equipo: " + mal);

            foreach (string v in new[] { "COR_ENABLE_PROFILING", "COR_PROFILER_PATH", "CORECLR_PROFILER", "DOTNET_STARTUP_HOOKS", "COMPlus_ETWEnabled", "__COMPAT_LAYER" })
                Check(ProcessRunner.IsHijackVariable(v), "variable que carga código ajeno: " + v);
            Check(!ProcessRunner.IsHijackVariable("PATH") && !ProcessRunner.IsHijackVariable("TEMP"), "las comunes, no");
            ProcessRunner.SanitizeCurrentProcessEnvironment();   // sin elevar no hace nada (y no falla)
            Check(SafePaths.SystemFolderVariables() != null, "las carpetas del sistema de HKLM (fuera de Windows, ninguna)");
            Check(QueryCache.ProtectedName == "Actualizador-consultas" && QueryCache.Directory != null, "las consultas guardadas: elevado, en una carpeta que sólo escriben los administradores");

            string raiz = Raiz();
            if (raiz == null) return;
            foreach (string guion in new[] { "deploy/Install-Actualizador.ps1", "deploy/Uninstall-Actualizador.ps1" })
            {
                string t = Leer(raiz, guion);
                var usos = new List<string>();
                foreach (string linea in t.Split('\n'))
                {
                    string l = linea.Trim();
                    if (l.StartsWith("#", StringComparison.Ordinal)) continue;
                    foreach (string v in new[] { "$env:ProgramFiles", "$env:ProgramData", "$env:PUBLIC", "$env:TEMP", "$env:SystemRoot", "$env:windir" })
                        if (l.IndexOf(v, StringComparison.OrdinalIgnoreCase) >= 0) usos.Add(v);
                }
                Check(usos.Count == 0, guion + ": las carpetas del sistema salen de HKLM, no de variables que el usuario puede redefinir (" + string.Join(", ", usos.ToArray()) + ")");
                Check(t.Contains("RegistryView]::Registry64"), guion + ": lee HKLM con la vista de 64 bits");
            }
            string inst = Leer(raiz, "deploy/Install-Actualizador.ps1");
            Check(!inst.Contains("reg.exe import") && inst.Contains("Get-ValoresClave") && inst.Contains("Set-ValoresClave"),
                  "la entrada de «Aplicaciones» se respalda en memoria, no en un .reg de %TEMP% que se importaba como administrador");
            Check(Leer(raiz, "Directory.Build.props").Contains("<StartupHookSupport>false</StartupHookSupport>"), ".NET no carga ganchos de inicio (DOTNET_STARTUP_HOOKS)");
            Check(Leer(raiz, "src/Actualizador.Aviso/Program.cs").Contains("SelfUpdate.EffectiveSource(ReadOption(\"fuenteVersiones\"))"),
                  "la revisión programada consulta la fuente de siempre (antes, sin nada configurado, nunca avisaba de una versión nueva)");
            string app = Leer(raiz, "src/Actualizador.App/Program.cs");
            Check(app.Contains("SettingsSeal.ReadText(FilePath") && app.Contains("SettingsSeal.WriteText(FilePath"), "las opciones de la ventana se leen y guardan con el sello");
        }

        static void TestVersion2060()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.60") >= 0, "Actualizador 2.0.60 o posterior: " + AppInfo.Version);
        }
    }
}
