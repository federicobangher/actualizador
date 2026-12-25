// 2.0.66: Actualizador.Aviso.exe --automatica, lo que abre la tarea «Actualización automática» al iniciar la sesión (ver AutoUpdate).
// Busca, instala solo lo elegido en Opciones (Windows, navegadores, 7-Zip), avisa qué hizo y, si quedan otros por actualizar, los
// recuerda junto al reloj cada tantos minutos hasta que se actualicen (con la ventana, la consola o solos) o se pida no recordar más.
// Nunca reinicia el equipo ni cierra programas abiertos; con la ventana de Actualizador abierta no instala nada solo.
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
            using (var mutex = new Mutex(true, "Local\\Actualizador.Automatica", out first))
            {
                if (!first) { Log.Info("Actualización automática: ya hay otra en curso."); return 0; }
                var settings = AutoUpdateSettings.From(ReadOption);
                Log.Info("Actualización automática " + AppInfo.Version + " (" + (OsInfo.IsAdministrator() ? "como administrador" : "sin elevar") + "): " +
                         settings.Describe() + (settings.ReminderMinutes > 0 ? "; recordar cada " + settings.ReminderMinutes + " minutos" : "; sin recordatorios") + ".");
                using (var run = new AutomaticRun(settings))
                {
                    Application.Run(run);
                    return run.ExitCode;
                }
            }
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
            options.OwnBuildsFolder = (ReadOption("carpetaPropia") ?? "").Trim();
            return options;
        }

        static bool WindowOpen()
        {
            try
            {
                var p = Process.GetProcessesByName(AppInfo.Name);
                foreach (var x in p) x.Dispose();
                return p.Length > 0;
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
            readonly DateTime startedUtc = DateTime.UtcNow;
            List<PendingItem> pending = new List<PendingItem>();
            string nativeArch = "x64";
            volatile bool working = true;
            public int ExitCode;

            public AutomaticRun(AutoUpdateSettings settings)
            {
                this.settings = settings;
                ui.CreateControl();     // para volver al hilo de la interfaz desde la búsqueda
                try { icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { icon.Icon = SystemIcons.Information; }
                icon.Text = "Actualizador: buscando actualizaciones…";
                menu.Items.Add("Abrir Actualizador", null, delegate { OpenActualizador("--actualizaciones"); });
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
                EventHandler open = delegate { if (!working) OpenActualizador("--actualizaciones"); };
                icon.BalloonTipClicked += open;
                icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) open(s, e); };
                icon.Visible = true;
                reminder.Tick += delegate { Remind(); };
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
                    WaitForNetwork();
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
                    if (chosen.Count > 0 && WindowOpen())
                    {
                        Log.Info("Actualización automática: la ventana de Actualizador está abierta; no se instala nada solo (" + chosen.Count + " para instalar).");
                        chosen.Clear();
                    }
                    if (chosen.Count > 0)
                    {
                        var names = new List<string>();
                        foreach (var c in chosen) names.Add(c.Name);
                        Log.Info("Actualización automática: se instala " + string.Join(", ", names.ToArray()));
                        SetText("Actualizador: actualizando " + settings.Describe() + "…");
                        tried = manager.InstallUntilDone(ctx, report, chosen, true, delegate(UpdateCandidate c) { }, null);
                        Log.Info("Actualización automática: " + InstallTally.Of(tried).Text());
                    }
                    lock (report.Updates) all = new List<UpdateCandidate>(report.Updates);
                    left = AutoUpdate.Remaining(all);
                }
                catch (Exception ex)
                {
                    error = ex.Message;
                    Log.Error("Actualización automática", ex);
                }
                try { ui.BeginInvoke(new MethodInvoker(delegate { Done(tried, left, error); })); }
                catch (Exception ex) { Log.Warn("Actualización automática: " + ex.Message); }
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
                string title, text;
                AutoUpdate.Summary(tried, pending, settings.Describe(), out title, out text);
                if (error != null) { title = "Actualizador no pudo terminar la actualización automática"; text = error; ExitCode = 1; }
                bool something = (tried != null && tried.Count > 0) || error != null;
                bool remind = pending.Count > 0 && settings.ReminderMinutes > 0;
                if (something || (remind && !WindowOpen())) Show(title, text);
                if (!remind) { CloseLater(something ? 60000 : 1000); return; }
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
                    pending = AutoUpdate.StillPending(pending, programs, history, startedUtc);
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
