// Actualizador 2.0.73: paquetes de Python que no se pueden revisar ejecutando su Python desde esta cuenta.
//
// Diagnóstico del usuario (26/12/2026 15:29, la computadora del cliente del control de vulnerabilidades): en la cuenta con la que se
// abrió Actualizador (soportetecnico) no hay ninguna Python registrada en Windows, sólo el Python Launcher y PyCharm; «Proveedor
// python: 0 filas en 0 s», sin decir nada. Los paquetes que marcaba el control (Jinja2, urllib3, protobuf…) están en una Python de OTRA
// cuenta (las de python.org «para mí» se instalan en la carpeta de cada usuario) o en el entorno virtual de un proyecto de PyCharm.
//
// Esas Python no se ejecutan desde acá: la carpeta de otra cuenta la puede modificar esa cuenta, y ejecutar su python.exe (o su
// biblioteca) como administrador le daría a esa cuenta el control del equipo. Se leen sus paquetes de los archivos (los .dist-info, como
// hace pip) y se comparan con PyPI: se muestran con la versión nueva y cómo actualizarlos, sin casilla para instalar desde acá.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Actualizador.Core;
using Actualizador.Inventory;

namespace Actualizador.Updates
{
    /// <summary>Una Python de otra cuenta o el entorno virtual de un proyecto, leída de sus archivos.</summary>
    public sealed class ForeignPython
    {
        /// <summary>La cuenta (el nombre de la carpeta de su perfil).</summary>
        public string Owner = "";
        /// <summary>La carpeta de la Python o del entorno.</summary>
        public string Dir = "";
        /// <summary>3.13, 3.14-32…</summary>
        public string Tag = "";
        /// <summary>Entorno virtual: el nombre del proyecto. null si es una Python instalada.</summary>
        public string Project;
        /// <summary>¿Es de la cuenta con la que se abrió Actualizador?</summary>
        public bool Mine;
        public readonly List<string> Sites = new List<string>();

        public string Label
        {
            get
            {
                if (Project != null) return "entorno «" + Project + "»" + (Mine ? "" : " de la cuenta " + Owner);
                return "Python " + (Tag.Length > 0 ? Tag : "") + " de la cuenta " + Owner;
            }
        }

        public string Exe { get { return Project != null ? Path.Combine(Dir, "Scripts", "python.exe") : Path.Combine(Dir, "python.exe"); } }
    }

    /// <summary>Un paquete leído de su carpeta .dist-info.</summary>
    public sealed class StaticPackage
    {
        public string Name = "", Version = "";
    }

    public static class PythonElsewhere
    {
        /// <summary>Sólo para las pruebas: las carpetas de perfil (en vez de ProfileList) y la de esta cuenta.</summary>
        internal static Func<List<string>> ProfilesForTests;
        internal static string CurrentProfileForTests;
        /// <summary>Sólo para las pruebas: la respuesta de PyPI para un paquete (en vez de la red).</summary>
        internal static Func<string, string> PyPIForTests;

        const int MaxPackages = 1500;
        const int Workers = 8;
        static readonly TimeSpan Budget = TimeSpan.FromSeconds(90);
        static readonly Regex Release = new Regex(@"^\d{1,6}(\.\d{1,9}){0,6}$", RegexOptions.CultureInvariant);
        static readonly Regex SafeName = new Regex(@"^[A-Za-z0-9](?:[A-Za-z0-9._-]{0,98}[A-Za-z0-9])?$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Las Python de las demás cuentas (las de python.org «para mí» y las del administrador de Python) y los entornos virtuales de los
        /// proyectos de PyCharm de todas las cuentas. Sin las carpetas de <paramref name="skipDirs"/> (las que ya se revisan ejecutándolas).
        /// </summary>
        public static List<ForeignPython> Find(List<string> profiles, string currentProfile, ICollection<string> skipDirs)
        {
            var found = new List<ForeignPython>();
            if (profiles == null) return found;
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (skipDirs != null) foreach (string d in skipDirs) if (!string.IsNullOrEmpty(d)) skip.Add(Norm(d));
            string mine = Norm(currentProfile ?? "");
            foreach (string profile in profiles)
            {
                if (string.IsNullOrEmpty(profile)) continue;
                string owner = Path.GetFileName(Norm(profile));
                bool isMine = mine.Length > 0 && Norm(profile).Equals(mine, StringComparison.OrdinalIgnoreCase);
                if (!isMine)
                {
                    // python.org «para mí»: %LOCALAPPDATA%\Programs\Python\Python313 (y Python313-32); el usuario: %APPDATA%\Python\Python313.
                    foreach (string dir in Dirs(Path.Combine(profile, "AppData", "Local", "Programs", "Python"), "Python3*"))
                    {
                        if (!File.Exists(Path.Combine(dir, "python.exe")) || skip.Contains(Norm(dir))) continue;
                        string folder = Path.GetFileName(dir);
                        var py = new ForeignPython { Owner = owner, Dir = dir, Tag = TagOf(folder) };
                        py.Sites.Add(Path.Combine(dir, "Lib", "site-packages"));
                        py.Sites.Add(Path.Combine(profile, "AppData", "Roaming", "Python", folder, "site-packages"));
                        found.Add(py);
                    }
                    // El administrador de Python (3.14+): %LOCALAPPDATA%\Python\pythoncore-3.14-64.
                    foreach (string dir in Dirs(Path.Combine(profile, "AppData", "Local", "Python"), "pythoncore-*"))
                    {
                        if (!File.Exists(Path.Combine(dir, "python.exe")) || skip.Contains(Norm(dir))) continue;
                        var m = Regex.Match(Path.GetFileName(dir), @"^pythoncore-(\d+)\.(\d+)(t?)(?:-(\d+))?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
                        string tag = m.Success ? m.Groups[1].Value + "." + m.Groups[2].Value + m.Groups[3].Value + (m.Groups[4].Value == "32" ? "-32" : "") : "";
                        var py = new ForeignPython { Owner = owner, Dir = dir, Tag = tag };
                        py.Sites.Add(Path.Combine(dir, "Lib", "site-packages"));
                        if (m.Success) py.Sites.Add(Path.Combine(profile, "AppData", "Roaming", "Python", "Python" + m.Groups[1].Value + m.Groups[2].Value + m.Groups[3].Value, "site-packages"));
                        found.Add(py);
                    }
                }
                // Los entornos virtuales de los proyectos de PyCharm (su carpeta de siempre), de todas las cuentas.
                foreach (string project in Dirs(Path.Combine(profile, "PycharmProjects"), "*"))
                    foreach (string env in new[] { ".venv", "venv", "env" })
                    {
                        string dir = Path.Combine(project, env);
                        string cfg = Path.Combine(dir, "pyvenv.cfg");
                        if (!File.Exists(cfg) || skip.Contains(Norm(dir))) continue;
                        var py = new ForeignPython { Owner = owner, Dir = dir, Project = Path.GetFileName(project), Mine = isMine, Tag = VenvTag(ReadSmall(cfg, 16 * 1024)) };
                        py.Sites.Add(Path.Combine(dir, "Lib", "site-packages"));
                        found.Add(py);
                    }
            }
            return found;
        }

        static string Norm(string path)
        {
            return (path ?? "").Trim().TrimEnd('\\', '/');
        }

        static List<string> Dirs(string parent, string pattern)
        {
            var list = new List<string>();
            try
            {
                if (!Directory.Exists(parent)) return list;
                foreach (string d in Directory.GetDirectories(parent, pattern))
                {
                    // Sin enlaces (una carpeta de otra cuenta podría apuntar a cualquier parte).
                    try { if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    list.Add(d);
                    if (list.Count >= 200) break;
                }
            }
            catch (UnauthorizedAccessException) { Unreadable++; }
            catch (Exception ex) { Log.Quiet("Python de otras cuentas: " + parent, ex); }
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list;
        }

        [ThreadStatic] static int Unreadable;

        /// <summary>«Python313» → «3.13»; «Python313-32» → «3.13-32»; «Python314t» → «3.14t».</summary>
        public static string TagOf(string folder)
        {
            var m = Regex.Match(folder ?? "", @"^Python(\d)(\d{1,2})(t?)(-32|-arm64)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            return m.Success ? m.Groups[1].Value + "." + m.Groups[2].Value + m.Groups[3].Value.ToLowerInvariant() + m.Groups[4].Value.ToLowerInvariant() : "";
        }

        /// <summary>La versión de Python de un entorno (pyvenv.cfg: «version = 3.12.1» o «version_info = 3.12.1.final.0»): «3.12».</summary>
        public static string VenvTag(string cfg)
        {
            var m = Regex.Match(cfg ?? "", @"^\s*version(?:_info)?\s*=\s*(\d+)\.(\d+)", RegexOptions.IgnoreCase | RegexOptions.Multiline | RegexOptions.CultureInvariant);
            return m.Success ? m.Groups[1].Value + "." + m.Groups[2].Value : "";
        }

        static string ReadSmall(string file, int max)
        {
            try
            {
                using (var f = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var buf = new byte[Math.Min(max, (int)Math.Min(f.Length, max))];
                    int n = 0, r;
                    while (n < buf.Length && (r = f.Read(buf, n, buf.Length - n)) > 0) n += r;
                    return Encoding.UTF8.GetString(buf, 0, n);
                }
            }
            catch { return null; }
        }

        /// <summary>El campo de la cabecera de METADATA o PKG-INFO («Name: Jinja2»), hasta la primera línea en blanco.</summary>
        public static string Field(string metadata, string field)
        {
            if (metadata == null) return null;
            foreach (string raw in metadata.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0) break;
                if (line.StartsWith(field + ":", StringComparison.OrdinalIgnoreCase)) return line.Substring(field.Length + 1).Trim();
            }
            return null;
        }

        /// <summary>
        /// Los paquetes de esa Python, de sus carpetas .dist-info (como los lista pip). Sin los instalados desde una carpeta o editables y
        /// sin los que instaló otro programa (conda): esos no se actualizan con pip.
        /// </summary>
        public static List<StaticPackage> Packages(ForeignPython py)
        {
            var list = new List<StaticPackage>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string site in py.Sites)
                foreach (string d in Dirs(site, "*.dist-info"))
                {
                    string meta = ReadSmall(Path.Combine(d, "METADATA"), 64 * 1024);
                    string name = Field(meta, "Name"), version = Field(meta, "Version");
                    if (name == null || version == null || !SafeName.IsMatch(name) || version.Length > 64) continue;
                    if (!seen.Add(PythonProvider.Canon(name))) continue;
                    string installer = (ReadSmall(Path.Combine(d, "INSTALLER"), 256) ?? "").Trim().ToLowerInvariant();
                    if (installer.Length > 0 && installer != "pip" && installer != "uv" && installer != "pipenv" && installer != "poetry" && installer != "pdm") continue;
                    string direct = ReadSmall(Path.Combine(d, "direct_url.json"), 16 * 1024);
                    if (direct != null && (Regex.IsMatch(direct, "\"editable\"\\s*:\\s*true") || direct.IndexOf("\"file:", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                    list.Add(new StaticPackage { Name = name, Version = version });
                    if (list.Count >= MaxPackages) return list;
                }
            return list;
        }

        /// <summary>La última versión publicada en PyPI (su «info.version»: la más nueva que no es preliminar). null si no se sabe.</summary>
        public static string Latest(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                string v = Json.Str(Json.Parse(json), "info.version");
                return v != null && v.Length <= 64 ? v.Trim() : null;
            }
            catch { return null; }
        }

        /// <summary>¿La de PyPI es más nueva? Sólo con versiones de números («3.1.6»): con «rc», «post» o «dev» no se arriesga.</summary>
        public static bool IsNewer(string latest, string installed)
        {
            if (latest == null || installed == null || !Release.IsMatch(latest) || !Release.IsMatch(installed)) return false;
            return VersionUtil.Compare(latest, installed) > 0;
        }

        static bool IsPyPI(Uri u)
        {
            return u != null && u.Scheme == Uri.UriSchemeHttps && u.Host.Equals("pypi.org", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Busca esas Python y entornos, lee sus paquetes y los compara con PyPI. Devuelve cuántas filas agregó. <paramref name="skipDirs"/>:
        /// las Python que ya se revisaron ejecutándolas.
        /// </summary>
        public static int Scan(UpdateContext ctx, List<UpdateCandidate> output, List<string> notes, ICollection<string> skipDirs)
        {
            Unreadable = 0;
            List<string> profiles;
            try { profiles = ProfilesForTests != null ? ProfilesForTests() : ShortcutPrograms.Profiles(); }
            catch (Exception ex) { Log.Quiet("Python de otras cuentas: perfiles", ex); return 0; }
            string current = CurrentProfileForTests ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var found = Find(profiles, current, skipDirs);
            if (Unreadable > 0 && notes != null)
                notes.Add("Python de otras cuentas: " + Fmt.Plural(Unreadable, "carpeta no se pudo leer", "carpetas no se pudieron leer") +
                          (ctx.IsAdmin ? "." : " (hace falta abrir Actualizador como administrador para ver las de otras cuentas)."));
            if (found.Count == 0) return 0;

            var packages = new Dictionary<ForeignPython, List<StaticPackage>>();
            var names = new List<string>();
            var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var py in found)
            {
                ctx.ThrowIfCancelled();
                var list = Packages(py);
                packages[py] = list;
                foreach (var p in list) if (unique.Add(PythonProvider.Canon(p.Name))) names.Add(p.Name);
                Log.Info("Paquetes de " + py.Label + " (" + py.Dir + "): " + list.Count + " leídos de sus archivos");
            }
            if (names.Count > MaxPackages) names.RemoveRange(MaxPackages, names.Count - MaxPackages);
            ctx.Report("Paquetes de Python de otras cuentas y proyectos: consultando PyPI (" + names.Count + ")…");
            var latest = FetchLatest(ctx, names);

            int rows = 0, withRows = 0;
            foreach (var py in found)
            {
                int before = rows;
                foreach (var p in packages[py])
                {
                    string last;
                    if (!latest.TryGetValue(PythonProvider.Canon(p.Name), out last) || !IsNewer(last, p.Version)) continue;
                    output.Add(MakeCandidate(py, p, last));
                    rows++;
                }
                if (rows > before) withRows++;
            }
            if (notes != null)
            {
                var labels = found.ConvertAll(delegate(ForeignPython f) { return f.Label; });
                notes.Add("Paquetes de Python que no se ejecutan desde acá (" + Fmt.JoinY(labels.GetRange(0, Math.Min(labels.Count, 4))) + (labels.Count > 4 ? " y " + (labels.Count - 4) + " más" : "") +
                          "): " + Fmt.Plural(rows, "paquete con versión nueva", "paquetes con versión nueva") + " en PyPI. Se muestran con cómo actualizarlos, pero no se " +
                          "instalan desde acá: son de otra cuenta o de un proyecto.");
            }
            return rows;
        }

        /// <summary>La última versión de cada paquete en PyPI (por nombre normalizado), con varias consultas a la vez y un plazo total.</summary>
        static Dictionary<string, string> FetchLatest(UpdateContext ctx, List<string> names)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>(names);
            var gate = new object();
            var until = DateTime.UtcNow + Budget;
            int errors = 0;
            ThreadStart work = delegate
            {
                while (true)
                {
                    string name;
                    lock (gate) { if (queue.Count == 0 || ctx.CancelRequested || DateTime.UtcNow > until) return; name = queue.Dequeue(); }
                    string v = null;
                    try
                    {
                        string url = "https://pypi.org/pypi/" + Uri.EscapeDataString(name) + "/json";
                        v = Latest(PyPIForTests != null ? PyPIForTests(name) : Http.GetString(url, 20000, IsPyPI, "application/json"));
                    }
                    catch (Exception ex) { lock (gate) { if (errors++ < 5) Log.Info("PyPI: " + name + ": " + ex.Message); } }
                    if (v != null) lock (gate) result[PythonProvider.Canon(name)] = v;
                }
            };
            var threads = new List<Thread>();
            for (int i = 0; i < Math.Min(Workers, names.Count); i++)
            {
                var t = new Thread(work) { IsBackground = true, Name = "PyPI " + i };
                t.Start();
                threads.Add(t);
            }
            foreach (var t in threads) t.Join();
            if (errors > 0) Log.Info("PyPI: " + errors + " consultas sin respuesta");
            return result;
        }

        public static UpdateCandidate MakeCandidate(ForeignPython py, StaticPackage p, string latest)
        {
            var c = new UpdateCandidate();
            c.Kind = UpdateKind.Programa;
            c.Name = p.Name + " (paquete de " + py.Label + ")";
            c.Publisher = "PyPI";
            c.Source = "PyPI (pip)";
            c.Identifier = "pip:otra:" + py.Owner + ":" + (py.Project ?? py.Tag) + ":" + PythonProvider.Canon(p.Name);
            c.ProviderName = PythonProvider.ProviderId;
            c.InstalledVersion = p.Version;
            c.AvailableVersion = latest;
            c.Status = UpdateStatus.Disponible;
            c.Installable = false;
            c.Recommended = false;
            c.NotFromHere = true;
            c.InfoUrl = "https://pypi.org/project/" + Uri.EscapeDataString(p.Name) + "/";
            string how = "\"" + py.Exe + "\" -m pip install --upgrade \"" + p.Name + "\"";
            if (py.Project != null)
                c.Detail = "Paquete del entorno virtual del proyecto «" + py.Project + "»" + (py.Mine ? "" : " de la cuenta «" + py.Owner + "»") + " (" + py.Dir + "). " +
                           "La última en PyPI es la " + latest + ". No se actualiza desde acá: el entorno es del proyecto y se actualiza desde él, para probarlo con " +
                           "el proyecto: en PyCharm, Configuración › Proyecto › Python Interpreter, o en una terminal" + (py.Mine ? "" : " de esa cuenta") + ": " + how +
                           ". No se comprobó si la versión nueva es compatible con los demás paquetes del entorno.";
            else
                c.Detail = "Paquete de la Python " + py.Tag + " de la cuenta «" + py.Owner + "» (" + py.Dir + "). La última en PyPI es la " + latest + ". " +
                           "No se actualiza desde acá: esa Python la puede modificar esa cuenta, y ejecutarla como administrador le daría el control del equipo. " +
                           "Para actualizarlo, iniciá sesión con esa cuenta y abrí Actualizador (ofrece la versión más nueva que no rompa los demás paquetes), " +
                           "o en una terminal de esa cuenta: " + how + ".";
            return c;
        }
    }
}
