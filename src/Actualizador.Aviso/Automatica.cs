// 2.0.66: Actualizador.Aviso.exe --automatica, lo que abre la tarea «Actualización automática» al iniciar la sesión (ver AutoUpdate).
// Busca, instala solo lo elegido en Opciones (Windows, navegadores, Office), avisa qué hizo y, si quedan otros por actualizar, los
// recuerda junto al reloj cada tantos minutos hasta que se actualicen (con la ventana, la consola o solos) o se pida no recordar más.
// Nunca reinicia el equipo ni cierra programas abiertos; con la ventana de Actualizador abierta no instala nada solo.
// 2.0.67: avisa al empezar (antes corría en silencio y parecía que no arrancaba), con la ventana abierta espera a que se cierre (antes
// no hacía nada) y al terminar avisa siempre cómo quedó, también si está todo al día.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Net.NetworkInformation;
using System.Threading;
using System.Windows.Forms;
using Actualizador.Core;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.Aviso
{
    static partial class Program
    {
        static int RunAutomatic()
        {
            bool first;
            using (var mutex = new Mutex(true, AutoUpdate.MutexName, out first))
            {
                if (!first) { Log.Info("Actualización automática: ya hay otra en curso."); return 0; }
                var settings = AutoUpdateSettings.From(ReadOption);
                Log.Info("Actualización automática " + AppInfo.Version + " (" + (OsInfo.IsAdministrator() ? "como administrador" : "sin elevar") + "): " +
                         settings.Describe() + (settings.ReminderMinutes > 0 ? "; recordar cada " + settings.ReminderMinutes + " minutos" : "; sin recordatorios") + ".");
                // 2.0.78 (pedido del usuario, 27/12/2026): una búsqueda por día. Si hoy ya terminó una, no se busca de nuevo (volvía lenta la
                // computadora en cada inicio de Windows): se sigue recordando lo que quedó, si queda algo.
                var today = AutoUpdate.TodayResult(AutoUpdate.ViaAutomatic, DateTime.Now);
                if (today != null)
                {
                    var still = StillPendingNow(today.Pending, today.SearchedUtc);
                    Log.Info("Actualización automática: hoy ya se buscó a las " + today.SearchedLocal.ToString("HH:mm") + "; no se busca de nuevo (una vez por día). " +
                             (still.Count == 0 ? "No queda nada por actualizar." : "Quedan " + still.Count + " por actualizar."));
                    if (still.Count != today.Pending.Count) AutoUpdate.UpdatePending(AutoUpdate.ViaAutomatic, still);
                    if (still.Count == 0 || settings.ReminderMinutes <= 0) return 0;
                    today.Pending = still;
                }
                using (var run = new AutomaticRun(settings, today))
                {
                    Application.Run(run);
                    return run.ExitCode;
                }
            }
        }

        /// <summary>2.0.78: lo que sigue pendiente ahora (sin buscar): el registro de Windows y el historial.</summary>
        static List<PendingItem> StillPendingNow(List<PendingItem> items, DateTime sinceUtc)
        {
            try
            {
                string arch = OsInfo.Detect().NativeArchitecture;
                return AutoUpdate.StillPending(items, InventoryLoader.ReadProgramsNow(arch), UpdateHistory.Load(), sinceUtc);
            }
            catch (Exception ex) { Log.Warn("Actualización automática (lo pendiente): " + ex.Message); return items; }
        }

        /// <summary>Las opciones de búsqueda de la ventana (las mismas que la revisión programada).</summary>
        static UpdateOptions SearchOptions()
        {
            var options = new UpdateOptions();
            options.QueryVendors = ReadOption("consultarFabricantes") != "false";
            options.InstallWinget = ReadOption("instalarWinget") != "false";
            options.SourcesCatalogUrl = ReadOption("catalogoFuentes") ?? "";
            options.IncludePreReleases = ReadOption("ofrecerBetas") == "true";
            options.IncludeFirmware = ReadOption("incluirFirmware") == "true";
            // 2.0.73: también la de los paquetes de Python (2.0.72), que acá no se leía: con la opción apagada se revisaban igual.
            options.QueryPython = ReadOption("paquetesPython") != "false";
            options.OwnBuildsFolder = (ReadOption("carpetaPropia") ?? "").Trim();
            return options;
        }

        /// <summary>¿Está abierta la ventana de Actualizador en ESTA sesión? (2.0.67: la de otro usuario no cuenta: no se la esperaría nunca).</summary>
        static bool WindowOpen()
        {
            try
            {
                int session;
                using (var self = Process.GetCurrentProcess()) session = self.SessionId;
                bool open = false;
                foreach (var x in Process.GetProcessesByName(AppInfo.Name))
                {
                    try { if (x.SessionId == session) open = true; } catch { }
                    x.Dispose();
                }
                return open;
            }
            catch { return false; }
        }

        /// <summary>La búsqueda, la instalación y los recordatorios, con el ícono junto al reloj mientras dura.</summary>
        sealed class AutomaticRun : ApplicationContext
        {
            readonly AutoUpdateSettings settings;
            readonly NotifyIcon icon = new NotifyIcon();
            readonly ContextMenuStrip menu = new ContextMenuStrip();
            readonly System.Windows.Forms.Timer reminder = new System.Windows.Forms.Timer();
            readonly Control ui = new Control();
            DateTime startedUtc = DateTime.UtcNow;
            List<PendingItem> pending = new List<PendingItem>();
            readonly AutoUpdate.DayResult today;
            string nativeArch = "x64";
            volatile bool working = true;
            public int ExitCode;

            public AutomaticRun(AutoUpdateSettings settings, AutoUpdate.DayResult today)
            {
                this.settings = settings;
                this.today = today;
                ui.CreateControl();     // para volver al hilo de la interfaz desde la búsqueda
                try { icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { icon.Icon = SystemIcons.Information; }
                icon.Text = "Actualizador: buscando actualizaciones…";
                // 2.0.78: la ventana se abre sin buscar (muestra lo de hoy); se busca de nuevo sólo con «Buscar actualizaciones».
                menu.Items.Add("Abrir Actualizador", null, delegate { OpenActualizador(""); });
                menu.Items.Add("No recordar más hasta el próximo inicio", null, delegate { if (!working) Finish("no recordar más hasta el próximo inicio"); });
                menu.Items.Add("Desactivar la actualización automática", null, delegate
                {
                    if (MessageBox.Show("¿Dejar de actualizar solo al iniciar Windows?\n\nSe puede volver a activar en Actualizador › Opciones › Actualizaciones.",
                                        AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    string err = AutoUpdate.Unregister();
                    if (err != null) MessageBox.Show("No se pudo desactivar: " + err, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    else if (!working) Finish("se desactivó la actualización automática");
                });
                icon.ContextMenuStrip = menu;
                // 2.0.67: se puede abrir siempre (también tocando el aviso de que está buscando); con la ventana abierta, lo automático espera.
                EventHandler open = delegate { OpenActualizador(""); };
                icon.BalloonTipClicked += open;
                icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) open(s, e); };
                icon.Visible = true;
                reminder.Tick += delegate { Remind(); };
                if (today != null)
                {
                    // 2.0.78: hoy ya se buscó: sólo se recuerda lo que quedó (sin buscar ni instalar).
                    startedUtc = today.SearchedUtc;
                    working = false;
                    pending = today.Pending;
                    string at = today.SearchedLocal.ToString("HH:mm");
                    icon.Text = Fmt.Truncate(AutoUpdate.ReminderTitle(pending), 63);
                    Show(AutoUpdate.ReminderTitle(pending), "Se buscó hoy a las " + at + " (se busca una vez por día). " + AutoUpdate.ReminderText(pending));
                    reminder.Interval = settings.ReminderMinutes * 60000;
                    reminder.Start();
                    return;
                }
                var t = new Thread(Work);
                t.IsBackground = true;
                t.Name = "automatica";
                t.Priority = ThreadPriority.BelowNormal;
                t.Start();
            }

            /// <summary>Buscar e instalar (en segundo plano: el ícono sigue respondiendo).</summary>
            void Work()
            {
                List<UpdateCandidate> tried = new List<UpdateCandidate>();
                List<PendingItem> left = new List<PendingItem>();
                string error = null;
                try
                {
                    try { using (var self = Process.GetCurrentProcess()) self.PriorityClass = ProcessPriorityClass.BelowNormal; } catch { }
                    // 2.0.67: el aviso al empezar (que se vea que arrancó).
                    string title, text;
                    bool openAtStart = WindowOpen();
                    AutoUpdate.StartNotice(settings, openAtStart, out title, out text);
                    Notify(title, text);
                    AutoUpdate.MarkStarted(DateTime.UtcNow);     // 2.0.69: la revisión programada no repite la búsqueda
                    WaitForNetwork();
                    DateTime giveUp = DateTime.UtcNow + AutoUpdate.MaxWaitForWindow;
                    bool waitNoticeShown = openAtStart;
                    while (true)
                    {
                        // 2.0.67: con la ventana abierta se espera a que se cierre (antes se buscaba y no se hacía nada).
                        if (WindowOpen())
                        {
                            if (!waitNoticeShown) { AutoUpdate.StartNotice(settings, true, out title, out text); Notify(title, text); waitNoticeShown = true; }
                            Log.Info("Actualización automática: la ventana de Actualizador está abierta; se espera a que se cierre para buscar e instalar.");
                            SetText("Actualizador: espera a que cierres la ventana…");
                            while (WindowOpen() && DateTime.UtcNow < giveUp) Thread.Sleep(15000);
                            if (WindowOpen())
                            {
                                Log.Info("Actualización automática: la ventana siguió abierta " + Fmt.Duration(AutoUpdate.MaxWaitForWindow) + "; no se instala nada solo.");
                                error = "La ventana de Actualizador quedó abierta " + Fmt.Duration(AutoUpdate.MaxWaitForWindow) + ": no se instaló nada solo.";
                                break;
                            }
                            Log.Info("Actualización automática: se cerró la ventana; ahora se busca.");
                        }
                        SetText("Actualizador: buscando actualizaciones…");
                        var ctx = UpdateContext.Create(SearchOptions());
                        nativeArch = ctx.Os.NativeArchitecture;
                        var report = UpdateSession.Create(ctx);
                        var manager = new UpdateManager();
                        manager.Via = "automatica";
                        manager.Interactive = false;
                        manager.CloseRunning = false;       // nunca se cierra un programa abierto
                        manager.RepeatUntilDone = false;    // las vueltas siguientes podrían traer otros programas: sólo lo elegido
                        manager.Scan(ctx, report);
                        List<UpdateCandidate> all;
                        lock (report.Updates) all = new List<UpdateCandidate>(report.Updates);
                        var chosen = AutoUpdate.SelectAutomatic(all, settings);
                        if (!ctx.IsAdmin) chosen.RemoveAll(delegate(UpdateCandidate c) { return c.Kind == UpdateKind.WindowsUpdate; });
                        if (chosen.Count > 0 && WindowOpen() && DateTime.UtcNow < giveUp)
                        {
                            // Se abrió mientras buscaba: lo que muestra la ventana puede cambiar; se espera y se busca de nuevo.
                            Log.Info("Actualización automática: se abrió la ventana mientras buscaba (" + chosen.Count + " para instalar); se espera a que se cierre.");
                            continue;
                        }
                        if (chosen.Count > 0 && !WindowOpen())
                        {
                            var names = new List<string>();
                            foreach (var c in chosen) names.Add(c.Name);
                            Log.Info("Actualización automática: se instala " + string.Join(", ", names.ToArray()));
                            SetText("Actualizador: actualizando " + settings.Describe() + "…");
                            // 2.0.68: Office «Hacer clic y ejecutar» al final: con Word u Outlook abiertos espera a que se cierren (hasta 45
                            // minutos) y Windows Update, que se instala último, quedaba esperando.
                            var first = chosen.FindAll(delegate(UpdateCandidate c) { return !AutoUpdate.IsOfficeProgram(c); });
                            var office = chosen.FindAll(AutoUpdate.IsOfficeProgram);
                            if (first.Count > 0) tried = manager.InstallUntilDone(ctx, report, first, true, delegate(UpdateCandidate c) { }, null);
                            if (office.Count > 0)
                            {
                                SetText("Actualizador: actualizando Office…");
                                tried.AddRange(manager.InstallUntilDone(ctx, report, office, first.Count == 0, delegate(UpdateCandidate c) { }, null));
                            }
                            Log.Info("Actualización automática: " + InstallTally.Of(tried).Text());
                        }
                        lock (report.Updates) all = new List<UpdateCandidate>(report.Updates);
                        left = AutoUpdate.Remaining(all);
                        break;
                    }
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    Log.Error("Actualización automática", ex);
                }
                try { ui.BeginInvoke(new MethodInvoker(delegate { Done(tried, left, error); })); }
                catch (Exception ex) { Log.Warn("Actualización automática: " + ex.Message); }
            }

            /// <summary>El aviso junto al reloj desde la búsqueda (en el hilo de la interfaz).</summary>
            void Notify(string title, string text)
            {
                try { ui.BeginInvoke(new MethodInvoker(delegate { Show(title, text); })); } catch (Exception ex) { Log.Warn("Aviso: " + ex.Message); }
            }

            static void WaitForNetwork()
            {
                for (int i = 0; i < 18 && !NetworkUp(); i++) Thread.Sleep(10000);      // hasta 3 minutos
            }

            static bool NetworkUp()
            {
                try { return NetworkInterface.GetIsNetworkAvailable(); } catch { return true; }
            }

            void SetText(string text)
            {
                try { ui.BeginInvoke(new MethodInvoker(delegate { icon.Text = Fmt.Truncate(text, 63); })); } catch { }
            }

            void Done(List<UpdateCandidate> tried, List<PendingItem> left, string error)
            {
                working = false;
                pending = left ?? new List<PendingItem>();
                // 2.0.78: el resultado de hoy (los próximos inicios de Windows del día no vuelven a buscar; la ventana lo muestra).
                if (error == null)
                {
                    int ok = 0;
                    if (tried != null) foreach (var c in tried) if (c.Status == UpdateStatus.Instalada || c.Status == UpdateStatus.RequiereReinicio) ok++;
                    AutoUpdate.SaveResult(AutoUpdate.ViaAutomatic, DateTime.UtcNow, ok, pending);
                }
                string title, text;
                AutoUpdate.Summary(tried, pending, settings.Describe(), out title, out text);
                if (error != null) { title = "Actualizador no pudo terminar la actualización automática"; text = error; ExitCode = 1; }
                bool remind = pending.Count > 0 && settings.ReminderMinutes > 0;
                // 2.0.67: siempre se avisa cómo quedó (también «todo al día»): antes, sin nada para hacer, terminaba sin decir nada.
                Show(title, text);
                if (!remind) { CloseLater(60000); return; }
                icon.Text = Fmt.Truncate(AutoUpdate.ReminderTitle(pending), 63);
                reminder.Interval = settings.ReminderMinutes * 60000;
                reminder.Start();
            }

            /// <summary>Cada tantos minutos: lo que sigue pendiente (sin buscar de nuevo) y, si hay algo, el aviso.</summary>
            void Remind()
            {
                try
                {
                    if (WindowOpen()) { Log.Info("Recordatorio: la ventana de Actualizador está abierta; no se avisa."); return; }
                    var programs = InventoryLoader.ReadProgramsNow(nativeArch);
                    var history = UpdateHistory.Load();
                    int before = pending.Count;
                    pending = AutoUpdate.StillPending(pending, programs, history, startedUtc);
                    if (pending.Count != before) AutoUpdate.UpdatePending(AutoUpdate.ViaAutomatic, pending);
                    if (pending.Count == 0) { Finish("ya no queda nada por actualizar"); return; }
                    icon.Text = Fmt.Truncate(AutoUpdate.ReminderTitle(pending), 63);
                    Show(AutoUpdate.ReminderTitle(pending), AutoUpdate.ReminderText(pending));
                }
                catch (Exception ex) { Log.Warn("Recordatorio: " + ex.Message); }
            }

            void Show(string title, string text)
            {
                icon.ShowBalloonTip(30000, Fmt.Truncate(title, 63), Fmt.Truncate(text, 250), ToolTipIcon.Info);
                Log.Info("Aviso: " + title + " — " + text);
            }

            void CloseLater(int ms)
            {
                var t = new System.Windows.Forms.Timer();
                t.Interval = Math.Max(1, ms);
                t.Tick += delegate { t.Stop(); t.Dispose(); Finish(null); };
                t.Start();
            }

            void Finish(string why)
            {
                if (why != null) Log.Info("Actualización automática: termina (" + why + ").");
                reminder.Stop();
                icon.Visible = false;
                ExitThread();
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing)
                {
                    reminder.Dispose();
                    icon.Visible = false;
                    icon.Dispose();
                    menu.Dispose();
                    ui.Dispose();
                }
                base.Dispose(disposing);
            }
        }
    }
}
