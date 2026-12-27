// Actualizador.Aviso.exe: lo ejecuta la revisión programada. Busca actualizaciones SIN instalar nada y,
// si hay, avisa junto al reloj. Al tocar el aviso abre Actualizador en «Actualizaciones».
//
// Es un ejecutable aparte, sin pedir elevación (asInvoker): el Programador de tareas no puede abrir un programa que
// pide elevación (Actualizador.exe lo hace con los administradores) desde una tarea sin privilegios, y la consola
// (Actualizador.Cli.exe) abriría una ventana negra cada vez. Respeta la política de la empresa igual que la ventana.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.Aviso
{
    static partial class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            AppInfo.HardenProcess();
            Log.Init(AppInfo.LogDirectory, "aviso");
            if (ProcessRunner.RemovedAtStartup != null) { if (ProcessRunner.RemovedAtStartupIsRoutine) Log.Info(ProcessRunner.RemovedAtStartup); else Log.Warn(ProcessRunner.RemovedAtStartup); }
            TextEncodings.EnsureRegistered();   // páginas de códigos de Windows (850, 1252…) en .NET 8
            // 2.0.65 (auditoría): un error en el aviso (el menú, el globo) queda en el registro en vez del cuadro de error de .NET.
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e) { Log.Error("Aviso: excepción no controlada", e.ExceptionObject as Exception); };
            try
            {
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Log.Error("Aviso (interfaz)", e.Exception); };
#if NET5_0_OR_GREATER
                // Nítida en cada monitor aunque tengan escalas distintas (PerMonitorV2, .NET 8).
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
#endif
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var list = new List<string>(args);
                if (list.Contains(ScheduledReview.Argument)) return RunScheduled();
                if (list.Contains(AutoUpdate.Argument)) return RunAutomatic();
                if (list.Contains("--probar-aviso")) { ShowNotice(Sample(), null, TimeSpan.FromMinutes(2)); return 0; }
                MessageBox.Show(AppInfo.Name + " " + AppInfo.Version + "\n\nEste programa lo usa la revisión programada de actualizaciones: busca actualizaciones sin instalar nada y, si hay, avisa junto al reloj.\n\n" +
                    "Se activa y se configura en Actualizador › Opciones › Actualizaciones.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Aviso", ex);
                return 2;
            }
        }

        static int RunScheduled()
        {
            bool first;
            using (var mutex = new Mutex(true, "Local\\Actualizador.Aviso", out first))
            {
                if (!first) { Log.Info("Revisión programada: ya hay otra en curso."); return 0; }
                Log.Info("Revisión programada " + AppInfo.Version + " (" + (OsInfo.IsAdministrator() ? "como administrador" : "sin elevar") + ").");
                // 2.0.69: si la actualización automática ya buscó al iniciar la sesión, no se repite (eran dos íconos y dos avisos).
                string skip = AutoUpdate.ReviewSkipReason(AutoUpdate.LastStartUtc(), DateTime.UtcNow) ?? AutoUpdate.ReviewSkipToday(DateTime.Now);
                if (skip != null) { Log.Info("Revisión programada: no se repite la búsqueda: " + skip + "."); return 0; }
                // 2.0.60: con la fuente de siempre si no se configuró otra (como la ventana desde la 2.0.32). Antes, sin nada configurado, la
                // revisión programada nunca avisaba que había una versión nueva de Actualizador.
                string source = SelfUpdate.EffectiveSource(ReadOption("fuenteVersiones"));
                // 2.0.73: las mismas opciones que la actualización automática (antes, dos copias; a ninguna se le sumó la de Python).
                var options = SearchOptions();
                var ctx = UpdateContext.Create(options);
                var report = UpdateSession.Create(ctx);
                var outcome = new ReviewOutcome();
                var watch = Stopwatch.StartNew();
                try
                {
                    var manager = new UpdateManager();
                    manager.Via = "programada";
                    manager.Scan(ctx, report);
                    outcome = ReviewOutcome.From(report.Updates, DateTime.Now);
                    // 2.0.78: el resultado de hoy, para que la ventana lo muestre al abrirla (sin buscar de nuevo).
                    List<UpdateCandidate> all;
                    lock (report.Updates) all = new List<UpdateCandidate>(report.Updates);
                    AutoUpdate.SaveResult(AutoUpdate.ViaScheduled, DateTime.UtcNow, 0, AutoUpdate.Remaining(all));
                }
                catch (Exception ex)
                {
                    outcome.When = DateTime.Now;
                    outcome.Error = ex.Message;
                    Log.Error("Revisión programada", ex);
                }
                Log.Info("Revisión programada terminada en " + Fmt.Duration(watch.Elapsed) + ": " + Fmt.Plural(outcome.Total, "disponible", "disponibles") +
                         (outcome.Ignored > 0 ? ", " + Fmt.Plural(outcome.Ignored, "ignorada", "ignoradas") : "") + ".");

                string lastSig; DateTime? lastNotified, lastRun; int lastTotal;
                ReviewOutcome.ReadLast(ReviewOutcome.StatePath, out lastSig, out lastNotified, out lastRun, out lastTotal);
                bool notify = ReviewOutcome.ShouldNotify(outcome, lastSig, lastNotified);
                // 2.0.69: si mientras buscaba empezó la actualización automática, avisa ella: no quedan dos íconos.
                bool autoStarted = AutoUpdate.ReviewSkipReason(AutoUpdate.LastStartUtc(), DateTime.UtcNow) != null;
                if (autoStarted) { notify = false; Log.Info("Revisión programada: no avisa: mientras buscaba empezó la actualización automática, que avisa ella."); }
                outcome.Save(ReviewOutcome.StatePath, notify, lastSig, lastNotified);

                SelfUpdate.Result version = null;
                if (!autoStarted)
                {
                    try { version = SelfUpdate.CheckIfDue(source, AppInfo.Version); }
                    catch (Exception ex) { Log.Warn("Versión nueva: " + ex.Message); }
                }
                string versionText = SelfUpdate.Message(version);

                if (notify || versionText != null) ShowNotice(notify ? outcome : null, versionText, TimeSpan.FromHours(4));
                else Log.Info(outcome.Total == 0 ? "Nada para avisar: todo al día." : "Nada nuevo para avisar (ya se avisó lo mismo el " + Fmt.Date(lastNotified ?? DateTime.MinValue) + ").");
                return outcome.Error == null ? 0 : 1;
            }
        }

        /// <summary>Lee un valor de las opciones de la interfaz (%LOCALAPPDATA%\Actualizador\opciones.json).</summary>
        static string ReadOption(string key)
        {
            try
            {
                string f = Path.Combine(AppInfo.DataDirectory, "opciones.json");
                bool trusted;
                string text = Actualizador.Core.Security.SettingsSeal.ReadText(f, out trusted);
                if (text == null) return null;
                // 2.0.60 (auditoría): si esta revisión corriera elevada, lo que amplía la confianza sólo vale sellado (ver SettingsSeal).
                if (!trusted && (key == "fuenteVersiones" || key == "catalogoFuentes")) return null;
                return Json.Str(Json.Parse(text), key);
            }
            catch (Exception ex) { Log.Warn("Opciones: " + ex.Message); return null; }
        }

        static ReviewOutcome Sample()
        {
            var o = new ReviewOutcome();
            o.When = DateTime.Now; o.Programs = 2; o.Drivers = 1;
            o.Names.Add("7-Zip 25.01"); o.Names.Add("Google Chrome 130.0"); o.Names.Add("Intel(R) Wi-Fi 6 AX201");
            return o;
        }

        /// <summary>
        /// Ícono junto al reloj con un aviso (en Windows 10 y 11 se ve como una notificación). Queda el ícono hasta
        /// que se toca, se cierra desde su menú o pasa <paramref name="keep"/>: así se puede volver a él más tarde.
        /// </summary>
        static void ShowNotice(ReviewOutcome outcome, string versionText, TimeSpan keep)
        {
            using (var icon = new NotifyIcon())
            using (var menu = new ContextMenuStrip())
            using (var timer = new System.Windows.Forms.Timer())
            {
                try { icon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { icon.Icon = SystemIcons.Information; }
                string title = outcome != null ? outcome.Title : "Actualizador: versión nueva";
                string text = outcome != null ? outcome.Text + (versionText != null ? " También hay una versión nueva de Actualizador." : "") : versionText;
                icon.Text = Fmt.Truncate(title, 63);
                bool opened = false;
                EventHandler open = delegate
                {
                    if (opened) return;
                    opened = true;
                    // 2.0.78: sin buscar de nuevo: la ventana muestra lo que encontró esta revisión (se busca con «Buscar actualizaciones»).
                    OpenActualizador("");
                    Application.ExitThread();
                };
                menu.Items.Add("Revisar en Actualizador", null, open);
                if (versionText != null) menu.Items.Add("Versión nueva de Actualizador…", null, delegate { MessageBox.Show(versionText, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information); });
                menu.Items.Add("Desactivar la revisión programada", null, delegate
                {
                    if (MessageBox.Show("¿Dejar de buscar actualizaciones automáticamente?\n\nSe puede volver a activar en Actualizador › Opciones › Actualizaciones.", AppInfo.Name,
                                        MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
                    string err = ScheduledReview.Unregister();
                    if (err != null) MessageBox.Show("No se pudo desactivar: " + err, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Application.ExitThread();
                });
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add("Cerrar este aviso", null, delegate { Application.ExitThread(); });
                icon.ContextMenuStrip = menu;
                icon.BalloonTipClicked += open;
                icon.MouseClick += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) open(s, e); };
                icon.Visible = true;
                icon.ShowBalloonTip(30000, title, Fmt.Truncate(text, 250), ToolTipIcon.Info);
                Log.Info("Aviso: " + title + " — " + text);
                timer.Interval = (int)Math.Min(int.MaxValue, keep.TotalMilliseconds);
                timer.Tick += delegate { Application.ExitThread(); };
                timer.Start();
                Application.Run();
                icon.Visible = false;
            }
        }

        /// <summary>Abre Actualizador.exe de la misma carpeta (con los administradores, Windows pide confirmar la elevación).</summary>
        static void OpenActualizador(string args)
        {
            string exe = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Actualizador.exe");
            try
            {
                if (!File.Exists(exe)) { MessageBox.Show("No se encuentra " + exe + ".", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning); return; }
                var psi = new ProcessStartInfo(exe, args);
                psi.UseShellExecute = true;
                psi.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
                using (Process.Start(psi)) { }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1223) Log.Warn("No se pudo abrir Actualizador: " + ex.Message);   // 1223: canceló el aviso de UAC
            }
            catch (Exception ex) { Log.Warn("No se pudo abrir Actualizador: " + ex.Message); }
        }
    }
}
