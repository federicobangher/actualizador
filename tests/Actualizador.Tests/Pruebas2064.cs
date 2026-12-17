// Pruebas de la 2.0.64 (usuario, 17/12/2026: «fijate por qué después de un rato de uso el programa se cierra solo»; las fallas
// son de otra computadora, no de la que se pudo revisar). Lo que se agrega para saberlo con certeza y lo que ya se corrige:
// - cada ventana deja una marca; si la vez siguiente la marca sigue ahí, esa sesión terminó sin cerrarse y se anota qué estaba
//   haciendo y lo que Windows registró de Actualizador.exe (errores, .NET, cuelgues, apagados);
// - el registro dice cómo se cerró cada ventana (usuario, Windows, Administrador de tareas, el programa para actualizarse…);
// - la versión nueva que se baja sola ya no cierra la ventana si el usuario la está usando: se instala al cerrar;
// - con otra ventana de Actualizador abierta no se instala sola (el instalador las cierra a todas a la fuerza);
// - ningún hilo en segundo plano de la ventana puede cerrar el programa con una excepción.
using System;
using System.Collections.Generic;
using System.IO;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestSesionesQueTerminanSinCerrarse2064()
        {
            string dir = Path.Combine(Path.GetTempPath(), "sp2064-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var t0 = new DateTime(2026, 12, 17, 13, 0, 0, DateTimeKind.Utc);
                Func<int, DateTime?> ninguno = delegate(int pid) { return null; };

                // Primera vez: nada anterior; queda la marca de esta.
                var antes = SessionWatch.Begin(dir, "2.0.63", 111, t0, ninguno);
                Eq(0, antes.Count, "primera vez: nada que contar");
                Check(File.Exists(Path.Combine(dir, SessionWatch.FolderName, "111.json")) && SessionWatch.Active, "la marca de esta ventana");
                SessionWatch.Note("Instalando 7-Zip 25.01…");
                SessionWatch.Flush();

                // Se cae sin cerrar la ventana: la próxima vez se cuenta qué estaba haciendo.
                var t1 = t0.AddMinutes(40);
                var fin = SessionWatch.Begin(dir, "2.0.63", 222, t1, ninguno);
                Eq(1, fin.Count, "la sesión anterior terminó sin cerrarse");
                Check(fin[0].Pid == 111 && fin[0].Version == "2.0.63" && fin[0].StartedUtc == t0, "cuál fue");
                Check(fin[0].Doing == "Instalando 7-Zip 25.01…" && fin[0].DoingUtc.HasValue, "y lo último que estaba haciendo");
                Check(!File.Exists(Path.Combine(dir, SessionWatch.FolderName, "111.json")) && File.Exists(Path.Combine(dir, SessionWatch.FolderName, "222.json")),
                      "su marca se borra (se cuenta una sola vez) y queda la nueva");
                string texto = SessionWatch.Describe(fin[0], "2.0.63");
                Check(texto.StartsWith("La vez anterior Actualizador 2.0.63 (abierto el ") && texto.Contains("se cerró sin que lo cerraras") &&
                      texto.Contains("Lo último que estaba haciendo: «Instalando 7-Zip 25.01…»"), "el texto: " + texto);
                Check(!texto.Contains("pudo cerrarla esa instalación"), "misma versión: no se culpa a una instalación");
                Check(SessionWatch.Describe(fin[0], "2.0.64").Contains("Después se instaló la 2.0.64: pudo cerrarla esa instalación"),
                      "si después hay otra versión, pudo cerrarla su instalador (cierra a la fuerza las ventanas abiertas)");

                // Un error que cierra el programa queda en la marca.
                SessionWatch.NoteCrash(new InvalidOperationException("la colección cambió"));
                var t2 = t1.AddMinutes(5);
                fin = SessionWatch.Begin(dir, "2.0.64", 333, t2, ninguno);
                Check(fin.Count == 1 && fin[0].Crash == "InvalidOperationException: la colección cambió", "el error que lo cerró");
                Check(SessionWatch.Describe(fin[0], "2.0.64").Contains(", por un error: InvalidOperationException: la colección cambió") &&
                      !SessionWatch.Describe(fin[0], "2.0.64").Contains("pudo cerrarla"), "con el error a la vista, no se adivina otra causa");

                // Cerrada como corresponde: no se cuenta nada.
                SessionWatch.End();
                Check(!SessionWatch.Active && !File.Exists(Path.Combine(dir, SessionWatch.FolderName, "333.json")), "al cerrar bien se borra la marca");
                Eq(0, SessionWatch.Begin(dir, "2.0.64", 444, t2.AddMinutes(1), ninguno).Count, "y la vez siguiente no hay nada que contar");

                // Otra ventana abierta ahora mismo (el mismo proceso, empezado a la misma hora): no es un cierre.
                var t3 = t2.AddMinutes(2);
                Func<int, DateTime?> abierta444 = delegate(int pid) { return pid == 444 ? (DateTime?)t2.AddMinutes(1).AddSeconds(2) : null; };
                Eq(0, SessionWatch.Begin(dir, "2.0.64", 555, t3, abierta444).Count, "la otra ventana sigue abierta: no se cuenta");
                Check(File.Exists(Path.Combine(dir, SessionWatch.FolderName, "444.json")), "y su marca queda");
                Func<int, DateTime?> sinPermiso = delegate(int pid) { return pid == 444 ? (DateTime?)DateTime.MinValue : null; };
                var sinHora = SessionWatch.Begin(dir, "2.0.64", 556, t3, sinPermiso);
                Check(!sinHora.Exists(delegate(SessionWatch.Ended e) { return e.Pid == 444; }), "abierta pero sin poder leer su hora: tampoco");
                Check(sinHora.Exists(delegate(SessionWatch.Ended e) { return e.Pid == 555; }), "(la 555, que no se cerró, sí)");
                // El número de proceso lo reusó otro programa más tarde: la sesión sí terminó.
                Func<int, DateTime?> reusado = delegate(int pid) { return pid == 444 ? (DateTime?)t3.AddHours(1) : null; };
                var otra = SessionWatch.Begin(dir, "2.0.64", 557, t3, reusado);
                Check(otra.Exists(delegate(SessionWatch.Ended e) { return e.Pid == 444; }), "número de proceso reusado: terminó");

                // Una marca rota se descarta sin contarla.
                File.WriteAllText(Path.Combine(dir, SessionWatch.FolderName, "999.json"), "{ roto");
                var rota = SessionWatch.Begin(dir, "2.0.64", 558, t3, ninguno);
                Check(!rota.Exists(delegate(SessionWatch.Ended e) { return e.Pid == 999; }) && !File.Exists(Path.Combine(dir, SessionWatch.FolderName, "999.json")), "marca rota: se borra");
                SessionWatch.End();

                // Sin carpeta, nunca falla.
                Eq(0, SessionWatch.Begin(null, "2.0.64", 1, t3, ninguno).Count, "sin carpeta no hace nada");
            }
            finally { SessionWatch.End(); try { Directory.Delete(dir, true); } catch { } }
        }

        static void TestEventosDeWindows2064()
        {
            var desde = new DateTime(2026, 12, 17, 13, 0, 0, DateTimeKind.Utc);
            string app = SessionWatch.ApplicationQuery(desde);
            Check(app.Contains("Provider[@Name='Application Error']") && app.Contains("Provider[@Name='.NET Runtime']") && app.Contains("Provider[@Name='Application Hang']") &&
                  app.Contains("Provider[@Name='Windows Error Reporting']") && app.Contains("@SystemTime>='2026-12-17T13:00:00.000Z'"), "registro Application: " + app);
            string sys = SessionWatch.SystemQuery(desde);
            Check(sys.Contains("EventID=6008") && sys.Contains("EventID=41") && sys.Contains("EventID=1074") && sys.Contains("2026-12-17T13:00:00.000Z"), "registro System");

            string xml =
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='Application Error'/><EventID Qualifiers='0'>1000</EventID>" +
                "<TimeCreated SystemTime='2026-12-17T13:41:02.1234567Z'/></System><EventData><Data>Actualizador.exe</Data><Data>2.0.63.0</Data>" +
                "<Data>KERNELBASE.dll</Data><Data>c0000409</Data></EventData></Event>" +
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='.NET Runtime'/><EventID Qualifiers='0'>1026</EventID>" +
                "<TimeCreated SystemTime='2026-12-17T13:41:01.0000000Z'/></System><EventData><Data>Application: Actualizador.exe&#xD;&#xA;CoreCLR Version: 8.0.34&#xD;&#xA;" +
                "Description: The process was terminated due to an unhandled exception.&#xD;&#xA;Exception Info: System.NullReferenceException: Object reference not set &amp; more</Data></EventData></Event>" +
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><Provider Name='Application Error'/><EventID>1000</EventID>" +
                "<TimeCreated SystemTime='2026-12-17T13:30:00.0000000Z'/></System><EventData><Data>chrome.exe</Data></EventData></Event>";
            var ev = SessionWatch.ParseEvents(xml, "Actualizador.exe", false);
            Eq(2, ev.Count, "sólo los de Actualizador.exe (no los de chrome.exe)");
            Check(ev[0].Contains("Application Error 1000: Actualizador.exe | 2.0.63.0 | KERNELBASE.dll | c0000409"), "error de la aplicación, con su código: " + ev[0]);
            Check(ev[1].Contains(".NET Runtime 1026: Application: Actualizador.exe CoreCLR Version: 8.0.34") && ev[1].Contains("System.NullReferenceException: Object reference not set & more"),
                  "el error de .NET con la excepción (en una línea): " + ev[1]);
            Check(ev[0].StartsWith(new DateTime(2026, 12, 17, 13, 41, 2, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM HH:mm:ss")), "con la hora local");
            string apagado = "<Event><System><Provider Name='EventLog'/><EventID Qualifiers='32768'>6008</EventID><TimeCreated SystemTime='2026-12-17T14:00:00Z'/></System>" +
                             "<EventData><Data>14:00:00</Data><Data>‎17/‎12/‎2026</Data></EventData></Event>";
            var ap = SessionWatch.ParseEvents(apagado, "Actualizador.exe", true);
            Check(ap.Count == 1 && ap[0].Contains("EventLog 6008"), "los apagados inesperados van todos");
            Eq(0, SessionWatch.ParseEvents("", "x", true).Count, "sin salida, nada");
            Eq(0, SessionWatch.ParseEvents("basura <Event sin cerrar", "x", true).Count, "salida rota, nada");
        }

        static void TestActualizacionPropiaNoCierraEnUso2064()
        {
            // El guion de la versión nueva puede no volver a abrir Actualizador (cuando se instala porque el usuario cerró el programa).
            string conReabrir = SelfInstall.Script(@"C:\Windows\Temp\Actualizador-1\entrega", 4321, @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe",
                                                   @"C:\Program Files\Actualizador\Actualizador.exe", @"C:\Windows\Temp\Actualizador-1\instalacion-automatica.log");
            string sinReabrir = SelfInstall.Script(@"C:\Windows\Temp\Actualizador-1\entrega", 4321, @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe",
                                                   @"C:\Program Files\Actualizador\Actualizador.exe", @"C:\Windows\Temp\Actualizador-1\instalacion-automatica.log", false);
            Check(conReabrir.Contains("start \"\" \"C:\\Program Files\\Actualizador\\Actualizador.exe\""), "como siempre: se vuelve a abrir");
            Check(!sinReabrir.Contains("start \"\"") && sinReabrir.Contains("Install-Actualizador.ps1") && sinReabrir.Contains("rd /s /q"), "al cerrar el programa: instala y limpia, sin volver a abrirlo");
            string portable = SelfInstall.PortableScript(@"C:\Windows\Temp\Actualizador-1\entrega", 4242, @"C:\Windows\System32\WindowsPowerShell\v1.0\powershell.exe",
                                                         @"C:\Windows\System32\robocopy.exe", @"D:\Programas\Actualizador\", @"C:\Windows\Temp\Actualizador-1\instalacion-automatica.log", false);
            Check(!portable.Contains("start \"\"") && portable.Contains("robocopy.exe"), "la portable igual");

            string raiz = Raiz();
            if (raiz == null) return;
            string form = Leer(raiz, "src/Actualizador.App/MainForm.cs");
            Check(form.Contains("if (auto && !busy) InstallNewVersion(false);"), "la que se baja sola al abrir no la pidió el usuario");
            Check(form.Contains("bool inUse = busy || OwnedForms.Length > 0 || (!userAsked && userActed) || OtherWindows() > 0;"),
                  "si el usuario ya está usando la ventana (o hay otra abierta), no se cierra: queda lista");
            Check(form.Contains("string why = SelfInstall.Launch(deferredStaged, deferredVersion, false);"), "y se instala al cerrar, sin volver a abrirse");
            Check(form.Contains("Application.AddMessageFilter(inputWatch);") && form.Contains("m.Msg == 0x100") && form.Contains("m.Msg == 0x201"), "se nota cuando el usuario usa la ventana (teclado o mouse)");
            Check(form.Contains("Log.Info(\"Ventana cerrada: \" + CloseNote + \".\");") && form.Contains("case CloseReason.TaskManagerClosing:") &&
                  form.Contains("case CloseReason.WindowsShutDown:"), "el registro dice cómo se cerró la ventana");
            Check(form.Contains("SessionWatch.End();") && form.Contains("CheckPreviousSessions();") && form.Contains("SessionWatch.ReadWindowsEvents("),
                  "al abrir se revisa si la vez anterior se cerró sola, con lo que registró Windows");
            string prog = Leer(raiz, "src/Actualizador.App/Program.cs");
            Check(prog.Contains("SessionWatch.NoteCrash(ex);") && prog.Contains("PreviousSessions = SessionWatch.Begin(") && prog.Contains("AppDomain.CurrentDomain.ProcessExit +="),
                  "el error que cierra el programa queda anotado para la vez siguiente");
            string ops = Leer(raiz, "src/Actualizador.App/MainForm.Operations.cs");
            Check(ops.Contains("SessionWatch.Note(m);") && ops.Contains("SessionWatch.Note(value ? (message ?? \"trabajando\")"), "se anota qué está haciendo");

            // Ningún hilo de la ventana deja escapar una excepción (en .NET, eso cierra el programa entero).
            string opciones = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
            Check(opciones.Contains("try { r = SelfUpdate.Check(src, AppInfo.Version); SelfUpdate.Save(SelfUpdate.StatePath, r, src); }"), "Opciones › buscar versión nueva");
            Check(Leer(raiz, "src/Actualizador.App/MainForm.Sources.cs").Contains("try { reading = SiteVersions.ReadPage(saved, name, publisher, installed, out error); }"), "leer la página de un programa");
            Check(form.Contains("try { staged = SelfInstall.Stage("), "bajar la versión nueva");
            Check(!opciones.Contains("new ToolTip().SetToolTip(") && opciones.Contains("if (disposing) tips.Dispose();"), "Opciones ya no deja ventanas de ayuda sin liberar cada vez que se abre");
        }

        static void TestVersion2064()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.64") >= 0, "Actualizador 2.0.64 o posterior: " + AppInfo.Version);
        }
    }
}
