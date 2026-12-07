// Pruebas de la 2.0.57. Pedidos del usuario (07/12/2026): «que pese menos… optimizalo lo más que se pueda» y «¿podés hacer que la
// descarga y la instalación sean de a 4 a la vez? como para acelerar el proceso».
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static InstalledProgram ProgInno2057(string name, string version)
        {
            return new InstalledProgram { Name = name, Version = version, Architecture = "x64", Scope = "Equipo",
                                          UninstallString = "\"C:\\Program Files\\" + name + "\\unins000.exe\"", RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\" + name + "_is1" };
        }

        static InstalledProgram ProgMsi2057(string name, string version)
        {
            return new InstalledProgram { Name = name, Version = version, Architecture = "x64", Scope = "Equipo", IsWindowsInstaller = true,
                                          UninstallString = "MsiExec.exe /X{11111111-2222-3333-4444-555555555555}", RegistryKey = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{11111111-2222-3333-4444-555555555555}" };
        }

        /// <summary>Qué va junto a las demás, qué de a una (Windows Installer) y qué solo al final.</summary>
        static void TestCarriles2057()
        {
            Eq(InstallLane.Libre, WingetProvider.LaneOf(FilaWinget("7-Zip", "7zip.7zip", "24", "25"), ProgInno2057("7-Zip", "24")), "Inno Setup: junto a las demás");
            var nsis = new InstalledProgram { Name = "VLC", Version = "3", UninstallString = "\"C:\\Program Files\\VideoLAN\\VLC\\uninstall.exe\"", RegistryKey = @"HKLM\X\VLC media player" };
            Eq(InstallLane.Libre, WingetProvider.LaneOf(FilaWinget("VLC", "VideoLAN.VLC", "3", "4"), nsis), "NSIS: junto a las demás");
            Eq(InstallLane.WindowsInstaller, WingetProvider.LaneOf(FilaWinget("Zoom", "Zoom.Zoom", "6", "7"), ProgMsi2057("Zoom", "6")), "MSI: de a uno");
            Eq(InstallLane.WindowsInstaller, WingetProvider.LaneOf(FilaWinget("Visual C++", "Microsoft.VCRedist.2015+.x64", "14.40", "14.44"), ProgInno2057("Visual C++", "14.40")),
               "paquetes de Microsoft (MSI por dentro): de a uno");
            var burn = new InstalledProgram { Name = "Algo", Version = "1", UninstallString = "\"C:\\ProgramData\\Package Cache\\{abc}\\setup.exe\" /uninstall", RegistryKey = @"HKLM\X\{abc}" };
            Eq(InstallLane.WindowsInstaller, WingetProvider.LaneOf(FilaWinget("Algo", "Alguien.Algo", "1", "2"), burn), "WiX Burn («Package Cache»): de a uno");
            Eq(InstallLane.WindowsInstaller, WingetProvider.LaneOf(FilaWinget("Raro", "Alguien.Raro", "1", "2"), null), "sin saber cómo se instaló: de a uno (nunca choca)");
            var store = FilaWinget("App", "9NKSQGP7F2NH", "1", "2"); ((WingetRow)store.ProviderTag).Source = "msstore";
            Eq(InstallLane.WindowsInstaller, WingetProvider.LaneOf(store, null), "Microsoft Store: de a una");
            Eq(InstallLane.Sola, WingetProvider.LaneOf(FilaWinget("App Installer", "Microsoft.AppInstaller", "1.28", "1.29"), null), "winget mismo: solo, al final");
            var maquina = FilaWinget("Teams", "Microsoft.Teams", "1", "2"); ((WingetRow)maquina.ProviderTag).MachineScope = true;
            Eq(InstallLane.Sola, WingetProvider.LaneOf(maquina, null), "aprovisionado para todos (tarea como SYSTEM): solo");
            Eq(InstallLane.Sola, WingetProvider.LaneOf(FilaWinget("Npcap", "Insecure.Npcap", "1.82", "1.90"), ProgInno2057("Npcap", "1.82")), "se completa en su ventana: solo");
            var wp = new WingetProvider();
            Eq(1, wp.InstallsAtOnce(true), "con la ventana de cada instalador: de a uno");
            bool light = Performance.Light;
            try
            {
                // 2.0.58: se instala de a uno (de a varios daba errores); lo que va de a 4 son las descargas.
                Performance.Light = false; Eq(1, new WingetProvider().InstallsAtOnce(false), "2.0.58: se instala de a uno");
                Eq(1, WingetProvider.ForcedInstallsAtOnce(null), "sin la variable: de a uno");
                Eq(3, WingetProvider.ForcedInstallsAtOnce("3"), "ACTUALIZADOR_INSTALACIONES_A_LA_VEZ=3");
                Eq(4, WingetProvider.ForcedInstallsAtOnce("9"), "como mucho 4");
                Eq(1, WingetProvider.ForcedInstallsAtOnce("x"), "basura: de a uno");
                Eq(4, WingetProvider.DownloadsAtOnce(false), "descargas: de a 4");
                Eq(2, WingetProvider.DownloadsAtOnce(true), "descargas en modo liviano: de a 2");
            }
            finally { Performance.Light = light; }
        }

        /// <summary>El reparto: nunca más de 4, nunca dos de Windows Installer juntas, el complemento después de su programa.</summary>
        static void TestReparto2057()
        {
            var filas = new List<UpdateCandidate>();
            foreach (string id in new[] { "A.Uno", "B.Dos", "M.Msi1", "M.Msi2", "C.Tres", "LibreOffice", "LibreOffice.HelpPack", "D.Cuatro", "Microsoft.AppInstaller", "E.Cinco" })
                filas.Add(FilaWinget(id, id, "1", "2"));
            var pre = WingetProvider.Prerequisites(filas);
            Check(pre[6].Contains(5) && pre[5].Count == 0, "el paquete de ayuda espera a LibreOffice");
            var lanes = new List<InstallLane> { InstallLane.Libre, InstallLane.Libre, InstallLane.WindowsInstaller, InstallLane.WindowsInstaller, InstallLane.Libre,
                                                InstallLane.Libre, InstallLane.Libre, InstallLane.Libre, InstallLane.Sola, InstallLane.Libre };
            var plan = new WingetProvider.InstallPlan(lanes, pre, 4);
            var tomadas = new List<int>();
            int i;
            while (plan.TryTake(out i)) tomadas.Add(i);
            Eq("0,1,2,4", string.Join(",", tomadas.ConvertAll(x => x.ToString()).ToArray()), "las 4 primeras que pueden (la segunda MSI espera)");
            Check(!plan.TryTake(out i), "con 4 en curso no arranca otra");
            plan.Done(2);
            Check(plan.TryTake(out i) && i == 3, "terminó la MSI: arranca la otra MSI");
            plan.Done(0);
            Check(plan.TryTake(out i) && i == 5, "después LibreOffice");
            plan.Done(1);
            Check(plan.TryTake(out i) && i == 7, "su ayuda espera: sigue la próxima libre");
            plan.Done(5);
            Check(plan.TryTake(out i) && i == 6, "terminó LibreOffice: su ayuda");
            plan.Done(3); plan.Done(4);
            Check(plan.TryTake(out i) && i == 9, "la última libre");
            Check(!plan.TryTake(out i) && !plan.AnyLeft, "App Installer no va en el reparto");
            Eq("8", string.Join(",", plan.Deferred.ConvertAll(x => x.ToString()).ToArray()), "queda para el final, solo");
        }

        /// <summary>Una tanda de verdad (winget simulado): de a 4, Windows Installer de a una, App Installer al final y sola.</summary>
        static void TestInstalaDeACuatro2057()
        {
            var oldReg = WingetProvider.RegistryVersionForTests;
            bool oldPrefetch = WingetProvider.PrefetchEnabled;
            try
            {
                WingetProvider.PrefetchEnabled = false;
                WingetProvider.RegistryVersionForTests = delegate(InstalledProgram p) { return "2.0"; };
                var programas = new List<InstalledProgram>();
                var filas = new List<UpdateCandidate>();
                for (int k = 1; k <= 9; k++) { filas.Add(FilaWinget("Libre" + k, "Libre.P" + k, "1.0", "2.0")); programas.Add(ProgInno2057("Libre" + k, "1.0")); }
                for (int k = 1; k <= 3; k++) { filas.Add(FilaWinget("Msi" + k, "Msi.P" + k, "1.0", "2.0")); programas.Add(ProgMsi2057("Msi" + k, "1.0")); }
                filas.Insert(2, FilaWinget("App Installer", "Microsoft.AppInstaller", "1.0", "2.0"));
                int enCurso = 0, maximo = 0, msiEnCurso = 0, msiMaximo = 0, appInstallerJunto = 0;
                var orden = new List<string>();
                var wp = new WingetProvider();
                wp.SimulateVersion("1.29.380");
                wp.InstallsAtOnceForTests = 4;
                wp.RunForTests = delegate(string args)
                {
                    if (!args.StartsWith("upgrade")) return Salida(0x8A150014, "");
                    string id = args.Substring(args.IndexOf("--id \"") + 6); id = id.Substring(0, id.IndexOf('"'));
                    bool msi = id.StartsWith("Msi."), app = id == "Microsoft.AppInstaller";
                    int ahora = Interlocked.Increment(ref enCurso);
                    lock (orden) { orden.Add(id); if (ahora > maximo) maximo = ahora; if (app && ahora > 1) appInstallerJunto++; }
                    if (msi) { int m = Interlocked.Increment(ref msiEnCurso); lock (orden) if (m > msiMaximo) msiMaximo = m; }
                    Thread.Sleep(120);
                    if (msi) Interlocked.Decrement(ref msiEnCurso);
                    Interlocked.Decrement(ref enCurso);
                    return Salida(0, "Se encontró " + id + " [" + id + "] Versión 2.0\r\nInstalado correctamente");
                };
                var sw = System.Diagnostics.Stopwatch.StartNew();
                wp.Install(ContextoSimulado(true, programas.ToArray()), filas, delegate(UpdateCandidate x) { });
                Eq(13, orden.Count, "se instalaron las 13");
                Check(maximo == 4, "de a 4 a la vez (máximo " + maximo + ")");
                Eq(1, msiMaximo, "las de Windows Installer, de a una");
                Eq("Microsoft.AppInstaller", orden[orden.Count - 1], "App Installer al final");
                Eq(0, appInstallerJunto, "y sola");
                Check(filas.TrueForAll(delegate(UpdateCandidate x) { return x.Status == UpdateStatus.Instalada; }), "todas actualizadas");
                Log.Info("Tanda simulada de 13 (120 ms cada una): " + sw.ElapsedMilliseconds + " ms (de a una serían 1560 ms)");
            }
            finally { WingetProvider.RegistryVersionForTests = oldReg; WingetProvider.PrefetchEnabled = oldPrefetch; }
        }

        /// <summary>2.0.58: se instala de a uno y los instaladores se bajan de a 4 por adelantado; nada queda en la carpeta de winget.</summary>
        static void TestDescargasDeACuatro2057()
        {
            string temp = Path.Combine(Path.GetTempPath(), "act2057-wg-" + Guid.NewGuid().ToString("N"));
            string oldTemp = WingetProvider.WingetTempForTests;
            var oldReg = WingetProvider.RegistryVersionForTests;
            bool light = Performance.Light;
            try
            {
                Performance.Light = false;
                WingetProvider.WingetTempForTests = temp;
                WingetProvider.RegistryVersionForTests = delegate(InstalledProgram p) { return "2.0"; };
                int bajando = 0, maxBajando = 0, usadas = 0;
                var wp = new WingetProvider();
                wp.SimulateVersion("1.29.380");
                int instalando = 0, maxInstalando = 0;
                wp.DownloadForTests = delegate(string args, string folder)
                {
                    int b = Interlocked.Increment(ref bajando);
                    lock (wp) if (b > maxBajando) maxBajando = b;
                    string id = args.Substring(args.IndexOf("--id \"") + 6); id = id.Substring(0, id.IndexOf('"'));
                    Thread.Sleep(80);
                    File.WriteAllText(Path.Combine(folder, id + "_2.0_x64.exe"), "instalador de " + id);
                    Interlocked.Decrement(ref bajando);
                    return Salida(0, "Se encontró " + id + " [" + id + "] Versión 2.0\r\nInstalador descargado: " + folder);
                };
                wp.RunForTests = delegate(string args)
                {
                    if (!args.StartsWith("upgrade")) return Salida(0x8A150014, "");
                    string id = args.Substring(args.IndexOf("--id \"") + 6); id = id.Substring(0, id.IndexOf('"'));
                    string dir = Directory.Exists(temp) ? Array.Find(Directory.GetDirectories(temp), delegate(string d) { return Path.GetFileName(d).StartsWith(id + "."); }) : null;
                    string[] files = dir != null ? Directory.GetFiles(dir) : new string[0];
                    int ins = Interlocked.Increment(ref instalando);
                    lock (wp) if (ins > maxInstalando) maxInstalando = ins;
                    Thread.Sleep(150);
                    Interlocked.Decrement(ref instalando);
                    if (files.Length == 1) { Interlocked.Increment(ref usadas); File.Delete(files[0]); return Salida(0, "Se encontró " + id + " [" + id + "] Versión 2.0\r\nInstalado correctamente"); }
                    return Salida(0, "Se encontró " + id + " [" + id + "] Versión 2.0\r\nDescargando https://ejemplo.com/" + id + ".exe\r\nInstalado correctamente");
                };
                var programas = new List<InstalledProgram>();
                var filas = new List<UpdateCandidate>();
                for (int k = 1; k <= 12; k++) { filas.Add(FilaWinget("Prog" + k, "Prog.P" + k, "1.0", "2.0")); programas.Add(ProgInno2057("Prog" + k, "1.0")); }
                wp.Install(ContextoSimulado(true, programas.ToArray()), filas, delegate(UpdateCandidate x) { });
                Check(filas.TrueForAll(delegate(UpdateCandidate x) { return x.Status == UpdateStatus.Instalada; }), "todas actualizadas");
                Check(maxBajando >= 2 && maxBajando <= 4, "se bajan de a 4 (como mucho " + maxBajando + " juntas)");
                Check(usadas >= 8, "winget usó lo bajado por adelantado en " + usadas + " de 12");
                Eq(1, maxInstalando, "se instala de a uno");
                Check(!Directory.Exists(temp) || Directory.GetFiles(temp, "*", SearchOption.AllDirectories).Length == 0, "al terminar no queda nada bajado");
            }
            finally
            {
                Performance.Light = light;
                WingetProvider.WingetTempForTests = oldTemp;
                WingetProvider.RegistryVersionForTests = oldReg;
                try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            }
        }

        static void TestVersion2057()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.57") >= 0, "Actualizador 2.0.57 o posterior: " + AppInfo.Version);
        }

        static void TestVersion2058()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.58") >= 0, "Actualizador 2.0.58 o posterior: " + AppInfo.Version);
        }

        /// <summary>La instalada y la portable se publican sin lo que Actualizador no carga, y se controla que no falte nada.</summary>
        static void TestRecorte2057()
        {
            string raiz = Raiz();
            if (raiz == null) return;
            string comun = File.ReadAllText(Path.Combine(raiz, "build", "Comun.ps1"), Encoding.UTF8);
            Check(comun.Contains("function Invoke-Recorte") && comun.Contains("'verificar-carpeta'") && comun.Contains("'verificar-portable'"),
                  "Invoke-Recorte recorta y después controla que no falte nada");
            string pub = File.ReadAllText(Path.Combine(raiz, "build", "Publish.ps1"), Encoding.UTF8);
            int recorte = pub.IndexOf("Invoke-Recorte -Raiz $raiz -Carpeta $Salida", StringComparison.Ordinal);
            Check(recorte > 0 && recorte < pub.IndexOf("Sign.ps1", StringComparison.Ordinal) && recorte < pub.IndexOf("Calculando SHA256SUMS.txt", StringComparison.Ordinal),
                  "la instalada: se recorta antes de firmar y de calcular SHA256SUMS.txt");
            Check(pub.Contains("if ($Modo -eq 'Autonomo') { Invoke-Recorte"), "sólo la autónoma (la que trae .NET adentro)");
            string emp = File.ReadAllText(Path.Combine(raiz, "build", "EmpaquetarPortable.ps1"), Encoding.UTF8);
            int r2 = emp.IndexOf("Invoke-Recorte -Raiz $raiz -Portable", StringComparison.Ordinal);
            Check(r2 > 0 && r2 < emp.IndexOf("Sign.ps1", StringComparison.Ordinal) && r2 < emp.IndexOf("--comprobar-arranque'", StringComparison.Ordinal),
                  "la portable: se recorta antes de firmar y antes de la prueba de arranque");
            Check(emp.Contains("-p:EnableCompressionInSingleFile=false"), "la portable sin comprimir adentro (arranca sin descomprimir en memoria)");
            string rec = File.ReadAllText(Path.Combine(raiz, "build", "Recortar", "Program.cs"), Encoding.UTF8);
            foreach (string n in new[] { "\"System.Diagnostics.StackTrace\"", "\"System.Security.Cryptography.Pkcs\"", "\"System.Diagnostics.EventLog.Messages\"" })
                Check(rec.Contains(n), "queda siempre " + n + " (se carga por nombre o por ruta)");
            Check(rec.Contains("EsWpf(n) && asm.ContainsKey(n)"), "si el programa empezara a usar WPF, no se recorta");
            Check(File.ReadAllText(Path.Combine(raiz, "Directory.Build.props"), Encoding.UTF8).Contains("<ConcurrentGarbageCollection>false</ConcurrentGarbageCollection>"),
                  "sin recolección en segundo plano (equipos viejos)");
        }
    }
}
