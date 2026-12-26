using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Updates;

namespace Actualizador.App
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // 2.0.39: «Actualizador.exe --comprobar-arranque informe.txt» (lo usa EmpaquetarPortable.ps1 antes de entregar la portable).
            if (args != null && args.Length == 2 && args[0] == "--comprobar-arranque") return CheckStartup(args[1]);
            AppInfo.HardenProcess();
            Log.Init(AppInfo.LogDirectory, "gui");
            if (ProcessRunner.RemovedAtStartup != null)
            {
                if (ProcessRunner.RemovedAtStartupIsRoutine) Log.Info(ProcessRunner.RemovedAtStartup);
                else Log.Warn(ProcessRunner.RemovedAtStartup);
            }
            TextEncodings.EnsureRegistered();   // páginas de códigos de Windows (850, 1252…) en .NET 8
            AppDomain.CurrentDomain.UnhandledException += delegate(object s, UnhandledExceptionEventArgs e)
            {
                var ex = e.ExceptionObject as Exception;
                SessionWatch.NoteCrash(ex);     // 2.0.64: queda en la marca de la sesión, para contarlo al volver a abrir
                Log.Error("Excepción no controlada" + (e.IsTerminating ? " (el programa se cierra)" : ""), ex);
                ShowFatal("Actualizador se cerró por un error inesperado.", ex);
            };
            // 2.0.64: un cierre que no pasa por la ventana (Environment.Exit, fin del proceso desde otro lado con aviso) queda anotado.
            AppDomain.CurrentDomain.ProcessExit += delegate
            {
                if (SessionWatch.Active) Log.Warn("El proceso de Actualizador termina sin que se haya cerrado la ventana.");
            };
            try
            {
#if NET5_0_OR_GREATER
                // Nítida en cada monitor aunque tengan escalas distintas (PerMonitorV2, .NET 8).
                Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
#endif
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
                Application.ThreadException += delegate(object s, System.Threading.ThreadExceptionEventArgs e) { ShowError(e.Exception); };
                Log.Info(AppInfo.Title + " " + AppInfo.Version + " iniciado en " + Environment.OSVersion + ", .NET " + Environment.Version +
                    ", proceso de " + (Environment.Is64BitProcess ? 64 : 32) + " bits. Argumentos: " + string.Join(" ", args));
                // 2.0.69: una sola ventana por sesión. Pedido del usuario (26/12/2026): tocó los dos íconos junto al reloj y se abrieron dos
                // ventanas. Si ya hay una, se la trae al frente y esta no se abre (salvo al reabrirse como administrador: la otra se está cerrando).
                if (Array.IndexOf(args, ReopenedArgument) < 0)
                {
                    IntPtr other = OtherWindow();
                    if (other != IntPtr.Zero)
                    {
                        Log.Info("Ya hay una ventana de Actualizador abierta en esta sesión: se la trae al frente y no se abre otra.");
                        BringToFront(other);
                        return 0;
                    }
                }
                if (AppInfo.IsPortable)
                    Log.Info("Versión portable en " + AppInfo.ProgramDirectory + ". Datos: " + AppInfo.DataDirectory + "; de este equipo: " + AppInfo.MachineDataDirectory + ".");
                if (AppInfo.PortableNote != null) Log.Warn(AppInfo.PortableNote);
                // 2.0.60 (auditoría): que quede a la vista en los registros y en el diagnóstico si la firma propia de las versiones está apagada.
                if (!VersionSignature.Required)
                    Log.Warn("Firma propia de las versiones: este programa no trae claves (res\\claves-de-firma.txt está vacío). Las versiones nuevas de " +
                             "Actualizador se instalan solas verificando sólo el SHA-256 publicado en GitHub. Para protegerlas de una cuenta de GitHub " +
                             "comprometida, ejecutá Firmar.cmd una vez en la PC donde se publica.");
                if (AppInfo.IsPortable)
                {
                    // 2.0.39: lo que trajeron versiones anteriores y esta ya no usa (la consola, las bibliotecas de WPF): la actualización
                    // sola copia encima sin borrar, así que se quita acá. Sólo esos nombres, y sólo si su SHA256SUMS.txt no los lista.
                    try
                    {
                        var removed = PortableLayout.RemoveObsolete(AppInfo.ProgramDirectory);
                        if (removed.Count > 0) Log.Info("Portable: se borraron archivos que esta versión ya no usa: " + string.Join(", ", removed.ToArray()) + ".");
                    }
                    catch (Exception ex) { Log.Info("Portable: no se pudieron borrar archivos viejos: " + ex.Message); }
                }
                // 2.0.64: la marca de esta sesión, y las anteriores que terminaron sin cerrarse (se revisan con la ventana ya abierta).
                PreviousSessions = SessionWatch.Begin(AppInfo.MachineDataDirectory, AppInfo.Version, ThisProcessId(), ThisProcessStartUtc(), ProcessStartUtc);
                Application.Run(new MainForm(GuiSettings.Load(), args));
                SessionWatch.End();
                Log.Info("Actualizador cerrado" + (MainForm.CloseNote != null ? " (" + MainForm.CloseNote + ")" : "") + ".");
                return 0;
            }
            catch (Exception ex)
            {
                Log.Error("Error al iniciar la interfaz", ex);
                ShowFatal("Actualizador no pudo iniciar.", ex);
                return 1;
            }
        }

        /// <summary>2.0.64: las sesiones anteriores que terminaron sin cerrarse (las revisa la ventana al abrir).</summary>
        public static List<SessionWatch.Ended> PreviousSessions = new List<SessionWatch.Ended>();

        static int ThisProcessId()
        {
            using (var p = Process.GetCurrentProcess()) return p.Id;
        }

        static DateTime ThisProcessStartUtc()
        {
            try { using (var p = Process.GetCurrentProcess()) return p.StartTime.ToUniversalTime(); }
            catch { return DateTime.UtcNow; }
        }

        /// <summary>¿Sigue abierto ese proceso de Actualizador? null si no; su hora de inicio (UTC), o MinValue si no se puede saber.</summary>
        static DateTime? ProcessStartUtc(int pid)
        {
            try
            {
                using (var p = Process.GetProcessById(pid))
                {
                    if (!p.ProcessName.Equals(AppInfo.Name, StringComparison.OrdinalIgnoreCase)) return null;
                    try { return p.StartTime.ToUniversalTime(); }
                    catch { return DateTime.MinValue; }
                }
            }
            catch { return null; }      // ya no existe
        }

        /// <summary>
        /// 2.0.39: prueba de arranque de la portable recién armada, sin mostrar nada: carga .NET y WinForms (sin las bibliotecas de WPF que
        /// ya no lleva), crea una ventana sin mostrarla y escribe en <paramref name="report"/> la versión y dónde guarda los datos. 0 si anduvo.
        /// </summary>
        static int CheckStartup(string report)
        {
            if (string.IsNullOrEmpty(report) || !report.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) return 2;
            try
            {
                Application.EnableVisualStyles();
                using (var f = new Form())
                {
                    IntPtr h = f.Handle;
                    if (h == IntPtr.Zero) throw new InvalidOperationException("no se pudo crear la ventana");
                }
                File.WriteAllText(report, AppInfo.Name + " " + AppInfo.Version + (AppInfo.IsPortable ? " (portable)" : "") + "\r\n" +
                                          "Datos: " + AppInfo.DataDirectory + "\r\n", new UTF8Encoding(false));
                return 0;
            }
            catch (Exception ex)
            {
                try { File.WriteAllText(report, "ERROR: " + ex, new UTF8Encoding(false)); } catch { }
                return 3;
            }
        }

        /// <summary>Último recurso: que el error se vea en vez de cerrar en silencio.</summary>
        static void ShowFatal(string title, Exception ex)
        {
            try
            {
                MessageBox.Show(title + "\n\n" + (ex == null ? "Error desconocido." : ex.GetType().Name + ": " + ex.Message) +
                    "\n\nDetalle técnico en:\n" + (Log.FilePath ?? AppInfo.LogDirectory),
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            catch { }
        }

        public static void ShowError(Exception ex)
        {
            Log.Error("Error en la interfaz", ex);
            // 2.0.65 (auditoría): un solo aviso a la vez, y el mismo error repetido no se vuelve a mostrar durante un minuto. Un error que se
            // repite en algo que se ejecuta seguido (el temporizador de la ventana cada 250 ms, el dibujo de la lista) abría un aviso dentro
            // de otro (cada MessageBox sigue procesando el temporizador) hasta agotar la pila: el programa se cerraba de golpe, sin registro.
            if (Interlocked.Exchange(ref showingError, 1) == 1) return;
            try
            {
                string key = ex.GetType().FullName + ": " + ex.Message;
                if (key == lastErrorShown && DateTime.UtcNow - lastErrorShownAt < TimeSpan.FromMinutes(1)) return;
                lastErrorShown = key;
                lastErrorShownAt = DateTime.UtcNow;
                MessageBox.Show("Ocurrió un error inesperado:\n\n" + ex.Message + (Log.FilePath != null ? "\n\nDetalle en: " + Log.FilePath : ""),
                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally { Interlocked.Exchange(ref showingError, 0); }
        }

        static int showingError;
        static string lastErrorShown;
        static DateTime lastErrorShownAt;

        /// <summary>2.0.69: lo agrega la ventana al reabrirse como administrador (la anterior todavía está cerrándose).</summary>
        public const string ReopenedArgument = "--reabierta";

        /// <summary>2.0.69: la ventana principal de otra copia de Actualizador en esta sesión de Windows; IntPtr.Zero si no hay.</summary>
        static IntPtr OtherWindow()
        {
            try
            {
                int me, session;
                using (var self = Process.GetCurrentProcess()) { me = self.Id; session = self.SessionId; }
                foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Application.ExecutablePath)))
                {
                    using (p)
                    {
                        try
                        {
                            if (p.Id == me || p.SessionId != session) continue;
                            IntPtr h = p.MainWindowHandle;
                            if (h != IntPtr.Zero) return h;
                        }
                        catch { }
                    }
                }
            }
            catch (Exception ex) { Log.Quiet("Otra ventana de Actualizador", ex); }
            return IntPtr.Zero;
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hWnd, int nCmdShow);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsIconic(IntPtr hWnd);

        static void BringToFront(IntPtr h)
        {
            try
            {
                ShowWindowAsync(h, IsIconic(h) ? 9 : 5);    // SW_RESTORE si está minimizada; si no, SW_SHOW
                SetForegroundWindow(h);
            }
            catch (Exception ex) { Log.Quiet("Traer al frente la ventana de Actualizador", ex); }
        }

        /// <summary>Vuelve a abrir el programa con elevación (UAC). false si el usuario la rechazó.</summary>
        public static bool RestartElevated(string arguments)
        {
            try
            {
                // 2.0.69: con la marca de reabierta, la nueva no se trae al frente la que se está cerrando (una sola ventana por sesión).
                arguments = string.IsNullOrEmpty(arguments) ? ReopenedArgument : arguments + " " + ReopenedArgument;
                var psi = new ProcessStartInfo(Application.ExecutablePath, arguments);
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                psi.WorkingDirectory = Path.GetDirectoryName(Application.ExecutablePath);
                using (Process.Start(psi)) { }
                return true;
            }
            catch (Win32Exception ex)
            {
                if (ex.NativeErrorCode != 1223)   // 1223 = el usuario canceló el aviso de UAC
                    MessageBox.Show("No se pudo reiniciar como administrador: " + ex.Message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return false;
            }
        }
    }

    /// <summary>Opciones de la interfaz, guardadas en %LOCALAPPDATA%\Actualizador\opciones.json (la portable: Datos\opciones.json, junto al programa).</summary>
    sealed class GuiSettings
    {
        public bool RestorePoint = true;
        public bool ShowAllUpdates = true;
        public bool InteractiveInstall;
        public bool QueryVendors = true;
        /// <summary>Instalar winget solo si falta.</summary>
        public bool InstallWinget = true;
        /// <summary>2.0.8: tema de la ventana: «sistema» (según Windows), «claro» u «oscuro».</summary>
        public string Theme = "sistema";
        /// <summary>2.0.8: carpeta con las versiones de los programas propios («RelojMonitor_1.9.0.7z»); vacío = no se usa.</summary>
        public string OwnBuildsFolder = "";
        /// <summary>Dónde se publican las versiones nuevas de Actualizador (GitHub o una carpeta); vacío = no se consulta.</summary>
        public string VersionSource = "";
        /// <summary>Dirección HTTPS del catálogo de fuentes oficiales para bajar; vacío = sólo los archivos locales.</summary>
        public string SourcesCatalogUrl = "";
        /// <summary>Ofrecer las betas que publica el fabricante (opcionales, abren su página).</summary>
        public bool OfferBetas;
        /// <summary>2.0.63: buscar también BIOS y firmware. Desmarcado de fábrica (pedido del usuario).</summary>
        public bool IncludeFirmware;
        /// <summary>2.0.72: revisar los paquetes de Python (pip). Marcado de fábrica.</summary>
        public bool QueryPython = true;
        /// <summary>2.0.66: qué se actualiza solo al iniciar Windows (la tarea la activa Opciones) y cada cuánto se recuerda lo demás.</summary>
        public bool AutoWindows = true, AutoBrowsers = true, AutoOffice = true;
        public int ReminderMinutes = AutoUpdate.DefaultReminderMinutes;
        /// <summary>2.0.52: «todo de una vez» (al terminar de instalar, buscar de nuevo e instalar lo que apareció recién). Marcado de fábrica.</summary>
        public bool AllAtOnce = true;
        /// <summary>2.0.53: al terminar de instalar, limpiar del registro las versiones viejas de lo que se actualizó. Marcado de fábrica.</summary>
        public bool CleanRegistry = true;

        static string FilePath { get { return Path.Combine(AppInfo.DataDirectory, "opciones.json"); } }

        /// <summary>
        /// 2.0.60 (auditoría): lo que se descartó al abrir porque opciones.json no tenía un sello válido (ver <see cref="SettingsSeal"/>), para
        /// decirlo en la ventana. null si no se descartó nada.
        /// </summary>
        public string Discarded;

        public static GuiSettings Load()
        {
            var s = new GuiSettings();
            try
            {
                bool trusted;
                string text = SettingsSeal.ReadText(FilePath, out trusted);
                if (text == null) return s;
                object o = Json.Parse(text);
                s.RestorePoint = Json.Str(o, "puntoRestauracion") != "false";
                s.ShowAllUpdates = Json.Str(o, "mostrarTodo") != "false";
                s.InteractiveInstall = false;      // se elige en cada confirmación, no queda guardada
                s.QueryVendors = Json.Str(o, "consultarFabricantes") != "false";
                s.InstallWinget = Json.Str(o, "instalarWinget") != "false";
                // 2.0.8: ya no se busca al abrir ni se instala lo que no se marcó («buscarAlAbrir» y «repetirHastaAlDia» no se usan).
                s.Theme = Actualizador.App.Theme.ToText(Actualizador.App.Theme.Parse(Json.Str(o, "tema")));
                s.OwnBuildsFolder = (Json.Str(o, "carpetaPropia") ?? "").Trim();
                s.VersionSource = (Json.Str(o, "fuenteVersiones") ?? "").Trim();
                s.SourcesCatalogUrl = (Json.Str(o, "catalogoFuentes") ?? "").Trim();
                // 2.0.60: elevado, dónde se publican las versiones nuevas y el catálogo de fuentes sólo valen si los guardó Actualizador
                // (sello válido): cualquier programa sin privilegios de la cuenta puede escribir este archivo.
                if (!trusted && (s.VersionSource.Length > 0 || s.SourcesCatalogUrl.Length > 0))
                {
                    var lost = new List<string>();
                    if (s.VersionSource.Length > 0) lost.Add("dónde se publican las versiones nuevas («" + Fmt.Truncate(s.VersionSource, 80) + "»)");
                    if (s.SourcesCatalogUrl.Length > 0) lost.Add("el catálogo de fuentes oficiales («" + Fmt.Truncate(s.SourcesCatalogUrl, 80) + "»)");
                    s.Discarded = "No se usa " + Fmt.JoinY(lost) + ": opciones.json no lo guardó Actualizador en este equipo (o lo cambió otro programa). " +
                                  "Si lo configuraste vos, volvé a escribirlo en Opciones.";
                    Log.Warn("Opciones: " + s.Discarded);
                    s.VersionSource = "";
                    s.SourcesCatalogUrl = "";
                }
                s.OfferBetas = Json.Str(o, "ofrecerBetas") == "true";
                s.IncludeFirmware = Json.Str(o, "incluirFirmware") == "true";
                s.QueryPython = Json.Str(o, "paquetesPython") != "false";
                var auto = AutoUpdateSettings.From(delegate(string k) { return Json.Str(o, k); });
                s.AutoWindows = auto.Windows; s.AutoBrowsers = auto.Browsers; s.AutoOffice = auto.Office; s.ReminderMinutes = auto.ReminderMinutes;
                s.AllAtOnce = Json.Str(o, "todoDeUnaVez") != "false";
                s.CleanRegistry = Json.Str(o, "limpiarRegistro") != "false";
            }
            catch (Exception ex) { Log.Warn("No se pudieron leer las opciones (se usan las predeterminadas): " + ex.Message); }
            return s;
        }

        public void Save()
        {
            try
            {
                var d = new Dictionary<string, object>();
                d["puntoRestauracion"] = RestorePoint;
                d["mostrarTodo"] = ShowAllUpdates;
                d["instalacionInteractiva"] = InteractiveInstall;
                d["consultarFabricantes"] = QueryVendors;
                d["instalarWinget"] = InstallWinget;
                d["tema"] = Theme ?? "sistema";
                d["carpetaPropia"] = OwnBuildsFolder ?? "";
                d["fuenteVersiones"] = VersionSource ?? "";
                d["catalogoFuentes"] = SourcesCatalogUrl ?? "";
                d["ofrecerBetas"] = OfferBetas;
                d["incluirFirmware"] = IncludeFirmware;
                d["paquetesPython"] = QueryPython;
                d["autoWindows"] = AutoWindows;
                d["autoNavegadores"] = AutoBrowsers;
                d["autoOffice"] = AutoOffice;
                d["recordatorioMinutos"] = AutoUpdate.ClampReminder(ReminderMinutes);
                d["todoDeUnaVez"] = AllAtOnce;
                d["limpiarRegistro"] = CleanRegistry;
                if (!SafePaths.EnsureDataDirectory(AppInfo.DataDirectory))
                {
                    Log.Warn("No se guardan las opciones: la carpeta " + AppInfo.DataDirectory + " contiene un enlace (junction/symlink).");
                    return;
                }
                SettingsSeal.WriteText(FilePath, Json.Serialize(d, true));
                Discarded = null;
            }
            catch (Exception ex) { Log.Warn("No se pudieron guardar las opciones: " + ex.Message); }
        }

        public UpdateOptions ToOptions()
        {
            var o = new UpdateOptions();
            o.QueryVendors = QueryVendors;
            o.InstallWinget = InstallWinget;
            o.SourcesCatalogUrl = SourcesCatalogUrl ?? "";
            o.IncludePreReleases = OfferBetas;
            o.IncludeFirmware = IncludeFirmware;
            o.QueryPython = QueryPython;
            o.OwnBuildsFolder = OwnBuildsFolder ?? "";
            return o;
        }
    }

    /// <summary>Datos ficticios para probar la interfaz sin tocar el equipo (argumento --demo).</summary>
    static class DemoData
    {
        public static UpdateSession Create()
        {
            var r = new UpdateSession();
            r.ProgramName = AppInfo.Name; r.ProgramVersion = AppInfo.Version;
            r.ComputerName = "EQUIPO-DEMO"; r.UserName = "DEMO\\usuario"; r.OsDescription = "Windows 11 Pro 24H2 (compilación 26100.4946) x64";
            r.IsAdmin = true; r.StartedLocal = DateTime.Now; r.Duration = TimeSpan.FromSeconds(83);

            r.Updates.Add(U(UpdateKind.Programa, "7-Zip 24.07 (x64)", "24.07", "25.01", UpdateStatus.Disponible, "winget (winget)", true));
            r.Updates.Add(U(UpdateKind.Programa, "Google Chrome", "128.0.6613.120", "129.0.6668.59", UpdateStatus.Disponible, "winget (winget)", true));
            r.Updates.Add(U(UpdateKind.Controlador, "Intel(R) Wi-Fi 6 AX201 160MHz", "22.200.0.6 (2023-02-10)", "23.60.1.2 (2024-06-20)", UpdateStatus.Disponible, "Windows Update", true));
            r.Updates.Add(U(UpdateKind.WindowsUpdate, "2024-09 Actualización acumulativa para Windows 11 (KB5043076)", "No instalada", "KB5043076", UpdateStatus.Disponible, "Windows Update", true));
            var store = U(UpdateKind.Store, "Todas las apps de Microsoft Store (la Store busca e instala)", "38 apps", "Lo que publique la Store", UpdateStatus.Pendiente, "Microsoft Store", true);
            store.Identifier = Actualizador.Updates.StoreProvider.AllAppsId;
            r.Updates.Add(store);
            var pdf = U(UpdateKind.Programa, "PDF24 Creator 11.30.1", "11.30.1", "11.31.1", UpdateStatus.Disponible, "Sitio oficial (www.pdf24.org)", true);
            pdf.ProviderName = Actualizador.Updates.SiteProvider.ProviderId;
            pdf.Detail = "Su página oficial publica la 11.31.1. Al actualizar se abre su página de descarga.";
            r.Updates.Add(pdf);
            var cat = U(UpdateKind.Controlador, "Realtek PCIe GbE Family Controller", "10.68.815.2023 (2023-08-15)", "10.72.1101.2024 (2024-11-01)", UpdateStatus.Disponible, "Catálogo de Microsoft Update", true);
            cat.Recommended = false;
            cat.Detail = "Windows Update no la eligió para este equipo: lo decidís vos.";
            r.Updates.Add(cat);
            r.Updates.Add(U(UpdateKind.Programa, "Mozilla Firefox (x64 es-AR)", "130.0", "130.0", UpdateStatus.AlDia, "winget (winget)", false));
            r.Updates.Add(U(UpdateKind.Programa, "Controlador de impresora HP", "1.2.3", "", UpdateStatus.NoVerificable, "", false));
            var office = U(UpdateKind.Programa, "Microsoft Office Profesional Plus 2024 - es-mx", "16.0.20326.20158", "16.0.20430.20092", UpdateStatus.Disponible, "Microsoft (config.office.net)", true);
            office.Detail = "Microsoft publica la 16.0.20430.20092 en el Canal actual. Se actualiza con el actualizador propio de Office (OfficeC2RClient.exe, firmado por Microsoft).";
            office.InfoUrl = "https://learn.microsoft.com/officeupdates/update-history-microsoft365-apps-by-date";
            r.Updates.Add(office);
            var viv = U(UpdateKind.Programa, "Vivaldi", "8.2.4133.76", "8.2.4133.76", UpdateStatus.AlDia, "Vivaldi (update.vivaldi.com)", false);
            viv.Detail = "Coincide con la última versión estable publicada por el fabricante.";
            viv.InfoUrl = "https://vivaldi.com/es/download/";
            r.Updates.Add(viv);
            var juego = U(UpdateKind.Programa, "Counter-Strike 2", "Desconocida", "", UpdateStatus.NoVerificable, "", false);
            juego.Detail = "Juego de Steam: lo actualiza Steam al abrirlo.";
            r.Updates.Add(juego);
            var ign = U(UpdateKind.Programa, "TeamViewer", "15.40.8", "15.58.4", UpdateStatus.Disponible, "winget (winget)", true);
            ign.Identifier = "TeamViewer.TeamViewer";
            var lista = new Actualizador.Updates.IgnoreList();
            lista.Add(Actualizador.Updates.IgnoreList.RuleFor(ign, false, DateTime.Now.AddDays(-3)));
            lista.Apply(new List<UpdateCandidate> { ign });
            r.Updates.Add(ign);
            r.UpdateNotes.Add("Datos de demostración: no se instala nada.");
            r.UpdatesScannedLocal = DateTime.Now;
            r.UpdatesScanDuration = TimeSpan.FromSeconds(134);
            return r;
        }

        static UpdateCandidate U(UpdateKind k, string name, string inst, string avail, UpdateStatus st, string src, bool installable)
        {
            var c = new UpdateCandidate();
            c.Kind = k; c.Name = name; c.InstalledVersion = inst; c.AvailableVersion = avail; c.Status = st; c.Source = src;
            c.Installable = installable; c.Recommended = installable; c.Publisher = k == UpdateKind.Programa ? "" : "Microsoft";
            c.Detail = st == UpdateStatus.Disponible ? "Versión más nueva disponible." : st == UpdateStatus.NoVerificable ? "No figura en los repositorios de winget." : "";
            c.ProviderName = "demo";
            return c;
        }
    }
}
