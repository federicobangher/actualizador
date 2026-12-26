// Pruebas de la 2.0.72 (usuario, 26/12/2026): la lista de un control de vulnerabilidades de un cliente («Importante actualizar
// setuptools a 83.0.0, certifi a 2026.10.18, pyasn1, urllib3, lxml, mistune, Node.js a 24.17.0, Jinja2… instalé en una computadora de
// un cliente que tiene esos programas y no salió para actualizar»): los paquetes de Python (pip) y Node.js de nodejs.org.
using System;
using System.Collections.Generic;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        // Lo que devolvió pip_helper.py «buscar» con una Python real (3.13) con paquetes viejos y uno que pide protobuf<5 y urllib3<2.3.
        const string Buscar2072 = "{\"python\": \"3.13.18\", \"pip\": \"26.2.2\", \"checked\": 8, \"rows\": [" +
            "{\"name\": \"certifi\", \"installed\": \"2024.2.2\", \"latest\": \"2026.11.20\", \"target\": \"2026.11.20\", \"blockers\": []}," +
            "{\"name\": \"Jinja2\", \"installed\": \"3.1.4\", \"latest\": \"3.1.6\", \"target\": \"3.1.6\", \"blockers\": []}," +
            "{\"name\": \"protobuf\", \"installed\": \"4.25.3\", \"latest\": \"7.37.1\", \"target\": \"4.25.9\", \"blockers\": [\"fijador 1.0 pide protobuf<5,>=4.21\"]}," +
            "{\"name\": \"urllib3\", \"installed\": \"2.0.7\", \"latest\": \"2.8.1\", \"target\": null, \"blockers\": [\"fijador 1.0 pide urllib3<2.0\"]}," +
            "{\"name\": \"malo; del C:\\\\*\", \"installed\": \"1.0\", \"latest\": \"2.0\", \"target\": \"2.0\", \"blockers\": []}," +
            "{\"name\": \"otro\", \"installed\": \"1.0\", \"latest\": \"2.0 & calc\", \"target\": \"2.0\", \"blockers\": []}]," +
            "\"errors\": [\"privado: HTTP Error 404\"], \"skipped\": [\"miproyecto (instalado desde una carpeta)\"]}";

        static PythonInstall Python2072()
        {
            return new PythonInstall { Tag = "3.13", Dir = @"C:\Users\Cliente\AppData\Local\Programs\Python\Python313", Exe = @"C:\Users\Cliente\AppData\Local\Programs\Python\Python313\python.exe" };
        }

        static void TestPaquetesDePython2072()
        {
            var scan = PythonProvider.ParseScan(Buscar2072);
            Check(scan != null && scan.Pip == "26.2.2" && scan.Checked == 8, "se lee el resultado de buscar");
            Check(scan.Rows.Count == 4, "nombres o versiones con caracteres raros no pasan (se usan en la línea de comandos de pip): " + scan.Rows.Count);
            Check(scan.Errors.Count == 1 && scan.Skipped.Count == 1, "errores y salteados");
            Check(PythonProvider.ParseScan("no es json") == null && PythonProvider.ParseScan(null) == null, "basura: null");

            var py = Python2072();
            var jinja = PythonProvider.MakeCandidate(py, scan, scan.Rows.Find(delegate(PythonPackageRow r) { return r.Name == "Jinja2"; }));
            Check(jinja.Name == "Jinja2 (paquete de Python 3.13)" && jinja.Kind == UpdateKind.Programa && jinja.ProviderName == PythonProvider.ProviderId, "la fila: " + jinja.Name);
            Check(jinja.Installable && jinja.Recommended && jinja.AvailableVersion == "3.1.6" && jinja.InstalledVersion == "3.1.4", "Jinja2 3.1.4 → 3.1.6 se marca");
            Check(jinja.Identifier == "pip:usuario-3.13:jinja2" && jinja.Source == "PyPI (pip)" && jinja.InfoUrl == "https://pypi.org/project/Jinja2/", "identificador, origen y página");
            Check(jinja.Detail.Contains("pip check") && jinja.Detail.Contains(py.Exe), "explica cómo y cuál Python: " + jinja.Detail);
            var proto = PythonProvider.MakeCandidate(py, scan, scan.Rows.Find(delegate(PythonPackageRow r) { return r.Name == "protobuf"; }));
            Check(proto.Installable && proto.AvailableVersion == "4.25.9" && proto.Detail.Contains("la más nueva compatible") && proto.Detail.Contains("7.37.1") &&
                  proto.Detail.Contains("fijador 1.0 pide protobuf<5"), "protobuf: la más nueva que no rompe nada, y por qué no la última: " + proto.Detail);
            var urllib = PythonProvider.MakeCandidate(py, scan, scan.Rows.Find(delegate(PythonPackageRow r) { return r.Name == "urllib3"; }));
            Check(!urllib.Installable && !urllib.Recommended && urllib.Status == UpdateStatus.Disponible && urllib.InfoUrl == null && urllib.Detail.Contains("rompería"),
                  "sin versión compatible: se muestra (no «al día») pero no se marca ni abre páginas: " + urllib.Detail);
            var sinPip = PythonProvider.ParseScan(Buscar2072.Replace("\"pip\": \"26.2.2\"", "\"pip\": null"));
            Check(!PythonProvider.MakeCandidate(py, sinPip, sinPip.Rows[0]).Installable, "sin pip no se instala");

            // Resultados de «instalar»
            var fila = PythonProvider.MakeCandidate(py, scan, scan.Rows[1]);
            PythonProvider.ApplyInstallResult(fila, scan.Rows[1], "{\"ok\": true, \"version\": \"3.1.6\"}", null);
            Check(fila.Status == UpdateStatus.Instalada && fila.InstalledVersion == "3.1.6", "instalada: " + fila.Result);
            fila = PythonProvider.MakeCandidate(py, scan, scan.Rows[2]);
            PythonProvider.ApplyInstallResult(fila, scan.Rows[2], "{\"ok\": false, \"rolledBack\": true, \"restored\": [\"protobuf==4.25.3\"], \"conflicts\": [\"fijador 1.0 has requirement protobuf<5,>=4.21, but you have protobuf 5.29.6.\"]}", null);
            Check(fila.Status == UpdateStatus.Fallida && fila.Result.StartsWith("Se volvió a la 4.25.3") && fila.Result.Contains("fijador"), "rompía algo: se volvió atrás: " + fila.Result);
            fila = PythonProvider.MakeCandidate(py, scan, scan.Rows[1]);
            PythonProvider.ApplyInstallResult(fila, scan.Rows[1], "{\"ok\": false, \"error\": \"ERROR: Could not install packages due to an OSError: [WinError 5] Acceso denegado\"}", null);
            Check(fila.Status == UpdateStatus.Fallida && fila.Result.StartsWith("pip: ERROR: Could not install") , "el error de pip: " + fila.Result);
            fila = PythonProvider.MakeCandidate(py, scan, scan.Rows[1]);
            PythonProvider.ApplyInstallResult(fila, scan.Rows[1], null, "no terminó");
            Check(fila.Status == UpdateStatus.Fallida && fila.Result.Contains("no terminó"), "sin respuesta: " + fila.Result);
            fila = PythonProvider.MakeCandidate(py, scan, scan.Rows[1]);
            PythonProvider.ApplyInstallResult(fila, scan.Rows[1], "{\"ok\": true, \"version\": \"3.1.4\"}", null);
            Check(fila.Status == UpdateStatus.Fallida, "pip dijo que sí pero sigue la misma: no figura como actualizada");

            // Qué Python
            var halladas = PythonProvider.Select(new List<PythonInstall>
            {
                new PythonInstall { Tag = "3.13", Dir = @"C:\Program Files\Python313\", Exe = "", Machine = true },
                new PythonInstall { Tag = "3.13", Dir = @"C:\Program Files\Python313", Exe = @"C:\Program Files\Python313\python.exe", Machine = true },
                new PythonInstall { Tag = "3.12", Dir = "", Exe = @"C:\Users\Cliente\AppData\Local\Microsoft\WindowsApps\PythonSoftwareFoundation.Python.3.12_qbz5n2kfra8p0\python.exe" },
                new PythonInstall { Tag = "3.9", Dir = @"C:\Python39", Exe = @"C:\Python39\python.exe" },
                new PythonInstall { Tag = "roto", Dir = "", Exe = "" }
            }, delegate(string exe) { return exe.IndexOf("Python39", StringComparison.Ordinal) < 0; });
            Check(halladas.Count == 2, "sin repetidas (la misma python.exe en las vistas de 32 y 64 bits) ni las que no existen: " + halladas.Count);
            Check(halladas[0].Exe == @"C:\Program Files\Python313\python.exe" && halladas[0].Dir == @"C:\Program Files\Python313" && !halladas[0].Store, "la de Archivos de programa");
            Check(halladas[1].Store && halladas[1].Dir.EndsWith("qbz5n2kfra8p0"), "la de Microsoft Store");
            Check(PythonProvider.RunsAsUser(true, halladas[1]) && !PythonProvider.RunsAsUser(false, halladas[1]), "la de la Store corre como el usuario (sin elevar)");
            Eq("-E -X utf8", PythonProvider.Flags(halladas[1]), "la de la Store mira los paquetes del usuario");
            Eq("-I -X utf8", PythonProvider.Flags(halladas[0]), "las demás, aisladas");

            // Buscar e instalar con el proveedor (sin ejecutar Python)
            var oldInst = PythonProvider.InstallsForTests;
            var oldHelper = PythonProvider.HelperForTests;
            var oldSnap = RunningPrograms.SnapshotForTests;
            try
            {
                var pedidos = new List<string>();
                PythonProvider.InstallsForTests = delegate { return new List<PythonInstall> { Python2072() }; };
                PythonProvider.HelperForTests = delegate(PythonInstall p, string modo, string[] args)
                {
                    pedidos.Add(modo + " " + string.Join(" ", args));
                    return modo == "buscar" ? Buscar2072 : "{\"ok\": true, \"version\": \"" + args[1] + "\"}";
                };
                RunningPrograms.SnapshotForTests = delegate { return new List<RunningProcess>(); };
                var ctx = ContextoSimulado(true);
                var salida = new List<UpdateCandidate>();
                var notas = new List<string>();
                new PythonProvider().Scan(ctx, salida, notas);
                Check(salida.Count == 4 && notas.Exists(delegate(string n) { return n.StartsWith("Paquetes de Python: 8 revisados con PyPI en 1 instalación de Python; 4 con versión nueva"); }),
                      "buscar: " + salida.Count + " · " + string.Join(" | ", notas.ToArray()));
                var prov = new PythonProvider();
                prov.CloseRunning = true;
                var elegidas = salida.FindAll(delegate(UpdateCandidate c) { return c.Installable; });
                prov.Install(ctx, elegidas, delegate(UpdateCandidate c) { });
                Check(elegidas.TrueForAll(delegate(UpdateCandidate c) { return c.Status == UpdateStatus.Instalada; }), "instalar: todas");
                Check(pedidos.Contains("instalar Jinja2 3.1.6 3.1.4") && pedidos.Contains("instalar protobuf 4.25.9 4.25.3"), "a pip se le pide la versión compatible y se le dice la de antes: " + string.Join(" | ", pedidos.ToArray()));
                salida.Clear();
                ctx.Options.QueryPython = false;
                new PythonProvider().Scan(ctx, salida, new List<string>());
                Check(salida.Count == 0, "con la opción apagada no se revisa");
            }
            finally { PythonProvider.InstallsForTests = oldInst; PythonProvider.HelperForTests = oldHelper; RunningPrograms.SnapshotForTests = oldSnap; }

            Check(Array.IndexOf(Policy.SourceIds, "python") >= 0, "la política de la empresa la puede apagar (fuentes.python)");
            Check(UpdateManager.CarryOverAfter(new List<UpdateCandidate>()).Contains(PythonProvider.ProviderId) &&
                  !UpdateManager.CarryOverAfter(new List<UpdateCandidate> { jinja }).Contains(PythonProvider.ProviderId), "en «todo de una vez» se vuelve a mirar sólo si se actualizó un paquete");

            string raiz = Raiz();
            if (raiz == null) return;
            string script = PythonProvider.HelperScript();
            Check(script != null && script == Leer(raiz, "src/Actualizador.Engine/Updates/pip_helper.py"), "pip_helper.py va adentro del programa, igual al del código");
            Check(script.Contains("\"--upgrade-strategy\", \"only-if-needed\"") && script.Contains("broken() - before_broken") && script.Contains("\"--no-deps\"] + back"),
                  "el ayudante instala sólo lo necesario, compara «pip check» y vuelve atrás lo que cambió");
            Check(script.Contains("version.is_prerelease and not current.is_prerelease") && script.Contains("f.get(\"yanked\")") && script.Contains("wheel_ok"),
                  "sin preliminares, sin retiradas y con paquete listo para este equipo");
            string um = Leer(raiz, "src/Actualizador.Engine/Updates/UpdateManager.cs");
            Check(um.Contains("providers.Add(new PythonProvider());") && um.Contains("PythonProvider.InstallFolder(c)"), "se busca con lo demás y se ofrece cerrar lo que corre desde esa Python");
            string opciones = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
            Check(opciones.Contains("Buscar también los paquetes de Python (pip)") && opciones.Contains("settings.QueryPython = python.Checked;"), "en Opciones");
        }

        const string NodeIndex2072 = "[" +
            "{\"version\":\"v26.1.0\",\"files\":[\"win-x64-msi\",\"win-arm64-msi\"],\"lts\":false,\"security\":false}," +
            "{\"version\":\"v24.18.0\",\"files\":[\"win-x64-msi\",\"win-x86-msi\"],\"lts\":\"Krypton\",\"security\":false}," +
            "{\"version\":\"v24.17.0\",\"files\":[\"win-x64-msi\",\"win-x86-msi\",\"win-arm64-msi\"],\"lts\":\"Krypton\",\"security\":true}," +
            "{\"version\":\"v24.10.0\",\"files\":[\"win-x64-msi\"],\"lts\":\"Krypton\",\"security\":false}," +
            "{\"version\":\"v22.22.0\",\"files\":[\"win-x64-msi\",\"win-arm64-msi\"],\"lts\":\"Jod\",\"security\":true}]";

        static void TestNodeJs2072()
        {
            var r = NodeJs.ParseIndex(NodeIndex2072, "24.11.1", "x64");
            Check(r != null && r.Version == "24.18.0" && r.Lts == "Krypton", "de la 24.11.1, la última de la 24 (no la 26): " + (r == null ? "null" : r.Version));
            Eq("https://nodejs.org/dist/v24.18.0/node-v24.18.0-x64.msi", r.Url, "el .msi oficial");
            Eq("https://nodejs.org/dist/v24.18.0/SHASUMS256.txt", r.ShasumsUrl, "sus SHA-256");
            Check(NodeJs.ParseIndex(NodeIndex2072, "24.11.1", "arm64").Version == "24.17.0", "en ARM, la última de la rama que tiene .msi para ARM");
            Check(NodeJs.ParseIndex(NodeIndex2072, "22.3.0", "x64").Version == "22.22.0", "la rama 22 sigue en la 22");
            Check(NodeJs.ParseIndex(NodeIndex2072, "18.20.0", "x64") == null && NodeJs.ParseIndex(NodeIndex2072, "?", "x64") == null && NodeJs.ParseIndex("<html>", "24.1.0", "x64") == null,
                  "otra rama, versión ilegible o basura: nada");
            string sums = "31e9fc249c74a3a6dfeca4758229f003620459b42c3749f7c423f2999d09a727  node-v24.18.0-aix-ppc64.tar.gz\n" +
                          "ADEE7826D2840EFD66CEC5E79C9B4E151F4815AC0E24F92CF334BC28D7F1F83C  node-v24.18.0-x64.msi\n";
            Eq("adee7826d2840efd66cec5e79c9b4e151f4815ac0e24f92cf334bc28d7f1f83c", NodeJs.ParseShasums(sums, "node-v24.18.0-x64.msi"), "el SHA-256 del .msi");
            Check(NodeJs.ParseShasums(sums, "node-v24.18.0-x86.msi") == null, "si no está, nada");
            Check(NodeJs.IsOfficialInstaller(r.Url, "24.18.0", "x64"), "dirección oficial");
            Check(!NodeJs.IsOfficialInstaller("https://nodejs.org.evil.com/dist/v24.18.0/node-v24.18.0-x64.msi", "24.18.0", "x64") &&
                  !NodeJs.IsOfficialInstaller("http://nodejs.org/dist/v24.18.0/node-v24.18.0-x64.msi", "24.18.0", "x64") &&
                  !NodeJs.IsOfficialInstaller("https://nodejs.org/dist/v24.18.0/node-v24.18.0-x64.msi?x=1", "24.18.0", "x64") &&
                  !NodeJs.IsOfficialInstaller("https://nodejs.org/dist/v24.17.0/node-v24.18.0-x64.msi", "24.18.0", "x64"), "otro dominio, sin HTTPS, con parámetros u otra carpeta: no");
            var node = VendorCatalog.BuiltIn.Find(delegate(VendorCheck c) { return c.Id == "nodejs"; });
            Check(node != null && node.Feed == VendorFeed.NodeDist && node.Install == VendorInstall.SignedInstaller && node.SameMajorOnly &&
                  Array.IndexOf(node.Signers, "OpenJS Foundation") >= 0 && node.Domain == "nodejs.org", "Node.js en el catálogo: firmado por OpenJS Foundation, de nodejs.org");
            Check(node.Applies(new InstalledProgram { Name = "Node.js", Version = "24.11.1" }) && !node.Applies(new InstalledProgram { Name = "Node.js Tools for Visual Studio" }), "reconoce «Node.js»");

            string raiz = Raiz();
            if (raiz == null) return;
            string vp = Leer(raiz, "src/Actualizador.Engine/Updates/VendorProvider.cs");
            Check(vp.Contains("if (plan.InstallerSha256.Length != 64) plan.InstallerUrl = null;"), "sin el SHA-256 publicado no se instala");
            string um = Leer(raiz, "src/Actualizador.Engine/Updates/UpdateManager.cs");
            Check(um.Contains("plan.Check.SameMajorOnly && NodeJs.Major(o.AvailableVersion) != NodeJs.Major(v.AvailableVersion)"), "si winget ofrece otra rama, se explica y no manda");
        }

        static void TestSinGitHub2072()
        {
            bool antes = Policy.GitHubByDefaultForTests;
            try
            {
                Policy.GitHubByDefaultForTests = false;
                var deFabrica = new Policy();
                Check(!deFabrica.IsSourceAllowed("github"), "de fábrica no se actualiza nada desde GitHub (pedido del usuario)");
                Check(deFabrica.IsSourceAllowed("winget") && deFabrica.IsSourceAllowed("fabricante") && deFabrica.IsSourceAllowed("python"), "lo demás sigue");
                var prendida = new Policy();
                prendida.ApplyJson("{ \"fuentes\": { \"github\": true } }");
                Check(prendida.IsSourceAllowed("github"), "la empresa lo puede prender con fuentes.github = true");
                var apagada = new Policy();
                apagada.ApplyJson("{ \"fuentes\": { \"github\": false } }");
                Check(!apagada.IsSourceAllowed("github"), "y apagar");
            }
            finally { Policy.GitHubByDefaultForTests = antes; }
            string raiz = Raiz();
            if (raiz == null) return;
            string vp = Leer(raiz, "src/Actualizador.Engine/Updates/VendorProvider.cs");
            Check(vp.Contains("if (check.Feed == VendorFeed.GitHubRelease && !gitHub) continue;"), "Cura y Mullvad Browser no se leen de GitHub (quedan con winget)");
            string um = Leer(raiz, "src/Actualizador.Engine/Updates/UpdateManager.cs");
            Check(um.Contains("if (policy.IsSourceAllowed(ReleaseCrossCheck.PolicySource))"), "la comparación con los proyectos de GitHub (Double Commander) depende de esa fuente");
        }

        static void TestVersion2072()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.72") >= 0, "Actualizador 2.0.72 o posterior: " + AppInfo.Version);
        }
    }
}
