// Pruebas de la 2.0.66 (usuario, 25/12/2026): «que el programa se ejecute cuando inicia Windows, haga el escaneo solo y actualice
// automáticamente todas las actualizaciones de Windows, navegadores web y 7-Zip, solo eso; en Opciones, para poder elegir; y que salga
// una notificación cada 30 minutos recordando que hay otros programas por actualizar».
using System;
using System.Collections.Generic;
using System.Xml;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static UpdateCandidate Fila2066(UpdateKind kind, string name, string id, string provider, string inst, string avail)
        {
            var c = new UpdateCandidate();
            c.Kind = kind; c.Name = name; c.Identifier = id; c.ProviderName = provider;
            c.InstalledVersion = inst; c.AvailableVersion = avail;
            c.Status = UpdateStatus.Disponible; c.Recommended = true; c.Installable = true;
            return c;
        }

        static void TestQueSeActualizaSolo2066()
        {
            // Navegadores: los que revisa Actualizador con cada fabricante, y los demás por identificador o nombre.
            Check(AutoUpdate.IsBrowser(Fila2066(UpdateKind.Programa, "Google Chrome", "navegador:chrome", BrowserProvider.ProviderId, "130.0", "131.0")), "Chrome (navegadores)");
            foreach (string id in new[] { "Brave.Brave", "Opera.OperaGX", "Opera.Opera", "Vivaldi.Vivaldi", "Mozilla.Firefox.ESR", "Google.Chrome.Canary", "Microsoft.Edge.Beta", "TorProject.TorBrowser" })
                Check(AutoUpdate.IsBrowser(Fila2066(UpdateKind.Programa, "x", id, WingetProvider.ProviderId, "1", "2")), "navegador por identificador: " + id);
            foreach (string id in new[] { "Google.ChromeRemoteDesktop", "Microsoft.EdgeWebView2Runtime", "Microsoft.EdgeDriver", "Mozilla.Thunderbird" })
                Check(!AutoUpdate.IsBrowser(Fila2066(UpdateKind.Programa, "x", id, WingetProvider.ProviderId, "1", "2")), "no es navegador: " + id);
            Check(AutoUpdate.IsBrowser(Fila2066(UpdateKind.Programa, "Opera GX Stable 115.0", "", VendorProvider.ProviderId, "1", "2")), "Opera GX por el nombre");
            Check(!AutoUpdate.IsBrowser(Fila2066(UpdateKind.Programa, "Microsoft Edge WebView2 Runtime", "", WingetProvider.ProviderId, "1", "2")), "WebView2 no es un navegador");
            Check(!AutoUpdate.IsBrowser(Fila2066(UpdateKind.Programa, "Google Chrome Remote Desktop Host", "", WingetProvider.ProviderId, "1", "2")), "Escritorio remoto de Chrome tampoco");
            Check(!AutoUpdate.IsBrowser(Fila2066(UpdateKind.Store, "Microsoft Edge", "", StoreProvider.ProviderId, "1", "2")), "sólo programas");

            // 7-Zip (no otras ediciones).
            Check(AutoUpdate.IsSevenZip(Fila2066(UpdateKind.Programa, "7-Zip 25.01 (x64)", "7zip.7zip", WingetProvider.ProviderId, "25.01", "26.00")), "7-Zip de winget");
            Check(AutoUpdate.IsSevenZip(Fila2066(UpdateKind.Programa, "7-Zip 25.01 (x64)", "", VendorProvider.ProviderId, "25.01", "26.00")), "7-Zip de la página oficial");
            Check(!AutoUpdate.IsSevenZip(Fila2066(UpdateKind.Programa, "7-Zip ZS 24.09 (x64)", "mcmilk.7zip-zstd", WingetProvider.ProviderId, "1", "2")) &&
                  !AutoUpdate.IsSevenZip(Fila2066(UpdateKind.Programa, "PeaZip", "Giorgiotani.Peazip", WingetProvider.ProviderId, "1", "2")), "otras ediciones u otros compresores no");

            // Lo que se instala solo.
            var wu = Fila2066(UpdateKind.WindowsUpdate, "2026-12 Actualización acumulativa (KB5048685)", "kb", WindowsUpdateProvider.ProviderId, "", "");
            var wuOpcional = Fila2066(UpdateKind.WindowsUpdate, "Versión preliminar (KB5049999)", "kb2", WindowsUpdateProvider.ProviderId, "", ""); wuOpcional.Recommended = false;
            var driver = Fila2066(UpdateKind.Controlador, "Intel - Display - 31.0", "drv", WindowsUpdateProvider.ProviderId, "30", "31");
            var chrome = Fila2066(UpdateKind.Programa, "Google Chrome", "navegador:chrome", BrowserProvider.ProviderId, "130.0", "131.0");
            var firefoxRepetido = Fila2066(UpdateKind.Programa, "Mozilla Firefox (x64 es-AR)", "navegador:firefox", BrowserProvider.ProviderId, "133.0", "134.0"); firefoxRepetido.ManualOnly = true;
            var siete = Fila2066(UpdateKind.Programa, "7-Zip 25.01 (x64)", "7zip.7zip", WingetProvider.ProviderId, "25.01", "26.00");
            var sietePagina = Fila2066(UpdateKind.Programa, "7-Zip 24.08", "7zip", SiteProvider.ProviderId, "24.08", "26.00");
            var vlc = Fila2066(UpdateKind.Programa, "VLC media player", "VideoLAN.VLC", WingetProvider.ProviderId, "3.0.20", "3.0.21");
            var braveAlDia = Fila2066(UpdateKind.Programa, "Brave", "Brave.Brave", WingetProvider.ProviderId, "1.73", "1.73"); braveAlDia.Status = UpdateStatus.AlDia;
            var todo = new List<UpdateCandidate> { wu, wuOpcional, driver, chrome, firefoxRepetido, siete, sietePagina, vlc, braveAlDia };
            var elegido = AutoUpdate.SelectAutomatic(todo, new AutoUpdateSettings());
            Check(elegido.Count == 3 && elegido.Contains(wu) && elegido.Contains(chrome) && elegido.Contains(siete),
                  "Windows, Chrome y 7-Zip; no lo opcional, los controladores, lo que ya se repitió, lo que sólo abre la página ni VLC: " + elegido.Count);
            var soloWindows = new AutoUpdateSettings { Browsers = false, SevenZip = false };
            Check(AutoUpdate.SelectAutomatic(todo, soloWindows).Count == 1 && soloWindows.Describe() == "Windows", "se respeta lo elegido");
            Eq("Windows, los navegadores y 7-Zip", new AutoUpdateSettings().Describe(), "descripción");
            Eq("nada", new AutoUpdateSettings { Windows = false, Browsers = false, SevenZip = false }.Describe(), "nada elegido");

            // Lo que queda: lo de «Para actualizar» (VLC), sin lo que se acaba de instalar.
            wu.Status = UpdateStatus.Instalada; chrome.Status = UpdateStatus.Instalada; siete.Status = UpdateStatus.Fallida;
            var queda = AutoUpdate.Remaining(todo);
            var nombres = queda.ConvertAll(delegate(PendingItem p) { return p.Name; });
            Check(nombres.Contains("VLC media player") && nombres.Contains("7-Zip 25.01 (x64)") && !nombres.Contains("Google Chrome") && !nombres.Contains("Brave"),
                  "quedan VLC y 7-Zip (falló); Chrome ya está: " + string.Join(", ", nombres.ToArray()));

            // Opciones guardadas.
            var d = new Dictionary<string, string>();
            Func<string, string> leer = delegate(string k) { string v; return d.TryGetValue(k, out v) ? v : null; };
            var s = AutoUpdateSettings.From(leer);
            Check(s.Windows && s.Browsers && s.SevenZip && s.ReminderMinutes == 30, "de fábrica: todo y cada 30 minutos");
            d["autoNavegadores"] = "false"; d["recordatorioMinutos"] = "5";
            s = AutoUpdateSettings.From(leer);
            Check(!s.Browsers && s.Windows && s.ReminderMinutes == AutoUpdate.MinReminderMinutes, "sin navegadores; 5 minutos sube al mínimo (10)");
            d["recordatorioMinutos"] = "0"; Eq(0, AutoUpdateSettings.From(leer).ReminderMinutes, "0: sin recordatorios");
            d["recordatorioMinutos"] = "5000"; Eq(AutoUpdate.MaxReminderMinutes, AutoUpdateSettings.From(leer).ReminderMinutes, "tope de 8 horas");
            d["recordatorioMinutos"] = "basura"; Eq(30, AutoUpdateSettings.From(leer).ReminderMinutes, "lo que no se entiende: de fábrica");
        }

        static void TestRecordatorios2066()
        {
            var desde = new DateTime(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);
            var pend = new List<PendingItem>
            {
                new PendingItem { Name = "VLC media player", Kind = UpdateKind.Programa, Installed = "3.0.20", Available = "3.0.21" },
                new PendingItem { Name = "AIMP", Kind = UpdateKind.Programa, Installed = "5.40.2714", Available = "5.40.2731" },
                new PendingItem { Name = "7-Zip 25.01 (x64)", Kind = UpdateKind.Programa, Installed = "25.01", Available = "26.00" },
                new PendingItem { Name = "Zoom Workplace", Kind = UpdateKind.Programa, Installed = "6.2", Available = "6.3" },
                new PendingItem { Name = "Intel(R) Wi-Fi 6 AX201", Kind = UpdateKind.Controlador, Installed = "22.1", Available = "23.0" },
                new PendingItem { Name = "Programa que se desinstaló", Kind = UpdateKind.Programa, Installed = "1.0", Available = "2.0" }
            };
            var programas = new List<InstalledProgram>
            {
                new InstalledProgram { Name = "VLC media player", Version = "3.0.21" },          // lo actualizó la ventana
                new InstalledProgram { Name = "AIMP", Version = "5.40.2714" },                   // sigue igual
                new InstalledProgram { Name = "7-Zip 26.00 (x64)", Version = "26.00" },          // el nombre cambió con la versión
                new InstalledProgram { Name = "Zoom Workplace", Version = "6.2" }
            };
            var historial = new List<HistoryEntry>
            {
                new HistoryEntry { When = desde.AddMinutes(10).ToLocalTime(), Name = "Zoom Workplace", StatusCode = UpdateStatus.Instalada.ToString() },
                new HistoryEntry { When = desde.AddMinutes(-60).ToLocalTime(), Name = "AIMP", StatusCode = UpdateStatus.Instalada.ToString() },     // antes: no cuenta
                new HistoryEntry { When = desde.AddMinutes(20).ToLocalTime(), Name = "Intel(R) Wi-Fi 6 AX201", StatusCode = UpdateStatus.Fallida.ToString() }
            };
            var siguen = AutoUpdate.StillPending(pend, programas, historial, desde);
            var n = siguen.ConvertAll(delegate(PendingItem p) { return p.Name; });
            Check(n.Count == 2 && n.Contains("AIMP") && n.Contains("Intel(R) Wi-Fi 6 AX201"),
                  "siguen AIMP (misma versión) y el controlador (falló); no VLC, 7-Zip (con su nombre nuevo), Zoom (historial) ni lo desinstalado: " + string.Join(", ", n.ToArray()));
            Check(AutoUpdate.StillPending(pend, new List<InstalledProgram>(), null, desde).Count == pend.Count, "sin poder leer los programas, no se descarta nada");

            Eq("Quedan 6 por actualizar: VLC media player, AIMP, 7-Zip 25.01 (x64) y 3 más. Tocá para abrir Actualizador.", AutoUpdate.ReminderText(pend), "texto del recordatorio");
            Eq("Queda 1 por actualizar: AIMP. Tocá para abrir Actualizador.", AutoUpdate.ReminderText(siguen.GetRange(0, 1)), "uno solo");
            Eq("Actualizador: quedan 2 actualizaciones", AutoUpdate.ReminderTitle(siguen), "título");

            // El aviso de lo que se hizo solo.
            var wu = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "KB5048685", Status = UpdateStatus.RequiereReinicio };
            var wu2 = new UpdateCandidate { Kind = UpdateKind.WindowsUpdate, Name = "Defender", Status = UpdateStatus.Instalada };
            var chrome = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "Google Chrome", Status = UpdateStatus.Instalada };
            var siete = new UpdateCandidate { Kind = UpdateKind.Programa, Name = "7-Zip 25.01 (x64)", Status = UpdateStatus.Fallida };
            string title, text;
            AutoUpdate.Summary(new List<UpdateCandidate> { wu, wu2, chrome, siete }, siguen, "Windows, los navegadores y 7-Zip", out title, out text);
            Eq("Actualizador actualizó 2 actualizaciones de Windows y Google Chrome", title, "título del aviso");
            Check(text.StartsWith("No se pudo: 7-Zip. Reiniciá el equipo para terminar. Quedan 2 por actualizar: AIMP"), "texto: " + text);
            AutoUpdate.Summary(new List<UpdateCandidate>(), siguen, "Windows, los navegadores y 7-Zip", out title, out text);
            Check(title == "Actualizador: quedan 2 actualizaciones" && text.StartsWith("Windows, los navegadores y 7-Zip están al día. Quedan 2"), "nada para instalar solo: " + title + " / " + text);
            AutoUpdate.Summary(new List<UpdateCandidate>(), new List<PendingItem>(), "los navegadores", out title, out text);
            Check(title == "Actualizador: todo al día" && text == "Los navegadores están al día.", "todo al día: " + text);
            AutoUpdate.Summary(new List<UpdateCandidate> { chrome }, new List<PendingItem>(), "los navegadores", out title, out text);
            Check(text == "No queda nada más por actualizar.", "instaló y no queda nada: " + text);
        }

        static void TestTareaAlIniciarWindows2066()
        {
            string xml = AutoUpdate.TaskXml(@"C:\Program Files\Actualizador & Cía\Actualizador.Aviso.exe", "S-1-5-21-1-2-3-1001", @"PC6\Pc6");
            var doc = new XmlDocument();
            doc.LoadXml(xml.Replace("encoding=\"UTF-16\"", ""));
            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("t", "http://schemas.microsoft.com/windows/2004/02/mit/task");
            Func<string, string> v = delegate(string path) { var n = doc.SelectSingleNode(path, ns); return n == null ? null : n.InnerText; };
            Eq(@"PC6\Pc6", v("/t:Task/t:Triggers/t:LogonTrigger/t:UserId"), "al iniciar la sesión de ese usuario");
            // 2.0.67: un minuto (era dos; ver Pruebas2067).
            Eq("PT60S", v("/t:Task/t:Triggers/t:LogonTrigger/t:Delay"), "un minuto después (que Windows termine de arrancar)");
            Eq("HighestAvailable", v("/t:Task/t:Principals/t:Principal/t:RunLevel"), "como administrador, sin preguntar");
            Eq("S-1-5-21-1-2-3-1001", v("/t:Task/t:Principals/t:Principal/t:UserId"), "con su cuenta");
            Eq("IgnoreNew", v("/t:Task/t:Settings/t:MultipleInstancesPolicy"), "una sola a la vez");
            Eq("7", v("/t:Task/t:Settings/t:Priority"), "prioridad baja");
            Eq("PT12H", v("/t:Task/t:Settings/t:ExecutionTimeLimit"), "hasta 12 horas (lo que dura recordando)");
            Eq(@"C:\Program Files\Actualizador & Cía\Actualizador.Aviso.exe", v("/t:Task/t:Actions/t:Exec/t:Command"), "el aviso de la carpeta instalada (con & escapado)");
            Eq(AutoUpdate.Argument, v("/t:Task/t:Actions/t:Exec/t:Arguments"), "--automatica");
            Check(AutoUpdate.TaskName("Pc6") == "Actualizador - Actualización automática (Pc6)" && AutoUpdate.TaskName("Pc6").StartsWith("Actualizador - "),
                  "el nombre empieza con «Actualizador - »: el desinstalador la quita y el instalador la conserva");

            var os = new OsInfo(); os.IsWindows = true; os.Major = 10; os.Build = 26100;
            Check(AutoUpdate.Unavailable(os, true, true).StartsWith("La versión portable no se ejecuta sola"), "la portable no");
            string sinAdmin = AutoUpdate.Unavailable(os, false, false);
            Check(sinAdmin != null && (sinAdmin.Contains("como administrador") || sinAdmin.Contains("Falta")), "sin administrador (o sin el aviso) no: " + sinAdmin);

            string raiz = Raiz();
            if (raiz == null) return;
            string aviso = Leer(raiz, "src/Actualizador.Aviso/Program.cs");
            Check(aviso.Contains("if (list.Contains(AutoUpdate.Argument)) return RunAutomatic();"), "el aviso atiende --automatica");
            string auto = Leer(raiz, "src/Actualizador.Aviso/Automatica.cs");
            Check(auto.Contains("manager.CloseRunning = false;") && auto.Contains("manager.RepeatUntilDone = false;") && auto.Contains("manager.Interactive = false;"),
                  "nunca cierra programas abiertos ni instala otra cosa en vueltas siguientes");
            Check(auto.Contains("chosen.Count > 0 && WindowOpen()") && auto.Contains("if (WindowOpen()) { Log.Info(\"Recordatorio:"), "con la ventana abierta no instala solo ni recuerda");
            Check(auto.Contains("reminder.Interval = settings.ReminderMinutes * 60000;") && auto.Contains("AutoUpdate.StillPending(pending, programs, history, startedUtc)"),
                  "recuerda cada tantos minutos lo que sigue pendiente");
            Check(!auto.Contains("Restart") && !auto.Contains("shutdown"), "nunca reinicia el equipo");
            string opciones = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
            Check(opciones.Contains("Al iniciar Windows, buscar e instalar solas estas actualizaciones:") && opciones.Contains("AutoUpdate.Register()") && opciones.Contains("AutoUpdate.Unregister()"),
                  "se elige en Opciones");
            string app = Leer(raiz, "src/Actualizador.App/Program.cs");
            Check(app.Contains("d[\"autoNavegadores\"] = AutoBrowsers;") && app.Contains("d[\"recordatorioMinutos\"] = AutoUpdate.ClampReminder(ReminderMinutes);"), "se guarda en opciones.json");
            string inst = Leer(raiz, "deploy/Uninstall-Actualizador.ps1");
            Check(inst.Contains("$t.Name -like 'Actualizador - *'"), "el desinstalador quita las tareas «Actualizador - …»");
        }

        static void TestVersion2066()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.66") >= 0, "Actualizador 2.0.66 o posterior: " + AppInfo.Version);
        }
    }
}
