// 2.0.72: paquetes de Python (pip). Pedido del usuario (26/12/2026), con la lista de un control de vulnerabilidades de un cliente:
// «Importante actualizar setuptools a 83.0.0, certifi a 2026.10.18, pyasn1, urllib3, lxml, mistune, Jinja2… instalé en una computadora
// de un cliente que tiene esos programas y no salió para actualizar». No salían porque no son programas de Windows sino paquetes
// dentro de Python: ni winget ni Windows Update los informan.
//
// Qué Python: las registradas en Windows (PEP 514: HKLM y HKCU\SOFTWARE\Python\PythonCore), las de python.org, la de Microsoft Store y
// las del administrador de instalaciones de Python. No las que vienen adentro de un programa (Inkscape, Blender, LibreOffice: se
// actualizan con el programa) ni Anaconda (sus paquetes los maneja conda).
//
// Cómo: con cada Python se ejecuta pip_helper.py (incluido en el programa), que lee los paquetes instalados y consulta PyPI
// (https://pypi.org, la fuente oficial de los paquetes de Python). Se ofrece la versión MÁS NUEVA QUE NO ROMPA NADA: la que aceptan los
// demás paquetes instalados (si «tensorflow» pide protobuf<6, la 5.29.x), esta versión de Python y que tiene un paquete listo para
// este equipo. Se instala con «pip install paquete==versión»; si después «pip check» encuentra algo roto que antes andaba, se vuelven a
// poner las versiones de antes de todo lo que cambió.
//
// Seguridad: una Python en una carpeta que puede escribir un usuario común (la de python.org «para mí», la de la Store) se ejecuta
// como el usuario, sin elevar, aunque Actualizador sea administrador: si no, cualquier programa del usuario podría dejar código ahí
// para que corra como administrador. La de «Archivos de programa» se ejecuta elevada, aislada (-I: sin variables PYTHON* ni los
// paquetes del usuario) y sin archivos en carpetas que pueda tocar otro.
using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>Una instalación de Python registrada en Windows (PEP 514).</summary>
    public sealed class PythonInstall
    {
        public string Company = "PythonCore", Tag = "", Dir = "", Exe = "", DisplayName = "";
        /// <summary>Registrada para todo el equipo (HKLM); si no, del usuario.</summary>
        public bool Machine;
        /// <summary>La de Microsoft Store (su python.exe es un alias en WindowsApps; sus paquetes van a la carpeta del usuario).</summary>
        public bool Store;
        public string Label { get { return "Python " + Tag; } }
        public string Key { get { return (Machine ? "equipo" : "usuario") + "-" + Tag; } }
    }

    /// <summary>Un paquete con versión nueva, según pip_helper.py.</summary>
    public sealed class PythonPackageRow
    {
        public string Name = "", Installed = "", Latest = "", Target;
        /// <summary>2.0.73: la carpeta donde está instalado (su site-packages), para no mostrarlo dos veces si dos Python la comparten.</summary>
        public string Where = "";
        public readonly List<string> Blockers = new List<string>();
    }

    /// <summary>El resultado de «buscar» en una Python.</summary>
    public sealed class PythonScan
    {
        public string Python, Pip, Error;
        public int Checked;
        public readonly List<PythonPackageRow> Rows = new List<PythonPackageRow>();
        public readonly List<string> Errors = new List<string>();
        public readonly List<string> Skipped = new List<string>();
    }

    sealed class PythonPlan
    {
        public PythonInstall Install;
        public PythonPackageRow Row;
    }

    public sealed class PythonProvider : IUpdateProvider
    {
        public const string ProviderId = "python";
        public string Name { get { return ProviderId; } }

        /// <summary>Cerrar lo que corre desde esa Python (un Jupyter abierto) antes de actualizar sus paquetes, si el usuario lo aceptó.</summary>
        public bool CloseRunning;

        /// <summary>Sólo para las pruebas.</summary>
        internal static Func<List<PythonInstall>> InstallsForTests;
        /// <summary>Sólo para las pruebas: en vez de ejecutar pip_helper.py (Python, modo, argumentos → JSON).</summary>
        internal static Func<PythonInstall, string, string[], string> HelperForTests;

        public string Unavailable(UpdateContext ctx)
        {
            if (ctx.Os == null || !ctx.Os.IsWindows) return "Los paquetes de Python sólo se revisan en Windows.";
            return null;
        }

        public void Scan(UpdateContext ctx, List<UpdateCandidate> output, List<string> notes)
        {
            if (ctx.Options != null && !ctx.Options.QueryPython) return;
            var installs = InstallsForTests != null ? InstallsForTests() : FindInstalls(notes);
            int checkedCount = 0, rows = 0, shared = 0;
            // 2.0.73 (diagnóstico del usuario): Python 3.15 y 3.15t (free-threaded, misma carpeta) comparten site-packages: «pip» salía dos
            // veces y actualizarlo en una lo actualizaba en las dos. Cada paquete (carpeta + nombre) se muestra una sola vez, en la primera.
            var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var py in installs)
            {
                ctx.ThrowIfCancelled();
                ctx.Report("Paquetes de " + py.Label + ": consultando PyPI…");
                string error;
                var scan = ParseScan(RunHelper(ctx, py, "buscar", new string[0], 4 * 60 * 1000, out error));
                if (scan == null || scan.Error != null)
                {
                    string why = scan != null ? scan.Error : (error ?? "no respondió");
                    notes.Add("Paquetes de " + py.Label + " (" + py.Exe + "): no se pudieron revisar (" + Fmt.Truncate(why, 200) + ").");
                    Log.Warn("Python " + py.Exe + ": " + why);
                    continue;
                }
                checkedCount += scan.Checked;
                foreach (var r in scan.Rows)
                {
                    string where = (r.Where ?? "").Trim().TrimEnd('\\', '/');
                    if (where.Length > 0)
                    {
                        string key = where + "|" + Canon(r.Name), first;
                        if (seen.TryGetValue(key, out first))
                        {
                            shared++;
                            Log.Info(py.Label + ": " + r.Name + " es el mismo de " + first + " (comparten " + where + "); se muestra una sola vez");
                            continue;
                        }
                        seen[key] = py.Label;
                    }
                    output.Add(MakeCandidate(py, scan, r));
                    rows++;
                }
                foreach (string e in scan.Errors) Log.Info("PyPI (" + py.Label + "): " + e);
                if (scan.Skipped.Count > 0) Log.Info(py.Label + ": no se revisan " + string.Join(", ", scan.Skipped.ToArray()));
                if (string.IsNullOrEmpty(scan.Pip) && scan.Rows.Count > 0)
                    notes.Add(py.Label + " no tiene pip: sus paquetes se muestran pero no se pueden actualizar desde acá (se instala con «" + py.Exe + " -m ensurepip»).");
            }
            // 2.0.73: las Python de otras cuentas y los entornos de PyCharm (no se ejecutan: se leen sus archivos). Ver PythonElsewhere.
            int others = 0;
            // (Las pruebas que simulan las Python registradas no miran los perfiles reales del equipo, salvo que también los simulen.)
            try { if (InstallsForTests == null || PythonElsewhere.ProfilesForTests != null) others = PythonElsewhere.Scan(ctx, output, notes, installs.ConvertAll(delegate(PythonInstall p) { return p.Dir; })); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Log.Warn("Paquetes de Python de otras cuentas: " + ex.Message); }
            if (installs.Count == 0)
            {
                // 2.0.73: antes no decía nada («Proveedor python: 0 filas»), y no se sabía si se había buscado.
                if (others == 0)
                    notes.Add("Paquetes de Python: esta cuenta no tiene ninguna Python registrada en Windows, y no se encontraron Python de otras cuentas ni entornos " +
                              "de PyCharm (el Python Launcher solo no trae paquetes). Si un control de seguridad marca paquetes de Python, fijate en qué carpeta los " +
                              "encontró: puede ser el entorno de un proyecto o una Python que trae otro programa adentro (esa se actualiza con el programa).");
                return;
            }
            notes.Add("Paquetes de Python: " + Fmt.Plural(checkedCount, "revisado", "revisados") + " con PyPI en " +
                      Fmt.Plural(installs.Count, "instalación", "instalaciones") + " de Python; " + Fmt.Plural(rows, "con versión nueva", "con versión nueva") +
                      (shared > 0 ? " (" + Fmt.Plural(shared, "paquete compartido", "paquetes compartidos") + " entre dos Python de la misma carpeta, mostrados una vez)" : "") + ".");
        }

        // ------------------------------------------------------------------ Filas

        public static string Canon(string name)
        {
            return Regex.Replace((name ?? "").Trim(), "[-_.]+", "-").ToLowerInvariant();
        }

        public static UpdateCandidate MakeCandidate(PythonInstall py, PythonScan scan, PythonPackageRow r)
        {
            var c = new UpdateCandidate();
            c.Kind = UpdateKind.Programa;
            c.Name = r.Name + " (paquete de " + py.Label + ")";
            c.Publisher = "PyPI";
            c.Source = "PyPI (pip)";
            c.Identifier = "pip:" + py.Key + ":" + Canon(r.Name);
            c.ProviderName = ProviderId;
            c.ProviderTag = new PythonPlan { Install = py, Row = r };
            c.InstalledVersion = r.Installed;
            c.Status = UpdateStatus.Disponible;
            bool target = !string.IsNullOrEmpty(r.Target);
            bool pip = scan != null && !string.IsNullOrEmpty(scan.Pip);
            c.AvailableVersion = target ? r.Target : r.Latest;
            c.Installable = target && pip;
            c.Recommended = c.Installable;
            string where = "Paquete de " + py.Label + " (" + py.Exe + ")";
            string blockers = r.Blockers.Count > 0 ? string.Join("; ", r.Blockers.ToArray()) : "";
            if (!pip)
                c.Detail = where + ". Esa instalación de Python no tiene pip: no se puede actualizar desde acá (se instala con «" + py.Exe + " -m ensurepip»).";
            else if (!target)
                c.Detail = where + ". La última versión es la " + r.Latest + ", pero " + (blockers.Length > 0 ? blockers : "otro paquete instalado no la acepta") +
                           ": actualizarlo rompería ese paquete. Se va a poder cuando él lo permita (actualizándolo primero).";
            else if (r.Target != r.Latest)
                c.Detail = where + ". Se ofrece la " + r.Target + ", la más nueva compatible con lo instalado: la última es la " + r.Latest +
                           (blockers.Length > 0 ? ", pero " + blockers : "") + ". " + HowText;
            else
                c.Detail = where + ". " + HowText;
            if (c.Installable) c.InfoUrl = "https://pypi.org/project/" + Uri.EscapeDataString(r.Name) + "/";
            return c;
        }

        const string HowText = "Se actualiza con pip desde PyPI, la fuente oficial de los paquetes de Python. Después se revisa con «pip check»: " +
                               "si la versión nueva rompe algo que antes andaba, se vuelven a poner las versiones de antes.";

        static readonly Regex SafeName = new Regex(@"^[A-Za-z0-9](?:[A-Za-z0-9._-]{0,98}[A-Za-z0-9])?$", RegexOptions.CultureInvariant);
        static readonly Regex SafeVersion = new Regex(@"^[0-9][0-9A-Za-z.!+_-]{0,62}$", RegexOptions.CultureInvariant);

        /// <summary>El JSON de «buscar» (validado: nombres y versiones sólo con los caracteres de PEP 508/440). null si no se puede leer.</summary>
        public static PythonScan ParseScan(string json)
        {
            if (string.IsNullOrEmpty(json) || json.Length > 4 * 1024 * 1024) return null;
            object root;
            try { root = Json.Parse(json); } catch { return null; }
            if (!(root is Dictionary<string, object>)) return null;
            var s = new PythonScan();
            s.Error = Json.Str(root, "error");
            s.Python = Json.Str(root, "python");
            s.Pip = Json.Str(root, "pip");
            int n;
            if (int.TryParse(Json.Str(root, "checked") ?? "", out n)) s.Checked = n;
            foreach (var o in Json.List(root, "rows") ?? new List<object>())
            {
                string name = Json.Str(o, "name"), installed = Json.Str(o, "installed"), latest = Json.Str(o, "latest"), target = Json.Str(o, "target");
                if (name == null || !SafeName.IsMatch(name) || installed == null || !SafeVersion.IsMatch(installed) || latest == null || !SafeVersion.IsMatch(latest)) continue;
                if (target != null && !SafeVersion.IsMatch(target)) target = null;
                var r = new PythonPackageRow { Name = name, Installed = installed, Latest = latest, Target = target };
                string where = Json.Str(o, "where");
                if (where != null && where.Length <= 1024 && where.IndexOfAny(new[] { '\0', '\r', '\n' }) < 0) r.Where = where;
                foreach (var b in Json.List(o, "blockers") ?? new List<object>()) if (b is string) r.Blockers.Add(Fmt.Truncate((string)b, 160));
                s.Rows.Add(r);
            }
            foreach (var e in Json.List(root, "errors") ?? new List<object>()) if (e is string) s.Errors.Add(Fmt.Truncate((string)e, 200));
            foreach (var e in Json.List(root, "skipped") ?? new List<object>()) if (e is string) s.Skipped.Add(Fmt.Truncate((string)e, 120));
            return s;
        }

        // ------------------------------------------------------------------ Instalar

        public void Install(UpdateContext ctx, List<UpdateCandidate> items, Action<UpdateCandidate> changed)
        {
            foreach (var c in items)
            {
                if (ctx.CancelRequested) { c.Status = UpdateStatus.Pendiente; c.Result = InstallTally.CancelledBeforeStart; changed(c); continue; }
                var plan = c.ProviderTag as PythonPlan;
                if (plan == null || plan.Row == null || string.IsNullOrEmpty(plan.Row.Target))
                {
                    c.Status = UpdateStatus.Fallida;
                    c.Result = "No hay una versión compatible para instalar";
                    changed(c);
                    continue;
                }
                var py = plan.Install;
                c.Status = UpdateStatus.Instalando;
                c.Result = "Actualizando con pip…";
                changed(c);
                if (CloseRunning)
                {
                    string left = RunningPrograms.CloseForInstall(ctx, c, RunningPrograms.In(RunningPrograms.Snapshot(), py.Dir), changed);
                    if (left != null) ctx.Report(c.Name + ": sigue abierto " + left + "; se intenta igual…");
                }
                ctx.Report("pip: " + plan.Row.Name + " " + plan.Row.Installed + " → " + plan.Row.Target + " (" + py.Label + ")…");
                string error;
                string json = RunHelper(ctx, py, "instalar", new[] { plan.Row.Name, plan.Row.Target, plan.Row.Installed }, 35 * 60 * 1000, out error);
                ApplyInstallResult(c, plan.Row, json, error);
                Log.Info("pip " + plan.Row.Name + " (" + py.Label + "): " + c.Status + " — " + c.Result);
                changed(c);
            }
        }

        /// <summary>El resultado de «instalar» en la fila (pública para las pruebas).</summary>
        public static void ApplyInstallResult(UpdateCandidate c, PythonPackageRow row, string json, string error)
        {
            object root = null;
            if (!string.IsNullOrEmpty(json) && json.Length < 1024 * 1024) { try { root = Json.Parse(json); } catch { root = null; } }
            if (!(root is Dictionary<string, object>))
            {
                c.Status = UpdateStatus.Fallida;
                c.Result = "pip no respondió" + (string.IsNullOrEmpty(error) ? "" : " (" + Fmt.Truncate(error, 200) + ")");
                return;
            }
            if (Json.Str(root, "ok") == "true")
            {
                string v = Json.Str(root, "version");
                if (v != null && SafeVersion.IsMatch(v) && VersionUtil.Compare(v, row.Installed) <= 0)
                {
                    c.Status = UpdateStatus.Fallida;
                    c.Result = "pip terminó, pero sigue la " + v;
                    return;
                }
                c.InstalledVersion = v != null && SafeVersion.IsMatch(v) ? v : row.Target;
                c.Status = UpdateStatus.Instalada;
                c.Result = "Actualizado con pip a la " + c.InstalledVersion;
                return;
            }
            c.Status = UpdateStatus.Fallida;
            if (Json.Str(root, "rolledBack") == "true")
            {
                var conflicts = Json.List(root, "conflicts") ?? new List<object>();
                string first = conflicts.Count > 0 && conflicts[0] is string ? (string)conflicts[0] : "";
                c.Result = "Se volvió a la " + row.Installed + ": la " + row.Target + " dejaba roto otro paquete" +
                           (first.Length > 0 ? " (" + Fmt.Truncate(first, 200) + ")" : "");
                return;
            }
            string err = Json.Str(root, "error") ?? error ?? "";
            c.Result = "pip: " + (err.Length > 0 ? Fmt.Truncate(err.Replace("\r", "").Replace("\n", " · "), 300) : "falló");
        }

        // ------------------------------------------------------------------ Ejecutar el ayudante

        /// <summary>¿Se ejecuta como el usuario (sin elevar)? Sí si Actualizador es administrador y esa Python está en una carpeta que puede tocar un usuario común.</summary>
        public static bool RunsAsUser(bool admin, PythonInstall py)
        {
            if (!admin || py == null) return false;
            return py.Store || SafePaths.IsUserWritableLocation(py.Dir) || SafePaths.IsUserWritableLocation(py.Exe);
        }

        /// <summary>-I (aislada) siempre, menos la de la Store: sus paquetes están en la carpeta del usuario, que -I no mira.</summary>
        public static string Flags(PythonInstall py)
        {
            return (py != null && py.Store ? "-E" : "-I") + " -X utf8";
        }

        static string helper;

        /// <summary>pip_helper.py, incluido en el programa.</summary>
        public static string HelperScript()
        {
            if (helper != null) return helper;
            using (var s = typeof(PythonProvider).Assembly.GetManifestResourceStream("Actualizador.pip_helper.py"))
            {
                if (s == null) return null;
                using (var r = new StreamReader(s, Encoding.UTF8)) helper = r.ReadToEnd();
            }
            return helper;
        }

        static string RunHelper(UpdateContext ctx, PythonInstall py, string mode, string[] args, int timeoutMs, out string error)
        {
            error = null;
            if (HelperForTests != null) return HelperForTests(py, mode, args);
            string script = HelperScript();
            if (string.IsNullOrEmpty(script)) { error = "falta pip_helper.py en el programa"; return null; }
            var extra = new StringBuilder();
            foreach (string a in args) extra.Append(' ').Append(ProcessRunner.QuoteArg(a));
            if (RunsAsUser(ctx.IsAdmin, py))
            {
                // Como el usuario: el ayudante y su salida en SU carpeta temporal (corre con sus permisos: no gana nada tocándolos).
                string dir = Path.Combine(Path.GetTempPath(), "Actualizador-py-" + Guid.NewGuid().ToString("N").Substring(0, 12));
                try
                {
                    Directory.CreateDirectory(dir);
                    string file = Path.Combine(dir, "pip_helper.py"), outFile = Path.Combine(dir, "salida.json");
                    File.WriteAllText(file, script, new UTF8Encoding(false));
                    string cmd = Flags(py) + " " + ProcessRunner.QuoteArg(file) + " " + mode + " " + ProcessRunner.QuoteArg(outFile) + extra;
                    var r = Unelevated.Run(py.Exe, cmd, timeoutMs, false);
                    if (!r.Started) { error = r.StartError; return null; }
                    if (r.TimedOut) { error = "no terminó en " + Fmt.Duration(TimeSpan.FromMilliseconds(timeoutMs)); return null; }
                    // Sin el código de salida (no se encontró el proceso), se espera su archivo.
                    var until = DateTime.UtcNow.AddMilliseconds(r.ExitCode == Unelevated.UnknownExit ? timeoutMs : 3000);
                    while (!File.Exists(outFile) && DateTime.UtcNow < until) { ctx.ThrowIfCancelled(); System.Threading.Thread.Sleep(500); }
                    return ReadOutput(outFile, out error);
                }
                finally { try { if (Directory.Exists(dir)) Directory.Delete(dir, true); } catch (Exception qx) { Log.Quiet("Borrar la carpeta del ayudante de Python", qx); } }
            }
            // Elevada (o Actualizador sin elevar): el ayudante va en la línea de comandos y la salida a una carpeta privada.
            string priv = SafePaths.CreatePrivateDirectory(Path.GetTempPath());
            try
            {
                string outFile = Path.Combine(priv, "salida.json");
                string code = "import base64;exec(compile(base64.b64decode('" + Convert.ToBase64String(Encoding.UTF8.GetBytes(script)) +
                              "').decode('utf-8'),'pip_helper','exec'))";
                string cmd = Flags(py) + " -c " + ProcessRunner.QuoteArg(code) + " " + mode + " " + ProcessRunner.QuoteArg(outFile) + extra;
                var r = ProcessRunner.Run(py.Exe, cmd, timeoutMs);
                if (!r.Started) { error = r.StartError; return null; }
                if (r.TimedOut) { error = "no terminó en " + Fmt.Duration(TimeSpan.FromMilliseconds(timeoutMs)); return null; }
                string text = ReadOutput(outFile, out error);
                if (text == null && error == null) error = Fmt.Truncate((r.Err + " " + r.Out).Trim(), 300);
                return text;
            }
            finally { try { if (Directory.Exists(priv)) Directory.Delete(priv, true); } catch (Exception qx) { Log.Quiet("Borrar la carpeta del ayudante de Python", qx); } }
        }

        static string ReadOutput(string file, out string error)
        {
            error = null;
            try
            {
                if (!File.Exists(file)) { error = "no dejó su resultado"; return null; }
                var info = new FileInfo(file);
                if (info.Length > 4 * 1024 * 1024) { error = "resultado demasiado grande"; return null; }
                return File.ReadAllText(file, Encoding.UTF8);
            }
            catch (Exception ex) { error = ex.Message; return null; }
        }

        /// <summary>La carpeta de la Python de la fila (para ver lo que corre desde ahí); "" si no se sabe.</summary>
        public static string InstallFolder(UpdateCandidate c)
        {
            var plan = c == null ? null : c.ProviderTag as PythonPlan;
            return plan == null || plan.Install == null ? "" : (plan.Install.Dir ?? "").Trim().TrimEnd('\\');
        }

        // ------------------------------------------------------------------ Qué Python hay

        /// <summary>Las Python registradas en Windows (PEP 514), sin repetir y que existen. En <paramref name="notes"/>, Anaconda si la hay.</summary>
        public static List<PythonInstall> FindInstalls(List<string> notes)
        {
            var found = new List<PythonInstall>();
            bool conda = false;
            foreach (var hive in new[] { RegistryHive.LocalMachine, RegistryHive.CurrentUser })
                foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
                {
                    try
                    {
                        using (var root = RegistryKey.OpenBaseKey(hive, view))
                        using (var python = root.OpenSubKey(@"SOFTWARE\Python"))
                        {
                            if (python == null) continue;
                            foreach (string company in python.GetSubKeyNames())
                            {
                                if (!company.Equals("PythonCore", StringComparison.OrdinalIgnoreCase))
                                {
                                    if (company.IndexOf("Continuum", StringComparison.OrdinalIgnoreCase) >= 0 || company.IndexOf("Anaconda", StringComparison.OrdinalIgnoreCase) >= 0) conda = true;
                                    continue;
                                }
                                using (var comp = python.OpenSubKey(company))
                                {
                                    if (comp == null) continue;
                                    foreach (string tag in comp.GetSubKeyNames())
                                        using (var t = comp.OpenSubKey(tag))
                                        using (var ip = t == null ? null : t.OpenSubKey("InstallPath"))
                                        {
                                            if (ip == null) continue;
                                            var py = new PythonInstall();
                                            py.Company = company;
                                            py.Tag = tag;
                                            py.Machine = hive == RegistryHive.LocalMachine;
                                            py.Dir = Convert.ToString(ip.GetValue(null) ?? "");
                                            py.Exe = Convert.ToString(ip.GetValue("ExecutablePath") ?? "");
                                            py.DisplayName = Convert.ToString(t.GetValue("DisplayName") ?? "");
                                            found.Add(py);
                                        }
                                }
                            }
                        }
                    }
                    catch (Exception ex) { Log.Quiet("Python registradas", ex); }
                }
            if (conda && notes != null) notes.Add("Anaconda: sus paquetes los actualiza conda («conda update --all»), no se revisan con pip.");
            return Select(found, File.Exists);
        }

        /// <summary>¿Es una Python «free-threaded» (3.13t, python3.15t.exe)?</summary>
        public static bool IsFreeThreaded(PythonInstall py)
        {
            if (py == null) return false;
            string path = (py.Exe ?? "").Replace('\\', '/');
            string exe = Path.GetFileNameWithoutExtension(path.Substring(path.LastIndexOf('/') + 1));
            return (py.Tag ?? "").Trim().EndsWith("t", StringComparison.OrdinalIgnoreCase) || exe.EndsWith("t", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Normaliza, descarta las que no existen y las repetidas (por su python.exe). Pública para las pruebas.</summary>
        public static List<PythonInstall> Select(List<PythonInstall> found, Func<string, bool> exists)
        {
            var result = new List<PythonInstall>();
            if (found == null) return result;
            foreach (var py in found)
            {
                if (py == null) continue;
                string dir = (py.Dir ?? "").Trim().Trim('"').TrimEnd('\\');
                string exe = (py.Exe ?? "").Trim().Trim('"');
                if (exe.Length == 0 && dir.Length > 0) exe = dir + @"\python.exe";
                if (exe.Length == 0 || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                if (dir.Length == 0) { int slash = exe.LastIndexOf('\\'); if (slash > 0) dir = exe.Substring(0, slash); }
                if (exists != null && !exists(exe)) continue;
                if (result.Exists(delegate(PythonInstall x) { return x.Exe.Equals(exe, StringComparison.OrdinalIgnoreCase); })) continue;
                py.Dir = dir;
                py.Exe = exe;
                py.Tag = (py.Tag ?? "").Trim();
                py.Store = exe.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0;
                result.Add(py);
            }
            // 2.0.73: primero las Python normales y después las «t» (free-threaded): si comparten carpeta, el paquete queda en la normal.
            var normal = result.FindAll(delegate(PythonInstall x) { return !IsFreeThreaded(x); });
            normal.AddRange(result.FindAll(IsFreeThreaded));
            return normal;
        }
    }
}
