// Pruebas de la 2.0.47. Pedido del usuario (28/11/2026): control y corrección de errores, y «Herramienta creada por Federico Bangher» en
// «Acerca de». Relevamiento sobre los registros del diagnóstico (06/11 al 26/11/2026).
using System;
using System.IO;
using System.Net;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestCredito2047()
        {
            Eq("Federico Bangher", AppInfo.Author, "autor");
            Eq("Herramienta creada por Federico Bangher", AppInfo.Credit, "el crédito");
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            Check(Leer(raiz, "src/Actualizador.App/MainForm.Export.cs").Contains("AppInfo.Title + \"\\nVersión \" + AppInfo.Version + \"\\n\" + AppInfo.Credit"), "en «Acerca de», debajo de la versión");
            string props = Leer(raiz, "Directory.Build.props");
            Check(props.Contains("<Company>Federico Bangher</Company>") && props.Contains("<Copyright>© 2026 Federico Bangher</Copyright>") && props.Contains("<Authors>Federico Bangher</Authors>"),
                  "en los datos del ejecutable (Propiedades › Detalles)");
            Check(Leer(raiz, "deploy/Install-Actualizador.ps1").Contains("$Editor = 'Federico Bangher'"), "editor en «Aplicaciones instaladas»");
            Check(ProgramRules.IsSelf("Actualizador", "Federico Bangher", "") && ProgramRules.IsSelf("Actualizador", "Fede", ""), "se reconoce con el editor nuevo y con el de antes");
            Check(!ProgramRules.IsSelf("Actualizador", "Otro", ""), "otro editor: no es él");
        }

        static void TestServidoresSinRespuesta2047()
        {
            string viejo = UnresponsiveHosts.PathForTests;
            string f = Path.Combine(Path.GetTempPath(), "act2047-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                UnresponsiveHosts.PathForTests = f;
                UnresponsiveHosts.ResetForTests();
                Check(!UnresponsiveHosts.IsKnown("go.acdsystems.com"), "al principio no se conoce");
                UnresponsiveHosts.Mark("go.acdsystems.com");
                Check(UnresponsiveHosts.IsKnown("go.acdsystems.com") && UnresponsiveHosts.IsKnown("GO.ACDSYSTEMS.COM"), "se recuerda (sin importar mayúsculas)");
                UnresponsiveHosts.ResetForTests();
                Check(UnresponsiveHosts.IsKnown("go.acdsystems.com"), "y se recuerda en la búsqueda siguiente (archivo)");
                UnresponsiveHosts.Clear("go.acdsystems.com");
                UnresponsiveHosts.ResetForTests();
                Check(!UnresponsiveHosts.IsKnown("go.acdsystems.com"), "cuando responde, se olvida");
                // Más de 7 días: se olvida. Líneas raras: se ignoran.
                File.WriteAllText(f, "stellarium.org " + DateTime.UtcNow.AddDays(-8).ToString("yyyy-MM-dd") + "\r\npawnio.eu " + DateTime.UtcNow.ToString("yyyy-MM-dd") +
                                     "\r\nbasura\r\nc:\\x 2026-11-28\r\n");
                UnresponsiveHosts.ResetForTests();
                Check(!UnresponsiveHosts.IsKnown("stellarium.org") && UnresponsiveHosts.IsKnown("pawnio.eu") && !UnresponsiveHosts.IsKnown("c:\\x"), "vence a los 7 días; lo que no es un servidor no cuenta");
                // Esta máquina y las direcciones IP nunca (servidores de prueba, la red local).
                UnresponsiveHosts.Mark("127.0.0.1"); UnresponsiveHosts.Mark("localhost"); UnresponsiveHosts.Mark("::1");
                Check(!UnresponsiveHosts.IsKnown("127.0.0.1") && !UnresponsiveHosts.IsKnown("localhost") && !UnresponsiveHosts.IsKnown("::1"), "loopback e IP: no");
                Check(UnresponsiveHosts.QuickTimeoutMs <= 5000 && UnresponsiveHosts.Days == 7, "5 s, 7 días");
                string raiz = Raiz();
                if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
                string http = Leer(raiz, "src/Actualizador.Engine/Updates/Http.cs");
                Check(http.Contains("int timeout = knownSlow ? Math.Min(timeoutMs, UnresponsiveHosts.QuickTimeoutMs) : timeoutMs;"), "uno conocido: menos espera");
                Check(http.Contains("if (hf.Status == WebExceptionStatus.Timeout && (knownSlow || attempt >= 2))") && http.Contains("hf.Status, false);"), "y sin reintento; se marca sólo si no respondió dos veces");
                Check(http.Contains("if (knownSlow) UnresponsiveHosts.Clear(host);"), "si responde, se olvida");
            }
            finally
            {
                UnresponsiveHosts.PathForTests = viejo;
                UnresponsiveHosts.ResetForTests();
                try { File.Delete(f); } catch { }
            }
        }

        static void TestTiemposSinRepetir2047()
        {
            string raiz = Raiz();
            if (raiz == null) { Check(false, "no se encontró la raíz del repositorio"); return; }
            string um = Leer(raiz, "src/Actualizador.Engine/Updates/UpdateManager.cs");
            Check(!um.Contains("times.Add(\"páginas oficiales \""), "la etapa de versiones ya no se llama igual que el proveedor");
            Check(um.Contains("times.Add(\"versión en la página de cada programa y en GitHub \""), "nombre propio");
        }

        static void TestVersion2047()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.47") >= 0, "Actualizador 2.0.47 o posterior: " + AppInfo.Version);
        }
    }
}
