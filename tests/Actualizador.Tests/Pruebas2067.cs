// Pruebas de la 2.0.67 (usuario, 25/12/2026): «cuando le pongo para que inicie cuando arranca Windows no arranca». Los registros de
// su PC mostraron que arrancaba (14:44, 15:05 y 16:12), pero en silencio: el ícono queda escondido junto al reloj en Windows 11, sólo
// avisaba al terminar si había algo y, con la ventana abierta (dos de las tres veces), buscaba y no hacía nada.
using System;
using System.Xml;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestAvisaAlEmpezar2067()
        {
            var s = new AutoUpdateSettings();
            string title, text;
            AutoUpdate.StartNotice(s, false, out title, out text);
            Check(title == "Actualizador está buscando actualizaciones" && text.Contains("instala solas las de Windows, los navegadores y Office") && text.Contains("cuando termine"),
                  "al empezar: " + title + " / " + text);
            AutoUpdate.StartNotice(s, true, out title, out text);
            Check(title.Contains("en espera") && text.StartsWith("Cuando cierres la ventana de Actualizador"), "con la ventana abierta: " + title + " / " + text);
            s.Windows = false; s.Office = false;
            AutoUpdate.StartNotice(s, false, out title, out text);
            Check(text.Contains("las de los navegadores"), "sólo navegadores: " + text);
            Check(title.Length <= 63, "el título entra en el aviso de Windows");
            Check(AutoUpdate.LogonDelaySeconds == 60, "un minuto después de iniciar la sesión (eran dos)");
            Check(AutoUpdate.MaxWaitForWindow <= TimeSpan.FromHours(11), "espera la ventana menos que lo que dura la tarea (12 horas)");

            string raiz = Raiz();
            if (raiz == null) return;
            string auto = Leer(raiz, "src/Actualizador.Aviso/Automatica.cs");
            int aviso = auto.IndexOf("AutoUpdate.StartNotice(settings, openAtStart, out title, out text);", StringComparison.Ordinal);
            int red = auto.IndexOf("WaitForNetwork();", aviso < 0 ? 0 : aviso, StringComparison.Ordinal);
            int busca = auto.IndexOf("manager.Scan(ctx, report);", StringComparison.Ordinal);
            Check(aviso > 0 && red > aviso && busca > red, "avisa apenas arranca, antes de esperar la red y de buscar");
            Check(auto.Contains("while (WindowOpen() && DateTime.UtcNow < giveUp) Thread.Sleep(15000);"), "con la ventana abierta espera a que se cierre");
            Check(auto.Contains("if (chosen.Count > 0 && WindowOpen() && DateTime.UtcNow < giveUp)") && auto.Contains("continue;"),
                  "si se abre mientras busca, espera y busca de nuevo");
            Check(auto.Contains("if (chosen.Count > 0 && !WindowOpen())"), "nunca instala con la ventana abierta");
            Check(!auto.Contains("if (something ||") && auto.Contains("// 2.0.67: siempre se avisa cómo quedó"), "al terminar avisa siempre (también todo al día)");
            Check(auto.Contains("if (x.SessionId == session) open = true;"), "sólo cuenta la ventana de esta sesión");
            // 2.0.78: la abre sin buscar (una búsqueda por día; la ventana muestra lo de hoy).
            Check(auto.Contains("EventHandler open = delegate { OpenActualizador(\"\"); };"), "tocar el aviso abre Actualizador también mientras busca");
            Check(!auto.Contains("Restart") && !auto.Contains("shutdown") && auto.Contains("manager.CloseRunning = false;"), "sigue sin reiniciar ni cerrar programas");
        }

        static void TestOtraCuenta2067()
        {
            Check(AutoUpdate.OtherAccount(@"PC6\Pc6", @"PC6\Pc6") == null, "la misma cuenta");
            Check(AutoUpdate.OtherAccount(@"PC6\Pc6", @"pc6\PC6") == null, "sin distinguir mayúsculas");
            Check(AutoUpdate.OtherAccount("Pc6", @"PC6\Pc6") == null, "sin dominio de un lado");
            Check(AutoUpdate.OtherAccount(null, @"PC6\Pc6") == null && AutoUpdate.OtherAccount(@"PC6\Pc6", null) == null, "si no se sabe, no se frena");
            string otra = AutoUpdate.OtherAccount(@"PC6\Admin", @"PC6\Juan");
            Check(otra != null && otra.Contains(@"PC6\Admin") && otra.Contains(@"PC6\Juan") && otra.Contains("no correría"), "con otra cuenta lo dice: " + otra);
            Check(AutoUpdate.OtherAccount(@"DOMINIO\juan", @"PC6\juan") != null, "mismo nombre en otro dominio es otra cuenta");

            string raiz = Raiz();
            if (raiz == null) return;
            string engine = Leer(raiz, "src/Actualizador.Engine/Updates/AutoUpdate.cs");
            Check(engine.Contains("?? OtherAccount(ProcessUser(), SessionUser());"), "no la registra para otra cuenta");
            string opciones = Leer(raiz, "src/Actualizador.App/OptionsForm.cs");
            Check(opciones.Contains("why = AutoUpdate.OtherAccount(me, AutoUpdate.SessionUser());"), "Opciones lo explica y no deja activarla");
        }

        static void TestTareaVieja2067()
        {
            string exe = @"C:\Program Files\Actualizador\Actualizador.Aviso.exe";
            string actual = AutoUpdate.TaskXml(exe, "S-1-5-21-1-2-3-1001", @"PC6\Pc6");
            Check(!AutoUpdate.NeedsRefresh(actual, exe), "la de esta versión no se toca");
            Check(AutoUpdate.NeedsRefresh(actual.Replace("<Delay>PT60S</Delay>", "<Delay>PT120S</Delay>"), exe), "la de la 2.0.66 (dos minutos) se actualiza");
            Check(!AutoUpdate.NeedsRefresh(actual.Replace("<Delay>PT60S</Delay>", "<Delay>PT1M</Delay>"), exe), "PT1M es lo mismo que PT60S");
            Check(AutoUpdate.NeedsRefresh(actual.Replace(exe, @"D:\Otra\Actualizador.Aviso.exe"), exe), "otro ejecutable se actualiza");
            Check(!AutoUpdate.NeedsRefresh(actual.Replace("<Command>" + exe + "</Command>", "<Command>\"" + exe + "\"</Command>"), exe), "entre comillas es el mismo");
            Check(AutoUpdate.NeedsRefresh(actual.Replace("<Arguments>--automatica</Arguments>", "<Arguments>--programada</Arguments>"), exe), "otros argumentos se actualiza");
            Check(!AutoUpdate.NeedsRefresh("", exe) && !AutoUpdate.NeedsRefresh(null, exe), "sin tarea no hay nada que actualizar");
            var doc = new XmlDocument();
            doc.LoadXml(actual.Replace("encoding=\"UTF-16\"", ""));
            Check(doc.DocumentElement != null, "el XML sigue siendo válido");

            string raiz = Raiz();
            if (raiz == null) return;
            string main = Leer(raiz, "src/Actualizador.App/MainForm.cs");
            Check(main.Contains("RefreshAutoUpdateTask();") && main.Contains("AutoUpdate.RefreshIfOutdated();"), "la ventana la revisa al abrirse");
            string engine = Leer(raiz, "src/Actualizador.Engine/Updates/AutoUpdate.cs");
            int i = engine.IndexOf("public static void RefreshIfOutdated()", StringComparison.Ordinal);
            Check(i > 0 && engine.IndexOf("catch { return; }   // no está activada", i, StringComparison.Ordinal) > i, "nunca la activa si no estaba");
        }

        static void TestVersion2067()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.67") >= 0, "Actualizador 2.0.67 o posterior: " + AppInfo.Version);
        }
    }
}
