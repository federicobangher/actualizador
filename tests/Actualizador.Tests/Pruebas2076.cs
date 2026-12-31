// Pruebas de la 2.0.76 (diagnóstico del usuario, 26/12/2026 18:46, pc6): Microsoft.UI.Xaml.2.8 (para todos los usuarios) 8.2310 → 8.2501
// fallaba siempre: winget como servicio no pudo extraer su paquete y Add-AppxProvisionedPackage respondió «No se ha encontrado el elemento».
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static string Appx2076(string dir, string manifest)
        {
            string file = Path.Combine(dir, "paquete-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".appx");
            using (var zip = ZipFile.Open(file, ZipArchiveMode.Create))
            {
                var e = zip.CreateEntry("AppxManifest.xml");
                using (var w = new StreamWriter(e.Open(), new UTF8Encoding(false))) w.Write(manifest);
            }
            return file;
        }

        static void TestXamlParaTodos2076()
        {
            string dir = Path.Combine(Path.GetTempPath(), "pruebas2076-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            var oldPs = WingetProvider.PowerShellForTests;
            try
            {
                string ms = "<?xml version=\"1.0\" encoding=\"utf-8\"?><Package xmlns=\"http://schemas.microsoft.com/appx/manifest/foundation/windows10\">" +
                            "<Identity Name=\"Microsoft.UI.Xaml.2.8\" Publisher=\"" + WingetProvider.MicrosoftPublisher + "\" Version=\"8.2501.31001.0\" ProcessorArchitecture=\"x64\" />" +
                            "<Properties><Framework>true</Framework></Properties></Package>";
                string paquete = Appx2076(dir, ms);
                Eq("Microsoft.UI.Xaml.2.8_8wekyb3d8bbwe", WingetProvider.MicrosoftFamilyName(paquete), "la familia del paquete de Microsoft, de su manifiesto");
                Check(WingetProvider.MicrosoftFamilyName(Appx2076(dir, ms.Replace("CN=Microsoft Corporation", "CN=Otro"))) == null, "de otro editor, no se arriesga el código");
                Check(WingetProvider.MicrosoftFamilyName(Appx2076(dir, "<!DOCTYPE x [<!ENTITY a \"b\">]>" + ms.Substring(ms.IndexOf("<Package", StringComparison.Ordinal)))) == null,
                      "un manifiesto con DTD no se procesa");
                Check(WingetProvider.MicrosoftFamilyName(Path.Combine(dir, "no-existe.appx")) == null, "sin archivo, null");

                string guion = WingetProvider.StageAndProvisionScript(@"C:\Windows\Temp\Actualizador-x\it's.appx", "Microsoft.UI.Xaml.2.8_8wekyb3d8bbwe");
                Check(guion.Contains("StagePackageAsync([Uri]((Resolve-Path -LiteralPath 'C:\\Windows\\Temp\\Actualizador-x\\it''s.appx').ProviderPath),$null)") &&
                      guion.Contains("ProvisionPackageForAllUsersAsync('Microsoft.UI.Xaml.2.8_8wekyb3d8bbwe')") && guion.Contains("'PROV-OK'}catch{$e=$_.Exception.GetBaseException();") && guion.EndsWith("'PROV-ERR: '+$e.Message.Trim()+$h}") &&
                      guion.IndexOf('"') < 0, "el guion prepara y aprovisiona, con la ruta entre comillas simples: " + guion);
                bool rechazo = false;
                try { WingetProvider.StageAndProvisionScript("x.appx", "Microsoft.UI.Xaml.2.8;rm"); } catch (ArgumentException) { rechazo = true; }
                Check(rechazo, "una familia no válida no llega al guion");

                // Como en pc6: Add-AppxProvisionedPackage responde «No se ha encontrado el elemento»; con la API de Windows queda.
                var guiones = new List<string>();
                WingetProvider.PowerShellForTests = delegate(string s)
                {
                    guiones.Add(s);
                    var r = new ProcResult(); r.Started = true; r.ExitCode = 0;
                    r.Out = s.Contains("Add-AppxProvisionedPackage") ? "PROV-ERR: No se ha encontrado el elemento." : "PROV-OK";
                    return r;
                };
                var ctx = ContextoSimulado(true);
                var fila = new UpdateCandidate { Name = "Microsoft.UI.Xaml.2.8 (para todos los usuarios)", AvailableVersion = "8.2501.31001.0" };
                var res = WingetProvider.ProvisionFile(ctx, fila, "8.2501.31001.0", paquete);
                string error;
                Check(guiones.Count == 2 && guiones[1].Contains("StagePackageAsync") && WingetSetup.ScriptSucceeded(res.Out, out error),
                      "si Add-AppxProvisionedPackage no puede, se prepara y aprovisiona con la API de Windows: " + guiones.Count + " · " + res.Out);
                // Si también falla, la fila dice lo que respondió cada camino.
                guiones.Clear();
                WingetProvider.PowerShellForTests = delegate(string s)
                {
                    guiones.Add(s);
                    var r = new ProcResult(); r.Started = true; r.ExitCode = 0;
                    r.Out = s.Contains("Add-AppxProvisionedPackage") ? "PROV-ERR: No se ha encontrado el elemento." : "PROV-ERR: aprovisionarlo: Acceso denegado. (0x80070005)";
                    return r;
                };
                res = WingetProvider.ProvisionFile(ctx, fila, "8.2501.31001.0", paquete);
                Check(!WingetSetup.ScriptSucceeded(res.Out, out error) && error.Contains("No se ha encontrado el elemento") && error.Contains("con la API de Windows: aprovisionarlo: Acceso denegado"),
                      "las dos respuestas: " + error);
                // Si el primero anda, no se repite.
                guiones.Clear();
                WingetProvider.PowerShellForTests = delegate(string s) { guiones.Add(s); var r = new ProcResult(); r.Started = true; r.ExitCode = 0; r.Out = "PROV-OK"; return r; };
                res = WingetProvider.ProvisionFile(ctx, fila, "8.2501.31001.0", paquete);
                Check(guiones.Count == 1 && WingetSetup.ScriptSucceeded(res.Out, out error), "si Add-AppxProvisionedPackage anda, no hace falta lo demás");
                // De otro editor no se intenta el segundo camino.
                guiones.Clear();
                WingetProvider.PowerShellForTests = delegate(string s) { guiones.Add(s); var r = new ProcResult(); r.Started = true; r.ExitCode = 0; r.Out = "PROV-ERR: No se ha encontrado el elemento."; return r; };
                WingetProvider.ProvisionFile(ctx, fila, "1.0", Appx2076(dir, ms.Replace("CN=Microsoft Corporation", "CN=Otro")));
                Eq(1, guiones.Count, "de otro editor, sólo el primero");

                Check(WingetProvider.IsAppFramework("Microsoft.UI.Xaml.2.8") && WingetProvider.IsAppFramework("Microsoft.VCLibs.Desktop.14") && !WingetProvider.IsAppFramework("Microsoft.Teams"),
                      "qué es un componente de las apps de la Store");
            }
            finally
            {
                WingetProvider.PowerShellForTests = oldPs;
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        static void TestVersion2076()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.76") >= 0, "Actualizador 2.0.76 o posterior: " + AppInfo.Version);
        }
    }
}
