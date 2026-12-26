// Pruebas de la 2.0.69 (usuario, 26/12/2026): «inicié Windows y está ejecutado 2 veces». La revisión programada diaria de las 7:00,
// perdida con el equipo apagado, corrió al iniciar la sesión dos minutos después de la actualización automática: dos íconos junto al
// reloj y dos avisos de lo mismo; al tocar los dos se abrieron dos ventanas de Actualizador.
using System;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Tests
{
    public static partial class Program
    {
        static void TestNoSeRepiteLaRevision2069()
        {
            var ahora = new DateTime(2026, 12, 26, 12, 56, 48, DateTimeKind.Utc);
            Check(AutoUpdate.ReviewSkipReason(null, ahora) == null, "sin actualización automática, la revisión sigue");
            string r = AutoUpdate.ReviewSkipReason(ahora.AddMinutes(-2), ahora);
            Check(r != null && r.Contains("hace 2 minutos"), "empezó hace 2 minutos (lo del usuario): se saltea: " + r);
            r = AutoUpdate.ReviewSkipReason(ahora.AddSeconds(-20), ahora);
            Check(r != null && r.Contains("recién"), "recién empezó (todavía busca): se saltea: " + r);
            Check(AutoUpdate.ReviewSkipReason(ahora.AddHours(-11), ahora) != null, "hace 11 horas: se saltea");
            Check(AutoUpdate.ReviewSkipReason(ahora.AddHours(-13), ahora) == null, "hace más de 12 horas (equipo prendido varios días): la revisión sigue");
            Check(AutoUpdate.ReviewSkipReason(ahora.AddDays(2), ahora) == null, "un inicio en el futuro (reloj cambiado) no la frena");

            var leido = AutoUpdate.ParseMark("{\"inicio\": \"2026-12-26T12:54:33.5310000Z\"}\r\n");
            Check(leido.HasValue && leido.Value == new DateTime(2026, 12, 26, 12, 54, 33, 531, DateTimeKind.Utc) && leido.Value.Kind == DateTimeKind.Utc, "se lee la hora de inicio: " + leido);
            Check(AutoUpdate.ParseMark("") == null && AutoUpdate.ParseMark("{\"inicio\": \"cualquier cosa\"}") == null && AutoUpdate.ParseMark(null) == null, "un archivo roto no la frena");

            string raiz = Raiz();
            if (raiz == null) return;
            string aviso = Leer(raiz, "src/Actualizador.Aviso/Program.cs");
            int i = aviso.IndexOf("static int RunScheduled()", StringComparison.Ordinal);
            int salto = aviso.IndexOf("if (skip != null) { Log.Info(\"Revisión programada: no se repite la búsqueda: \" + skip + \".\"); return 0; }", i, StringComparison.Ordinal);
            int busca = aviso.IndexOf("manager.Scan(ctx, report);", i, StringComparison.Ordinal);
            Check(i > 0 && salto > i && busca > salto, "se saltea antes de buscar");
            int calla = aviso.IndexOf("if (autoStarted) { notify = false;", i, StringComparison.Ordinal);
            int guarda = aviso.IndexOf("outcome.Save(ReviewOutcome.StatePath, notify, lastSig, lastNotified);", i, StringComparison.Ordinal);
            Check(calla > busca && guarda > calla, "si la automática empezó mientras buscaba, no avisa (y no anota que avisó)");
            string auto = Leer(raiz, "src/Actualizador.Aviso/Automatica.cs");
            int marca = auto.IndexOf("AutoUpdate.MarkStarted(DateTime.UtcNow);", StringComparison.Ordinal);
            Check(marca > 0 && auto.IndexOf("WaitForNetwork();", marca, StringComparison.Ordinal) > marca, "la automática anota que empezó apenas arranca");
            string engine = Leer(raiz, "src/Actualizador.Engine/Updates/AutoUpdate.cs");
            Check(engine.Contains("ClearMark();    // 2.0.69"), "al desactivarla, la revisión vuelve a correr");
        }

        static void TestUnaSolaVentana2069()
        {
            string raiz = Raiz();
            if (raiz == null) return;
            string app = Leer(raiz, "src/Actualizador.App/Program.cs");
            int chequeo = app.IndexOf("IntPtr other = OtherWindow();", StringComparison.Ordinal);
            int sesion = app.IndexOf("PreviousSessions = SessionWatch.Begin(", StringComparison.Ordinal);
            int ventana = app.IndexOf("Application.Run(new MainForm(", StringComparison.Ordinal);
            Check(chequeo > 0 && sesion > chequeo && ventana > chequeo, "antes de abrir la ventana se fija si ya hay otra");
            Check(app.Contains("BringToFront(other);") && app.Contains("return 0;"), "la trae al frente y no abre otra");
            Check(app.Contains("if (p.Id == me || p.SessionId != session) continue;"), "sólo cuenta otra ventana de esta sesión (no la de otro usuario)");
            Check(app.Contains("if (Array.IndexOf(args, ReopenedArgument) < 0)") && app.Contains("arguments + \" \" + ReopenedArgument"),
                  "al reabrirse como administrador no se frena por la que se está cerrando");
        }

        static void TestVersion2069()
        {
            Check(VersionUtil.Compare(AppInfo.Version, "2.0.69") >= 0, "Actualizador 2.0.69 o posterior: " + AppInfo.Version);
        }
    }
}
