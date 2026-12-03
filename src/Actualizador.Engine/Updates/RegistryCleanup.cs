// 2.0.53: limpieza del registro. Pedido del usuario (03/12/2026): «una opción de limpieza del registro de todos los programas y drivers
// que actualice, así queda limpio el registro y con la versión última de cada programa y driver».
//
// Qué se limpia (y nada más):
//  • Programas: entradas de «Aplicaciones instaladas» (claves …\CurrentVersion\Uninstall\<clave>) de una versión ANTERIOR a la que quedó
//    instalada del mismo programa, cuando esa entrada vieja ya no tiene nada detrás («huérfana»: su desinstalador, su carpeta y su icono
//    no existen, o Windows Installer ya no conoce el producto MSI) o cuando apunta al MISMO desinstalador que la versión nueva (la
//    actualización se instaló encima y dejó la entrada de la versión anterior: ejecutar ese desinstalador borraría la versión nueva).
//    Antes de borrar se guarda la clave en un .reg (doble clic para volver a ponerla) y se vuelve a comprobar todo.
//  • Controladores: paquetes viejos del almacén de controladores (oemNN.inf) que ningún dispositivo usa y de los que hay una versión más
//    nueva del mismo controlador. Se borran con pnputil SIN forzar: Windows se niega si un dispositivo lo está usando.
// Lo que sigue instalado de verdad (una copia vieja con su propio desinstalador, un producto MSI registrado) no se borra: se avisa.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Inventory;
using Microsoft.Win32;

namespace Actualizador.Updates
{
    public enum CleanupKind { Programa, Controlador }

    /// <summary>Un sobrante: una entrada vieja de un programa o un paquete viejo de un controlador.</summary>
    public sealed class CleanupItem
    {
        public CleanupKind Kind;
        public string Name = "";
        public string Publisher = "";
        /// <summary>La versión que se borra.</summary>
        public string OldVersion = "";
        /// <summary>La versión que queda (la última instalada).</summary>
        public string KeepVersion = "";
        /// <summary>Dónde está: la clave del registro o el paquete del controlador (oemNN.inf).</summary>
        public string Where = "";
        /// <summary>Por qué sobra, o por qué no se toca.</summary>
        public string Reason = "";
        /// <summary>false: sólo se informa (sigue instalada de verdad); no se puede marcar.</summary>
        public bool CanDelete;
        public bool Selected;
        public bool Done;
        public bool Failed;
        public string Result = "";
        /// <summary>Copia de la clave (.reg) que se guardó antes de borrarla.</summary>
        public string BackupFile = "";

        internal InstalledProgram Program;
        internal InstalledProgram Keep;
        internal string Rule = "";
        internal DriverPackage Package;
        internal string Group = "";

        public string KindText { get { return Kind == CleanupKind.Programa ? "Programa" : "Controlador"; } }
    }

    /// <summary>Un paquete del almacén de controladores (Get-WindowsDriver / pnputil).</summary>
    public sealed class DriverPackage
    {
        /// <summary>oemNN.inf</summary>
        public string Published = "";
        /// <summary>El .inf original (sólo el nombre del archivo).</summary>
        public string Original = "";
        public string Provider = "";
        public string ClassName = "";
        public string Version = "";
        public DateTime? Date;
        public bool BootCritical;
        public bool Inbox;
    }

    public sealed class CleanupScan
    {
        public readonly List<CleanupItem> Items = new List<CleanupItem>();
        public readonly List<string> Notes = new List<string>();
        /// <summary>Los paquetes del almacén de controladores que se leyeron (para saber cuáles entraron al instalar).</summary>
        public readonly List<DriverPackage> Packages = new List<DriverPackage>();
        public int Deletable { get { int n = 0; foreach (var i in Items) if (i.CanDelete) n++; return n; } }
    }

    public sealed class CleanupOutcome
    {
        public int Deleted, Failed, Skipped;
        public string BackupFolder = "";
        public string Text()
        {
            if (Deleted + Failed + Skipped == 0) return "No había nada para limpiar en el registro.";
            var sb = new StringBuilder();
            sb.Append(Deleted == 0 ? "No se limpió ninguna entrada" : Deleted == 1 ? "Se limpió 1 entrada vieja" : "Se limpiaron " + Deleted + " entradas viejas");
            if (Failed > 0) sb.Append(", ").Append(Fmt.Plural(Failed, "no se pudo limpiar", "no se pudieron limpiar"));
            if (Skipped > 0) sb.Append(", ").Append(Fmt.Plural(Skipped, "quedó sin tocar", "quedaron sin tocar")).Append(" (cambiaron desde el análisis)");
            sb.Append('.');
            return sb.ToString();
        }
    }

    /// <summary>Cómo se miran los archivos (en las pruebas se reemplaza).</summary>
    public sealed class CleanupProbe
    {
        public Func<string, bool> FileExists = File.Exists;
        public Func<string, bool> DirectoryExists = Directory.Exists;
        /// <summary>¿La unidad de esa ruta es un disco fijo que está? Si no (red, extraíble desconectado), no se puede saber si falta.</summary>
        public Func<string, bool> FixedDriveReady = DefaultFixedDrive;
        /// <summary>Estado del producto MSI en Windows Installer (MsiQueryProductState): -1 desconocido, 5 instalado…; null si no se puede saber.</summary>
        public Func<string, int?> MsiState = RegistryCleanup.MsiProductState;
        /// <summary>
        /// ¿Se puede afirmar que esa ruta falta? File.Exists también da «no» cuando no hay permiso (Program Files\WindowsApps, el perfil de
        /// otra cuenta): sólo vale si se puede listar la carpeta existente más cercana.
        /// </summary>
        public Func<string, bool> CanCheck = DefaultCanCheck;

        static bool DefaultCanCheck(string path)
        {
            try
            {
                if (path.IndexOf(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase) >= 0) return false;
                string dir = Path.GetDirectoryName(path.TrimEnd('\\'));
                while (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir)) dir = Path.GetDirectoryName(dir);
                if (string.IsNullOrEmpty(dir)) return false;
                using (var e = Directory.EnumerateFileSystemEntries(dir).GetEnumerator()) e.MoveNext();
                return true;
            }
            catch { return false; }
        }

        static bool DefaultFixedDrive(string path)
        {
            try
            {
                string root = Path.GetPathRoot(path);
                if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\", StringComparison.Ordinal)) return false;
                var d = new DriveInfo(root);
                return d.IsReady && d.DriveType == DriveType.Fixed;
            }
            catch { return false; }
        }
    }

    public static class RegistryCleanup
    {
        const string UninstallPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        const int InstallStateUnknown = -1;

        // ================================================================== Programas: el «mismo programa»

        static readonly Regex VersionWord = new Regex(@"(?<![\p{L}\d])(?:versi[oó]n|version|ver\.?|v\.?|build|rev\.?)\s*\d+(?:[.,_]\d+)*[a-z]?(?![\p{L}\d])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex VersionNumber = new Regex(@"(?<![\p{L}\d])\d+(?:\.\d+)+[a-z]?(?![\p{L}\d])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex ArchWord = new Regex(@"(?<![\p{L}\d])(?:x64|x86|x86_64|amd64|arm64|win64|win32|64[- ]?bits?|32[- ]?bits?)(?![\p{L}\d])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex EmptyBrackets = new Regex(@"[\(\[]\s*[-–—,;:]*\s*[\)\]]", RegexOptions.CultureInvariant);
        static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.CultureInvariant);
        static readonly Regex CompanySuffix = new Regex(@"(?<![\p{L}\d])(?:inc|incorporated|ltd|limited|llc|gmbh|corp|corporation|co|company|s\.?a|s\.?r\.?l|ag|bv|oy|ab|pty|plc)(?![\p{L}\d])", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// El nombre del programa sin su versión ni su arquitectura: «AIMP v5.40.2714» y «AIMP 5.40.2731» son el mismo programa; «Kingston SSD
        /// Manager version 1.1.2.6» y «Kingston SSD Manager x64 1.5.6.5» también. Los años («2015-2022») y los números sueltos («Java 8 Update
        /// 401») quedan: son parte del nombre.
        /// </summary>
        public static string FamilyName(string name)
        {
            if (string.IsNullOrEmpty(name)) return "";
            string s = name.ToLowerInvariant();
            s = VersionWord.Replace(s, " ");
            s = VersionNumber.Replace(s, " ");
            s = ArchWord.Replace(s, " ");
            for (int i = 0; i < 3; i++) s = EmptyBrackets.Replace(s, " ");
            s = Spaces.Replace(s, " ").Trim();
            s = s.Trim(' ', '-', '–', '—', ':', ',', ';', '_', '.');
            return s.Length >= 3 ? s : "";
        }

        /// <summary>
        /// La arquitectura que el NOMBRE dice («(x64)», «64-bit», «x86»…), o "". Dos entradas con arquitecturas distintas en el nombre no son
        /// versiones del mismo programa: Visual C++ (x86) y (x64) conviven a propósito. Si una no la dice (Kingston «version 1.1.2.6» y «x64
        /// 1.5.6.5»), sí pueden serlo.
        /// </summary>
        public static string ArchTag(string name)
        {
            string tag = "";
            foreach (System.Text.RegularExpressions.Match m in ArchWord.Matches(name ?? ""))
            {
                string w = m.Value.ToLowerInvariant().Replace(" ", "").Replace("-", "");
                string t = w == "x86" || w == "win32" || w.StartsWith("32", StringComparison.Ordinal) ? "x86" : w == "arm64" ? "arm64" : "x64";
                if (tag.Length > 0 && tag != t) return "";   // «x86 y x64» en el mismo nombre: no dice una sola
                tag = t;
            }
            return tag;
        }

        static bool SameArch(string a, string b)
        {
            string x = ArchTag(a), y = ArchTag(b);
            return x.Length == 0 || y.Length == 0 || x == y;
        }

        /// <summary>El editor sin puntuación ni «Inc.», «Ltd.», «GmbH»…</summary>
        public static string PublisherKey(string publisher)
        {
            if (string.IsNullOrEmpty(publisher)) return "";
            string s = CompanySuffix.Replace(publisher.ToLowerInvariant(), " ");
            var sb = new StringBuilder();
            foreach (char c in s) if (char.IsLetterOrDigit(c)) sb.Append(c);
            return sb.ToString();
        }

        static bool SamePublisher(string a, string b)
        {
            string x = PublisherKey(a), y = PublisherKey(b);
            return x.Length == 0 || y.Length == 0 || x == y || x.StartsWith(y, StringComparison.Ordinal) || y.StartsWith(x, StringComparison.Ordinal);
        }

        // ================================================================== Programas: ¿qué hay detrás de la entrada?

        public enum EntryState { Viva, Huerfana, Desconocida }

        static readonly HashSet<string> HostExes = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "msiexec.exe", "rundll32.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "wscript.exe", "cscript.exe", "explorer.exe", "regsvr32.exe", "mshta.exe"
        };

        /// <summary>La clave de desinstalación es válida para tocar: HKLM/HKCU/HKU …\CurrentVersion\Uninstall\&lt;una sola clave&gt;.</summary>
        public static bool IsUninstallKey(string registryKey)
        {
            if (string.IsNullOrEmpty(registryKey)) return false;
            string sub;
            RegistryHive hive;
            return SplitKey(registryKey, out hive, out sub);
        }

        /// <summary>
        /// «HKLM\SOFTWARE\…\Uninstall\X» → la colmena y la ruta; sólo si termina en …\Uninstall\&lt;X&gt; (una clave, sin «\» ni «..»). HKU sólo
        /// con un SID de usuario (S-1-5-21-…).
        /// </summary>
        public static bool SplitKey(string registryKey, out RegistryHive hive, out string subPath)
        {
            hive = RegistryHive.LocalMachine;
            subPath = null;
            if (string.IsNullOrEmpty(registryKey)) return false;
            string rk = registryKey.Trim();
            string rest;
            if (rk.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase)) { hive = RegistryHive.LocalMachine; rest = rk.Substring(5); }
            else if (rk.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase)) { hive = RegistryHive.CurrentUser; rest = rk.Substring(5); }
            else if (rk.StartsWith(@"HKU\", StringComparison.OrdinalIgnoreCase))
            {
                hive = RegistryHive.Users;
                rest = rk.Substring(4);
                int slash = rest.IndexOf('\\');
                if (slash <= 0) return false;
                string sid = rest.Substring(0, slash);
                if (!Regex.IsMatch(sid, @"^S-1-5-21(-\d+)+$")) return false;
                if (!rest.Substring(slash + 1).StartsWith(UninstallPath + @"\", StringComparison.OrdinalIgnoreCase)) return false;
            }
            else return false;
            string prefix = hive == RegistryHive.Users ? rest.Substring(0, rest.IndexOf('\\') + 1) + UninstallPath + @"\" : UninstallPath + @"\";
            if (!rest.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return false;
            string name = rest.Substring(prefix.Length);
            if (name.Length == 0 || name.IndexOf('\\') >= 0 || name.IndexOf('/') >= 0 || name == "." || name.Contains("..") || name.Trim().Length == 0) return false;
            subPath = rest;
            return true;
        }

        static string Expand(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string p = path.Trim().Trim('"').Trim();
            if (p.IndexOf('%') >= 0)
            {
                try { p = Environment.ExpandEnvironmentVariables(p); } catch { }
                if (p.IndexOf('%') >= 0) return "";
            }
            return p;
        }

        /// <summary>Sólo las variables de entorno (%ProgramFiles%…); las comillas quedan. Si queda alguna sin resolver, "".</summary>
        static string ExpandVars(string text)
        {
            if (string.IsNullOrEmpty(text) || text.IndexOf('%') < 0) return text ?? "";
            string t = text;
            try { t = Environment.ExpandEnvironmentVariables(text); } catch { }
            return Regex.IsMatch(t, @"%[A-Za-z_][A-Za-z0-9_()]*%") ? "" : t;
        }

        /// <summary>DisplayIcon sin el índice del icono («C:\x\a.exe,0» → «C:\x\a.exe»).</summary>
        public static string IconFile(string displayIcon)
        {
            string p = Expand(displayIcon);
            if (p.Length == 0) return "";
            int comma = p.LastIndexOf(',');
            if (comma > 2 && Regex.IsMatch(p.Substring(comma + 1).Trim(), @"^-?\d+$")) p = p.Substring(0, comma).Trim().Trim('"');
            return p;
        }

        /// <summary>El desinstalador propio (no msiexec, rundll32…), o "".</summary>
        public static string UninstallerFile(InstalledProgram p)
        {
            foreach (string cmd in new[] { p.UninstallCommand, p.QuietUninstallCommand, p.UninstallString })
            {
                string exe = ProgramRules.ExeOf(ExpandVars(cmd ?? ""));
                if (exe.Length == 0) continue;
                if (HostExes.Contains(FileNameOf(exe))) continue;
                return exe;
            }
            return "";
        }

        static bool IsMsiEntry(InstalledProgram p)
        {
            if (p.IsWindowsInstaller) return true;
            foreach (string cmd in new[] { p.UninstallCommand, p.QuietUninstallCommand, p.UninstallString })
                if (!string.IsNullOrEmpty(cmd) && cmd.IndexOf("msiexec", StringComparison.OrdinalIgnoreCase) >= 0 && ProgramRules.MsiProductCode(p) != null) return true;
            return false;
        }

        /// <summary>
        /// ¿Hay algo detrás de la entrada? MSI: lo dice Windows Installer (sólo «desconocido» es huérfana; de otra cuenta, no se puede saber).
        /// Otros: huérfana sólo si TODO lo que la entrada nombra (desinstalador, carpeta, icono) falta en un disco fijo que está; si algo
        /// existe, viva; si no nombra nada que se pueda mirar, desconocida.
        /// </summary>
        public static EntryState StateOf(InstalledProgram p, CleanupProbe probe, out string why)
        {
            why = "";
            if (IsMsiEntry(p))
            {
                string code = ProgramRules.MsiProductCode(p);
                if (code == null) { why = "MSI sin código de producto"; return EntryState.Desconocida; }
                if ((p.RegistryKey ?? "").StartsWith(@"HKU\", StringComparison.OrdinalIgnoreCase)) { why = "MSI de otra cuenta"; return EntryState.Desconocida; }
                int? st = probe.MsiState(code);
                if (!st.HasValue) { why = "no se pudo consultar Windows Installer"; return EntryState.Desconocida; }
                if (st.Value == InstallStateUnknown) { why = "Windows Installer ya no tiene registrado el producto " + code; return EntryState.Huerfana; }
                why = "Windows Installer lo tiene registrado";
                return EntryState.Viva;
            }
            var paths = new List<KeyValuePair<string, bool>>();   // ruta, es carpeta
            string un = UninstallerFile(p);
            if (un.Length > 0) paths.Add(new KeyValuePair<string, bool>(un, false));
            string loc = Expand(p.InstallLocation);
            if (loc.Length > 0 && ProgramRules.IsAbsoluteWindowsPath(loc.TrimEnd('\\') + @"\")) paths.Add(new KeyValuePair<string, bool>(loc, true));
            string icon = IconFile(p.DisplayIcon);
            if (icon.Length > 0 && ProgramRules.IsAbsoluteWindowsPath(icon) && !HostExes.Contains(FileNameOf(icon)) && !SafePaths.IsUnderWindows(icon))
                paths.Add(new KeyValuePair<string, bool>(icon, false));
            if (paths.Count == 0) { why = "la entrada no dice dónde está el programa"; return EntryState.Desconocida; }
            var missing = new List<string>();
            foreach (var kv in paths)
            {
                if (!probe.FixedDriveReady(kv.Key)) { why = "está en una unidad que no es un disco fijo disponible (" + kv.Key + ")"; return EntryState.Desconocida; }
                bool exists = kv.Value ? probe.DirectoryExists(kv.Key.TrimEnd('\\')) : probe.FileExists(kv.Key);
                if (exists) { why = "existe " + kv.Key; return EntryState.Viva; }
                if (!probe.CanCheck(kv.Key)) { why = "no se puede comprobar " + kv.Key + " (sin permiso para ver esa carpeta)"; return EntryState.Desconocida; }
                missing.Add(kv.Key);
            }
            why = "ya no existe " + Fmt.JoinY(missing);
            return EntryState.Huerfana;
        }

        static string NormalPath(string p)
        {
            string n = Expand(p);
            n = SafePaths.NormalizePath(n) ?? n;
            return n.TrimEnd('\\').ToLowerInvariant();
        }

        /// <summary>El nombre del archivo de una ruta de Windows (también fuera de Windows, en las pruebas).</summary>
        public static string FileNameOf(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            int i = path.LastIndexOfAny(new[] { '\\', '/' });
            return i >= 0 ? path.Substring(i + 1) : path;
        }

        // ================================================================== Programas: el análisis

        /// <summary>
        /// Las entradas viejas del registro de cada programa. Por cada programa (mismo nombre sin versión ni arquitectura y mismo editor) queda
        /// la entrada VIVA de la versión más nueva. De las demás, de una versión anterior o igual:
        ///  • huérfanas → se pueden borrar («sin nada detrás»);
        ///  • con el mismo desinstalador que la que queda y de una versión anterior → se pueden borrar (la nueva se instaló encima);
        ///  • vivas con lo suyo → sólo se avisa (sigue instalada de verdad).
        /// </summary>
        public static List<CleanupItem> FindPrograms(List<InstalledProgram> programs, CleanupProbe probe)
        {
            var items = new List<CleanupItem>();
            if (programs == null) return items;
            if (probe == null) probe = new CleanupProbe();
            var families = new Dictionary<string, List<InstalledProgram>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var p in programs)
            {
                if (p == null || p.Unregistered || !IsUninstallKey(p.RegistryKey) || VersionUtil.Parse(p.Version) == null) continue;
                string fam = FamilyName(p.Name);
                if (fam.Length == 0) continue;
                // El mismo programa: mismo nombre sin versión y mismo editor (sin «Inc.», «Ltd.»…). Otro editor es otro programa.
                fam += "|" + PublisherKey(p.Publisher);
                List<InstalledProgram> l;
                if (!families.TryGetValue(fam, out l)) { families[fam] = l = new List<InstalledProgram>(); order.Add(fam); }
                l.Add(p);
            }
            foreach (string fam in order)
            {
                var members = families[fam];
                if (members.Count < 2) continue;
                var state = new Dictionary<InstalledProgram, EntryState>();
                var why = new Dictionary<InstalledProgram, string>();
                foreach (var p in members) { string w; state[p] = StateOf(p, probe, out w); why[p] = w; }
                foreach (var p in members)
                {
                    // La que queda para ESTA entrada: la viva más nueva de la misma arquitectura (empate: la del equipo antes que la del usuario).
                    // Si ninguna está viva puede ser un programa borrado a mano: no hay «versión que quedó» y no se toca nada.
                    InstalledProgram keep = null;
                    foreach (var m in members)
                    {
                        if (state[m] != EntryState.Viva || !SameArch(m.Name, p.Name)) continue;
                        if (keep == null) { keep = m; continue; }
                        int c = VersionUtil.Compare(m.Version, keep.Version) ?? 0;
                        if (c > 0 || (c == 0 && m.RegistryKey.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase) && !keep.RegistryKey.StartsWith("HKLM", StringComparison.OrdinalIgnoreCase))) keep = m;
                    }
                    if (keep == null || ReferenceEquals(p, keep) || !SamePublisher(p.Publisher, keep.Publisher)) continue;
                    int cmp = VersionUtil.Compare(keep.Version, p.Version) ?? 0;
                    if (cmp < 0) continue;    // más nueva que la que queda (no viva): no se toca
                    var it = NewProgramItem(p, keep);
                    string pUn = UninstallerFile(p);
                    if (state[p] == EntryState.Huerfana)
                    {
                        it.CanDelete = true;
                        it.Rule = "huerfana";
                        it.Reason = (cmp == 0 ? "Entrada repetida de la misma versión" : "Entrada de una versión anterior") + " sin nada detrás: " + why[p] + ".";
                    }
                    else if (cmp > 0 && SharesUninstaller(p, keep))
                    {
                        it.CanDelete = true;
                        it.Rule = "mismo-desinstalador";
                        it.Reason = "La versión " + keep.Version + " se instaló encima: esta entrada de la " + p.Version + " usa el mismo desinstalador (" + pUn +
                                    ") y desinstalaría la versión nueva.";
                    }
                    else if (state[p] == EntryState.Viva && cmp > 0)
                    {
                        it.CanDelete = false;
                        it.Rule = "instalada";
                        it.Reason = "No se toca: esta copia vieja sigue instalada (" + why[p] + "). Si ya no la usás, desinstalala desde Configuración › Aplicaciones.";
                    }
                    else continue;
                    it.Selected = it.CanDelete;
                    items.Add(it);
                }
            }
            return items;
        }

        /// <summary>
        /// La vieja usa el MISMO desinstalador que la nueva: el mismo ejecutable (que no es de Windows) y además la misma línea de comandos
        /// o la misma carpeta de instalación. Un desinstalador compartido que recibe el producto como argumento («/product=A») no cuenta.
        /// </summary>
        public static bool SharesUninstaller(InstalledProgram old, InstalledProgram keep)
        {
            string a = UninstallerFile(old), b = UninstallerFile(keep);
            if (a.Length == 0 || b.Length == 0 || NormalPath(a) != NormalPath(b) || SafePaths.IsUnderWindows(a)) return false;
            string ca = CommandKey(old.UninstallCommand), cb = CommandKey(keep.UninstallCommand);
            if (ca.Length > 0 && ca == cb) return true;
            string la = Expand(old.InstallLocation), lb = Expand(keep.InstallLocation);
            return la.Length > 0 && lb.Length > 0 && NormalPath(la) == NormalPath(lb);
        }

        static string CommandKey(string command)
        {
            string c = ExpandVars(command ?? "").Trim().ToLowerInvariant();
            return Spaces.Replace(c, " ");
        }

        static CleanupItem NewProgramItem(InstalledProgram p, InstalledProgram keep)
        {
            var it = new CleanupItem();
            it.Kind = CleanupKind.Programa;
            it.Name = p.Name ?? "";
            it.Publisher = p.Publisher ?? "";
            it.OldVersion = p.Version ?? "";
            it.KeepVersion = keep.Version ?? "";
            it.Where = p.RegistryKey + (IsWow32(p) ? " (32 bits)" : "");
            it.Program = p;
            it.Keep = keep;
            return it;
        }

        static bool IsWow32(InstalledProgram p)
        {
            return p.RegistryKey.StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase) && string.Equals(p.Architecture, "x86", StringComparison.OrdinalIgnoreCase) && Environment.Is64BitOperatingSystem;
        }

        // ================================================================== Controladores

        static readonly Regex OemInf = new Regex(@"^oem\d{1,5}\.inf$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        public static bool IsOemInf(string name) { return !string.IsNullOrEmpty(name) && OemInf.IsMatch(name.Trim()); }

        /// <summary>
        /// Qué paquetes son «el mismo controlador»: el mismo .inf original, del mismo proveedor y la misma clase. Los de pantalla (AMD cambia
        /// el nombre del .inf en cada versión: u0383047.inf, u0391234.inf…) se agrupan por proveedor.
        /// </summary>
        public static string DriverGroup(DriverPackage d)
        {
            string cls = (d.ClassName ?? "").Trim().ToLowerInvariant();
            string prov = (d.Provider ?? "").Trim().ToLowerInvariant();
            if (cls == "display") return "display|" + prov;
            return (d.Original ?? "").Trim().ToLowerInvariant() + "|" + prov + "|" + cls;
        }

        static readonly HashSet<string> SkippedClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "printer", "printers", "printqueue" };

        /// <summary>
        /// Paquetes viejos que sobran: del mismo controlador hay uno más nuevo, y a este no lo usa ningún dispositivo. Nunca: los que vienen
        /// con Windows, los necesarios para arrancar ni los de impresoras (la cola de impresión los usa sin ser un dispositivo).
        /// </summary>
        public static List<CleanupItem> FindDrivers(List<DriverPackage> packages, ICollection<string> inUse)
        {
            var items = new List<CleanupItem>();
            if (packages == null) return items;
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (inUse != null) foreach (string s in inUse) if (!string.IsNullOrEmpty(s)) used.Add(FileNameOf(s.Trim()));
            var groups = new Dictionary<string, List<DriverPackage>>(StringComparer.Ordinal);
            var order = new List<string>();
            foreach (var d in packages)
            {
                if (d == null || !IsOemInf(d.Published) || d.Inbox || VersionUtil.Parse(d.Version) == null) continue;
                if (d.Original.Length == 0 && !string.Equals(d.ClassName, "Display", StringComparison.OrdinalIgnoreCase)) continue;
                string g = DriverGroup(d);
                List<DriverPackage> l;
                if (!groups.TryGetValue(g, out l)) { groups[g] = l = new List<DriverPackage>(); order.Add(g); }
                l.Add(d);
            }
            foreach (string g in order)
            {
                var list = groups[g];
                if (list.Count < 2) continue;
                DriverPackage newest = null;
                foreach (var d in list) if (newest == null || NewerDriver(d, newest)) newest = d;
                foreach (var d in list)
                {
                    if (ReferenceEquals(d, newest)) continue;
                    var it = new CleanupItem();
                    it.Kind = CleanupKind.Controlador;
                    it.Name = DriverTitle(d);
                    it.Publisher = d.Provider;
                    it.OldVersion = d.Version;
                    it.KeepVersion = newest.Version;
                    it.Where = d.Published + (d.Original.Length > 0 ? " (" + d.Original + ")" : "");
                    it.Package = d;
                    it.Group = g;
                    bool same = (VersionUtil.Compare(d.Version, newest.Version) ?? 0) == 0;
                    if (used.Contains(d.Published)) { it.Reason = "No se toca: lo usa un dispositivo del equipo."; it.CanDelete = false; }
                    else if (d.BootCritical) { it.Reason = "No se toca: Windows lo marca como necesario para arrancar."; it.CanDelete = false; }
                    else if (SkippedClasses.Contains(d.ClassName ?? "")) { it.Reason = "No se toca: es de una impresora (lo usa la cola de impresión)."; it.CanDelete = false; }
                    else
                    {
                        it.CanDelete = true;
                        it.Reason = (same ? "Copia repetida de la misma versión" : "Versión anterior del controlador") + ", sin uso: el equipo usa la " + newest.Version +
                                    " (" + newest.Published + "). Después ya no se puede «Revertir al controlador anterior» a esta versión.";
                    }
                    it.Selected = it.CanDelete;
                    items.Add(it);
                }
            }
            return items;
        }

        static bool NewerDriver(DriverPackage a, DriverPackage b)
        {
            int c = VersionUtil.Compare(a.Version, b.Version) ?? 0;
            if (c != 0) return c > 0;
            if (a.Date.HasValue && b.Date.HasValue && a.Date.Value != b.Date.Value) return a.Date.Value > b.Date.Value;
            return OemNumber(a.Published) > OemNumber(b.Published);   // el publicado después
        }

        static int OemNumber(string inf)
        {
            var m = Regex.Match(inf ?? "", @"\d+");
            int n;
            return m.Success && int.TryParse(m.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) ? n : 0;
        }

        static string DriverTitle(DriverPackage d)
        {
            string cls = ClassText(d.ClassName);
            return (d.Provider.Length > 0 ? d.Provider : "Controlador") + (cls.Length > 0 ? " — " + cls : "") + (d.Original.Length > 0 ? " (" + d.Original + ")" : "");
        }

        static string ClassText(string cls)
        {
            switch ((cls ?? "").ToLowerInvariant())
            {
                case "display": return "pantalla";
                case "net": return "red";
                case "media": return "sonido";
                case "bluetooth": return "Bluetooth";
                case "system": return "sistema";
                case "usb": return "USB";
                case "hdc": case "scsiadapter": return "almacenamiento";
                case "camera": case "image": return "cámara";
                case "hidclass": case "mouse": case "keyboard": return "entrada";
                case "extension": return "extensión";
                case "softwarecomponent": return "componente";
                case "firmware": return "firmware";
                default: return cls ?? "";
            }
        }

        /// <summary>La lista que devuelve el guion de Get-WindowsDriver (JSON con P, O, R, C, V, D, B, I).</summary>
        public static List<DriverPackage> ParseDriverJson(string json)
        {
            var list = new List<DriverPackage>();
            if (string.IsNullOrEmpty(json)) return list;
            object root = Json.Parse(InventoryLoader.ExtractJson(json));
            var items = root as List<object>;
            if (items == null) { items = new List<object>(); if (root != null) items.Add(root); }
            foreach (object o in items)
            {
                var d = new DriverPackage();
                d.Published = (Json.Str(o, "P") ?? "").Trim();
                string orig = (Json.Str(o, "O") ?? "").Trim();
                d.Original = orig.Length == 0 ? "" : orig.Substring(orig.LastIndexOfAny(new[] { '\\', '/' }) + 1);
                d.Provider = (Json.Str(o, "R") ?? "").Trim();
                d.ClassName = (Json.Str(o, "C") ?? "").Trim();
                d.Version = (Json.Str(o, "V") ?? "").Trim();
                DateTime dt;
                if (DateTime.TryParseExact(Json.Str(o, "D") ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt)) d.Date = dt;
                d.BootCritical = Json.Str(o, "B") == "true";
                d.Inbox = Json.Str(o, "I") == "true";
                if (d.Published.Length > 0) list.Add(d);
            }
            return list;
        }

        static readonly Regex PnpVersion = new Regex(@"^(?<d>\d{1,4}[/.\-]\d{1,2}[/.\-]\d{1,4})\s+(?<v>\d+(?:\.\d+){1,3})\s*$", RegexOptions.CultureInvariant);
        static readonly Regex ClassGuid = new Regex(@"^\{[0-9a-fA-F\-]{36}\}$", RegexOptions.CultureInvariant);

        /// <summary>
        /// «pnputil /enum-drivers», en cualquier idioma: cada bloque tiene «Nombre publicado», «Nombre original», «Proveedor», «Clase»,
        /// «GUID de clase», «Versión» («fecha versión») y «Firmante», en ese orden. Se reconocen por el valor, no por la etiqueta.
        /// </summary>
        public static List<DriverPackage> ParsePnputil(string output)
        {
            var list = new List<DriverPackage>();
            if (string.IsNullOrEmpty(output)) return list;
            var values = new List<string>();
            foreach (string raw in (output.Replace("\r", "") + "\n\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0)
                {
                    var d = FromPnpBlock(values);
                    if (d != null) list.Add(d);
                    values.Clear();
                    continue;
                }
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                values.Add(line.Substring(colon + 1).Trim());
            }
            return list;
        }

        static DriverPackage FromPnpBlock(List<string> v)
        {
            int pub = v.FindIndex(delegate(string s) { return IsOemInf(s); });
            if (pub < 0 || pub + 3 >= v.Count) return null;
            var d = new DriverPackage();
            d.Published = v[pub];
            if (!v[pub + 1].EndsWith(".inf", StringComparison.OrdinalIgnoreCase)) return null;
            d.Original = v[pub + 1];
            d.Provider = v[pub + 2];
            d.ClassName = ClassGuid.IsMatch(v[pub + 3]) ? "" : v[pub + 3];
            // La clase viene traducida («Adaptadores de pantalla»); por su GUID se reconocen las que tienen reglas propias.
            foreach (string x in v)
            {
                if (!ClassGuid.IsMatch(x)) continue;
                string g = x.Trim('{', '}').ToLowerInvariant();
                if (g == "4d36e968-e325-11ce-bfc1-08002be10318") d.ClassName = "Display";
                else if (g == "4d36e979-e325-11ce-bfc1-08002be10318") d.ClassName = "Printer";
                else if (g == "1ed2bbf9-11f0-4084-b21f-ad83a8e6dcdc") d.ClassName = "PrintQueue";
                break;
            }
            for (int i = pub + 3; i < v.Count; i++)
            {
                var m = PnpVersion.Match(v[i]);
                if (!m.Success) continue;
                d.Version = m.Groups["v"].Value;
                break;
            }
            return d.Version.Length > 0 ? d : null;
        }

        /// <summary>Sólo para las pruebas: la lista de paquetes (en vez de Get-WindowsDriver / pnputil).</summary>
        internal static Func<List<DriverPackage>> DriverPackagesForTests;
        /// <summary>Sólo para las pruebas: los programas del registro (en vez de leerlos).</summary>
        internal static Func<List<InstalledProgram>> ProgramsForTests;
        /// <summary>Sólo para las pruebas: los .inf en uso por algún dispositivo.</summary>
        internal static Func<List<string>> InUseForTests;

        const string DriverScript =
            "$r = @(Get-WindowsDriver -Online -ErrorAction Stop | ForEach-Object { [pscustomobject]@{P=$_.Driver;O=$_.OriginalFileName;R=$_.ProviderName;" +
            "C=$_.ClassName;V=\"$($_.Version)\";D=$(if ($_.Date) { $_.Date.ToString('yyyy-MM-dd') } else { '' });B=[bool]$_.BootCritical;I=[bool]$_.Inbox} });" +
            "if ($r.Count -eq 0) { '[]' } else { ConvertTo-Json -InputObject $r -Compress -Depth 2 }";

        /// <summary>Los paquetes del almacén de controladores: Get-WindowsDriver y, si falla, pnputil.</summary>
        public static List<DriverPackage> LoadDriverPackages(out string error)
        {
            error = null;
            if (DriverPackagesForTests != null) return DriverPackagesForTests();
            var r = ProcessRunner.PowerShell(DriverScript, 180000);
            if (r.Ok && r.Out.Trim().Length > 0)
            {
                try { return ParseDriverJson(r.Out); }
                catch (Exception ex) { Log.Warn("Get-WindowsDriver: salida inválida: " + ex.Message); }
            }
            else Log.Warn("Get-WindowsDriver falló (" + (r.Err.Trim().Length > 0 ? Fmt.Truncate(r.Err.Trim(), 200) : r.Describe()) + "); se usa pnputil.");
            var p = ProcessRunner.Run(ProcessRunner.SystemExe("pnputil.exe"), Environment.OSVersion.Version.Major >= 10 ? "/enum-drivers" : "-e", 120000, ProcessRunner.OemEncoding);
            if (!p.Ok) { error = "No se pudo leer el almacén de controladores (" + p.Describe() + ")."; return new List<DriverPackage>(); }
            return ParsePnputil(p.Out);
        }

        static List<string> InfsInUse(UpdateContext ctx)
        {
            if (InUseForTests != null) return InUseForTests();
            var l = new List<string>();
            foreach (var d in InventoryLoader.EnsureDrivers(ctx)) if (!string.IsNullOrEmpty(d.InfName)) l.Add(d.InfName);
            return l;
        }

        /// <summary>Los paquetes publicados ahora (los oemNN.inf de %windir%\INF): antes y después de instalar se sabe qué controladores entraron.</summary>
        public static HashSet<string> PublishedInfs()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (PublishedInfsForTests != null) { foreach (string s in PublishedInfsForTests()) set.Add(s); return set; }
            try
            {
                string dir = Path.Combine(SafePaths.Windows, "INF");
                if (Directory.Exists(dir))
                    foreach (string f in Directory.GetFiles(dir, "oem*.inf"))
                    {
                        string n = Path.GetFileName(f);
                        if (IsOemInf(n)) set.Add(n);
                    }
            }
            catch (Exception ex) { Log.Info("No se pudo listar %windir%\\INF: " + ex.Message); }
            return set;
        }

        internal static Func<List<string>> PublishedInfsForTests;

        // ================================================================== Análisis completo

        /// <summary>Todo lo que sobra en este equipo (programas y controladores).</summary>
        public static CleanupScan Analyze(UpdateContext ctx, bool programs, bool drivers)
        {
            var scan = new CleanupScan();
            if (programs)
            {
                ctx.Report("Limpieza del registro: revisando las entradas de los programas…");
                var list = ProgramsForTests != null ? ProgramsForTests() : InventoryLoader.ReadProgramsNow(ctx.Os != null ? ctx.Os.NativeArchitecture : null);
                if (ProgramsForTests == null) list.AddRange(OtherUsersPrograms());
                scan.Items.AddRange(FindPrograms(list, Probe));
            }
            if (drivers)
            {
                if (!ctx.IsAdmin && DriverPackagesForTests == null) scan.Notes.Add("Los controladores sólo se revisan con Actualizador como administrador.");
                else
                {
                    ctx.Report("Limpieza del registro: revisando el almacén de controladores…");
                    // Qué usa cada dispositivo AHORA (después de instalar puede haber cambiado).
                    if (InUseForTests == null) lock (ctx.Drivers) ctx.DriversLoaded = false;
                    string err;
                    var pkgs = LoadDriverPackages(out err);
                    if (err != null) scan.Notes.Add(err);
                    else { scan.Packages.AddRange(pkgs); scan.Items.AddRange(FindDrivers(pkgs, InfsInUse(ctx))); }
                }
            }
            scan.Items.Sort(delegate(CleanupItem a, CleanupItem b)
            {
                int c = b.CanDelete.CompareTo(a.CanDelete);
                if (c != 0) return c;
                c = a.Kind.CompareTo(b.Kind);
                return c != 0 ? c : string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase);
            });
            return scan;
        }

        /// <summary>Probador de archivos de verdad (las pruebas lo reemplazan).</summary>
        internal static CleanupProbe Probe = new CleanupProbe();

        static List<InstalledProgram> OtherUsersPrograms()
        {
            var list = new List<InstalledProgram>();
            try
            {
                // Las cuentas con sesión abierta (el inventario de la búsqueda las lee igual).
                string current = null;
                try { using (var id = System.Security.Principal.WindowsIdentity.GetCurrent()) current = id.User == null ? null : id.User.Value; } catch { }
                using (var users = Reg.Open(RegistryHive.Users, ""))
                    foreach (string sid in Reg.SubKeys(users))
                    {
                        if (!sid.StartsWith("S-1-5-21-", StringComparison.Ordinal) || sid.EndsWith("_Classes", StringComparison.OrdinalIgnoreCase)) continue;
                        if (string.Equals(sid, current, StringComparison.OrdinalIgnoreCase)) continue;
                        using (var k = Reg.Open(RegistryHive.Users, sid + @"\" + UninstallPath))
                            foreach (string name in Reg.SubKeys(k))
                                using (var e = k.OpenSubKey(name, false))
                                {
                                    var p = ReadEntry(e, @"HKU\" + sid + @"\" + UninstallPath + @"\" + name, "");
                                    if (p != null) list.Add(p);
                                }
                    }
            }
            catch (Exception ex) { Log.Info("Programas de otras cuentas: " + ex.Message); }
            return list;
        }

        static InstalledProgram ReadEntry(RegistryKey k, string path, string arch)
        {
            if (k == null) return null;
            string display = Reg.Str(k, "DisplayName");
            if (string.IsNullOrEmpty(display) || (Reg.Long(k, "SystemComponent") ?? 0) == 1 || !string.IsNullOrEmpty(Reg.Str(k, "ParentKeyName"))) return null;
            var p = new InstalledProgram();
            p.Name = Native.ResolveIndirect(display).Trim();
            p.Version = Reg.Str(k, "DisplayVersion") ?? "";
            p.Publisher = Reg.Str(k, "Publisher") ?? "";
            p.InstallLocation = (Reg.Str(k, "InstallLocation") ?? "").Trim('"');
            p.UninstallCommand = Reg.Str(k, "UninstallString") ?? "";
            p.QuietUninstallCommand = Reg.Str(k, "QuietUninstallString") ?? "";
            p.UninstallString = p.QuietUninstallCommand.Length > 0 ? p.QuietUninstallCommand : p.UninstallCommand;
            p.DisplayIcon = Reg.Str(k, "DisplayIcon") ?? "";
            p.IsWindowsInstaller = (Reg.Long(k, "WindowsInstaller") ?? 0) == 1;
            p.Architecture = arch;
            p.RegistryKey = path;
            return p;
        }

        // ================================================================== Lo que se actualizó

        /// <summary>
        /// Sólo lo que corresponde a lo que se acaba de actualizar: programas cuyo nombre (sin versión) es el de una fila actualizada, y
        /// controladores del mismo grupo que un paquete que entró durante la instalación (<paramref name="newInfs"/>).
        /// </summary>
        public static List<CleanupItem> ForUpdated(List<CleanupItem> all, IEnumerable<UpdateCandidate> updated, ICollection<string> newInfs, List<DriverPackage> packages)
        {
            var result = new List<CleanupItem>();
            if (all == null) return result;
            var names = new List<string>();
            if (updated != null)
                foreach (var c in updated)
                {
                    if (c == null || c.Kind != UpdateKind.Programa) continue;
                    if (c.Status != UpdateStatus.Instalada && c.Status != UpdateStatus.RequiereReinicio) continue;
                    string f = FamilyName(c.Name);
                    if (f.Length > 0) names.Add(f);
                }
            var groups = new HashSet<string>(StringComparer.Ordinal);
            if (newInfs != null && packages != null)
                foreach (var d in packages) if (newInfs.Contains(d.Published)) groups.Add(DriverGroup(d));
            foreach (var it in all)
            {
                if (it.Kind == CleanupKind.Programa)
                {
                    string a = FamilyName(it.Name), b = it.Keep != null ? FamilyName(it.Keep.Name) : "";
                    foreach (string n in names)
                        if (SameFamily(a, n) || SameFamily(b, n)) { result.Add(it); break; }
                }
                else if (groups.Contains(it.Group)) result.Add(it);
            }
            return result;
        }

        /// <summary>
        /// Al terminar de instalar (casilla «Limpiar el registro al terminar» o «actualizar --limpiar-registro»): las entradas viejas de los
        /// programas que se actualizaron bien y los paquetes viejos de los controladores que entraron en esta tanda. Sin punto de restauración
        /// propio (ya se creó antes de instalar). null si no había nada que revisar.
        /// </summary>
        public static CleanupOutcome AfterInstall(UpdateContext ctx, List<UpdateCandidate> attempted, HashSet<string> infsBefore)
        {
            if (ctx == null || attempted == null) return null;
            if (!Policy.Current.AllowRegistryCleanup) { ctx.Report("Limpieza del registro: la política de la empresa no la permite."); return null; }
            bool programs = false;
            foreach (var c in attempted)
                if (c != null && c.Kind == UpdateKind.Programa && (c.Status == UpdateStatus.Instalada || c.Status == UpdateStatus.RequiereReinicio)) { programs = true; break; }
            var newInfs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (infsBefore != null) foreach (string s in PublishedInfs()) if (!infsBefore.Contains(s)) newInfs.Add(s);
            bool drivers = newInfs.Count > 0 && (ctx.IsAdmin || DriverPackagesForTests != null);
            if (!programs && !drivers) return null;
            var scan = Analyze(ctx, programs, drivers);
            var mine = ForUpdated(scan.Items, attempted, newInfs, scan.Packages);
            mine.RemoveAll(delegate(CleanupItem i) { return !i.CanDelete; });
            if (mine.Count == 0) { ctx.Report("Limpieza del registro: lo que se actualizó no dejó entradas viejas."); return new CleanupOutcome(); }
            foreach (var i in mine) i.Selected = true;
            var outcome = Clean(ctx, mine, false, null);
            InventoryLoader.Invalidate(ctx);
            ctx.Report("Limpieza del registro: " + outcome.Text());
            return outcome;
        }

        static bool SameFamily(string a, string b)
        {
            if (a.Length == 0 || b.Length == 0) return false;
            if (a == b) return true;
            // «mozilla firefox (es-ar)» y «mozilla firefox»: uno empieza con el otro, completo hasta un espacio o paréntesis.
            string lo = a.Length < b.Length ? a : b, hi = a.Length < b.Length ? b : a;
            return lo.Length >= 4 && hi.StartsWith(lo, StringComparison.Ordinal) && (hi[lo.Length] == ' ' || hi[lo.Length] == '(');
        }

        // ================================================================== Borrar

        /// <summary>Sólo para las pruebas: en vez de exportar con reg.exe, borrar del registro o ejecutar pnputil.</summary>
        internal static Func<CleanupItem, string, bool> ExportForTests;
        internal static Func<CleanupItem, bool> DeleteKeyForTests;
        internal static Func<string, ProcResult> PnputilForTests;
        internal static Func<CleanupItem, bool> StillThereForTests;

        /// <summary>Carpeta de los respaldos: respaldos-registro en la carpeta de datos de este equipo.</summary>
        public static string BackupRoot { get { return BackupRootForTests ?? Path.Combine(AppInfo.MachineDataDirectory, "respaldos-registro"); } }
        internal static string BackupRootForTests;

        /// <summary>
        /// Borra lo marcado que se puede borrar. Cada programa: se vuelve a comprobar que la entrada sigue igual y sigue sobrando, se guarda
        /// un .reg y recién ahí se borra la clave. Cada controlador: pnputil sin forzar. Todo queda en el registro de cambios y en el Visor de
        /// eventos.
        /// </summary>
        public static CleanupOutcome Clean(UpdateContext ctx, List<CleanupItem> items, bool restorePoint, Action<CleanupItem> onItem)
        {
            var outcome = new CleanupOutcome();
            var todo = new List<CleanupItem>();
            if (items != null) foreach (var i in items) if (i.CanDelete && i.Selected && !i.Done) todo.Add(i);
            if (todo.Count == 0) return outcome;
            var policy = Policy.Current;
            if (!policy.AllowRegistryCleanup)
            {
                foreach (var i in todo) { i.Failed = true; i.Result = "La política de la empresa no permite limpiar el registro."; outcome.Failed++; Notify(onItem, i); }
                return outcome;
            }
            if (restorePoint || policy.RequireRestorePoint) UpdateManager.CreateRestorePoint(ctx, AppInfo.Name + ": limpieza del registro");
            string folder = null;
            foreach (var it in todo)
            {
                if (ctx.CancelRequested) break;
                try
                {
                    if (it.Kind == CleanupKind.Programa)
                    {
                        if (folder == null) folder = NewBackupFolder();
                        CleanProgram(ctx, it, folder);
                    }
                    else CleanDriver(ctx, it);
                }
                catch (Exception ex) { it.Failed = true; it.Result = "Error: " + ex.Message; Log.Warn("Limpieza de " + it.Where + ": " + ex.Message); }
                if (it.Done) outcome.Deleted++;
                else if (it.Failed) outcome.Failed++;
                else outcome.Skipped++;
                Audit(it);
                Notify(onItem, it);
            }
            if (folder != null)
            {
                if (todo.Exists(delegate(CleanupItem i) { return i.BackupFile.Length > 0; }))
                {
                    outcome.BackupFolder = folder;
                    WriteReadme(folder, todo);
                }
                else try { Directory.Delete(folder, true); } catch { }   // no se respaldó nada: no queda una carpeta vacía
            }
            var fin = new Dictionary<string, object>();
            fin["borradas"] = outcome.Deleted;
            fin["fallidas"] = outcome.Failed;
            fin["sinTocar"] = outcome.Skipped;
            fin["respaldo"] = outcome.BackupFolder;
            AuditTrail.Write("limpieza-registro-fin", fin, EventLogWriter.Ids.RegistryCleaned, outcome.Failed > 0 ? EventLogWriter.Level.Warning : EventLogWriter.Level.Information,
                             "Limpieza del registro: " + outcome.Text());
            return outcome;
        }

        static void Notify(Action<CleanupItem> onItem, CleanupItem it)
        {
            if (onItem == null) return;
            try { onItem(it); } catch (Exception ex) { Log.Quiet("Aviso de limpieza", ex); }
        }

        static void Audit(CleanupItem it)
        {
            var d = new Dictionary<string, object>();
            d["tipo"] = it.KindText;
            d["nombre"] = it.Name;
            d["version"] = it.OldVersion;
            d["queda"] = it.KeepVersion;
            d["donde"] = it.Where;
            d["resultado"] = it.Done ? "borrada" : it.Failed ? "error" : "sin tocar";
            d["detalle"] = it.Result;
            if (it.BackupFile.Length > 0) d["respaldo"] = it.BackupFile;
            AuditTrail.Write("limpieza-registro", d, 0, EventLogWriter.Level.Information, null);
        }

        static string NewBackupFolder()
        {
            string dir = Path.Combine(BackupRoot, DateTime.Now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture));
            if (!SafePaths.EnsureDataDirectory(BackupRoot) || !SafePaths.SafeForElevatedWrite(BackupRoot))
                throw new IOException("la carpeta de respaldos " + BackupRoot + " no es segura (contiene un enlace)");
            Directory.CreateDirectory(dir);
            return dir;
        }

        static void WriteReadme(string folder, List<CleanupItem> items)
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("Respaldo de la limpieza del registro de ").Append(AppInfo.Name).Append(" — ").Append(DateTime.Now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)).Append("\r\n\r\n");
                sb.Append("Cada archivo .reg es una entrada de «Aplicaciones instaladas» que se borró. Para volver a ponerla: doble clic en el .reg y «Sí».\r\n");
                sb.Append("Los controladores que se borraron no tienen respaldo acá: se reinstalan desde Windows Update o la página del fabricante.\r\n\r\n");
                foreach (var it in items)
                {
                    if (!it.Done) continue;
                    sb.Append(it.KindText).Append(": ").Append(it.Name).Append(" ").Append(it.OldVersion).Append(" (queda la ").Append(it.KeepVersion).Append(")\r\n");
                    sb.Append("    ").Append(it.Where).Append(it.BackupFile.Length > 0 ? "\r\n    " + Path.GetFileName(it.BackupFile) : "").Append("\r\n");
                }
                File.WriteAllText(Path.Combine(folder, "LEEME.txt"), sb.ToString(), new UTF8Encoding(true));
            }
            catch (Exception ex) { Log.Warn("No se pudo escribir el LEEME del respaldo: " + ex.Message); }
        }

        static void CleanProgram(UpdateContext ctx, CleanupItem it, string folder)
        {
            var p = it.Program;
            RegistryHive hive;
            string sub;
            if (p == null || !SplitKey(p.RegistryKey, out hive, out sub)) { it.Failed = true; it.Result = "Clave del registro no válida."; return; }
            if (hive != RegistryHive.CurrentUser && !ctx.IsAdmin && DeleteKeyForTests == null) { it.Failed = true; it.Result = "Hace falta Actualizador como administrador."; return; }
            ctx.Report("Limpiando «" + it.Name + " " + it.OldVersion + "»…");
            // 1) ¿Sigue igual y sigue sobrando? (entre el análisis y ahora pudo cambiar: se reinstaló, se desinstaló la nueva…)
            string why;
            if (!StillRedundant(it, out why)) { it.Result = "No se tocó: " + why; return; }
            // 2) Respaldo.
            string file = Path.Combine(folder, BackupName(it));
            for (int n = 2; File.Exists(file) && n < 100; n++) file = Path.Combine(folder, Path.GetFileNameWithoutExtension(BackupName(it)) + " (" + n + ").reg");
            bool exported = ExportForTests != null ? ExportForTests(it, file) : ExportKey(p, hive, sub, file);
            if (!exported) { it.Failed = true; it.Result = "No se borró: no se pudo guardar el respaldo de la clave."; return; }
            it.BackupFile = file;
            // 3) Borrar.
            bool deleted = DeleteKeyForTests != null ? DeleteKeyForTests(it) : DeleteKey(p, hive, sub);
            if (!deleted) { it.Failed = true; it.Result = "No se pudo borrar la clave (el respaldo quedó en " + file + ")."; return; }
            it.Done = true;
            it.Result = "Entrada borrada (respaldo: " + Path.GetFileName(file) + ").";
            Log.Info("Limpieza del registro: se borró " + p.RegistryKey + " («" + it.Name + "» " + it.OldVersion + "; queda la " + it.KeepVersion + "). Respaldo: " + file);
        }

        /// <summary>
        /// Justo antes de borrar: la entrada vieja sigue con el mismo nombre, versión y desinstalador, la que queda sigue viva, y la regla que
        /// la hizo sobrar se sigue cumpliendo.
        /// </summary>
        static bool StillRedundant(CleanupItem it, out string why)
        {
            why = "";
            if (StillThereForTests != null) { if (StillThereForTests(it)) return true; why = "cambió desde el análisis"; return false; }
            var now = ReadNow(it.Program);
            if (now == null) { why = "la entrada ya no está"; return false; }
            if (now.Name != it.Program.Name || now.Version != it.Program.Version || now.UninstallCommand != it.Program.UninstallCommand)
            { why = "la entrada cambió desde el análisis"; return false; }
            var keep = ReadNow(it.Keep);
            if (keep == null || keep.Version != it.Keep.Version) { why = "la versión que quedaba (" + it.KeepVersion + ") cambió o ya no está"; return false; }
            string w;
            if (StateOf(keep, Probe, out w) != EntryState.Viva) { why = "la versión " + it.KeepVersion + " ya no está instalada"; return false; }
            if (it.Rule == "huerfana" && StateOf(now, Probe, out w) != EntryState.Huerfana) { why = "ahora " + w; return false; }
            if (it.Rule == "mismo-desinstalador" && !SharesUninstaller(now, keep)) { why = "ya no comparte el desinstalador"; return false; }
            return true;
        }

        static RegistryView ViewOf(InstalledProgram p, RegistryHive hive)
        {
            if (hive == RegistryHive.LocalMachine && Environment.Is64BitOperatingSystem && string.Equals(p.Architecture, "x86", StringComparison.OrdinalIgnoreCase))
                return RegistryView.Registry32;
            return Reg.Native;
        }

        static InstalledProgram ReadNow(InstalledProgram p)
        {
            RegistryHive hive;
            string sub;
            if (p == null || !SplitKey(p.RegistryKey, out hive, out sub)) return null;
            using (var k = Reg.Open(hive, sub, ViewOf(p, hive)))
            {
                var n = ReadEntry(k, p.RegistryKey, p.Architecture);
                return n;
            }
        }

        static string BackupName(CleanupItem it)
        {
            var sb = new StringBuilder();
            foreach (char c in Fmt.SafeFileName(it.Name + " " + it.OldVersion))
                sb.Append("\\/:*?\"<>|".IndexOf(c) >= 0 || char.IsControl(c) ? '_' : c);
            string name = sb.ToString().Trim().TrimEnd('.');
            if (name.Length > 80) name = name.Substring(0, 80).Trim();
            if (name.Length == 0) name = "entrada";
            return name + ".reg";
        }

        static bool ExportKey(InstalledProgram p, RegistryHive hive, string sub, string file)
        {
            string root = hive == RegistryHive.LocalMachine ? "HKLM" : hive == RegistryHive.CurrentUser ? "HKCU" : "HKU";
            string view = hive == RegistryHive.LocalMachine && Environment.Is64BitOperatingSystem ? (ViewOf(p, hive) == RegistryView.Registry32 ? " /reg:32" : " /reg:64") : "";
            var r = ProcessRunner.Run(ProcessRunner.SystemExe("reg.exe"), "export " + ProcessRunner.QuoteArg(root + @"\" + sub) + " " + ProcessRunner.QuoteArg(file) + " /y" + view, 30000);
            if (!r.Ok) { Log.Warn("reg export " + root + @"\" + sub + ": " + r.Describe() + " " + Fmt.Truncate((r.Err + " " + r.Out).Trim(), 200)); return false; }
            try { return File.Exists(file) && new FileInfo(file).Length > 20; } catch { return false; }
        }

        static bool DeleteKey(InstalledProgram p, RegistryHive hive, string sub)
        {
            int cut = sub.LastIndexOf('\\');
            string parentPath = sub.Substring(0, cut), name = sub.Substring(cut + 1);
            using (var baseKey = RegistryKey.OpenBaseKey(hive, ViewOf(p, hive)))
            using (var parent = baseKey.OpenSubKey(parentPath, true))
            {
                if (parent == null) return false;
                parent.DeleteSubKeyTree(name, false);
            }
            using (var check = Reg.Open(hive, sub, ViewOf(p, hive))) return check == null;
        }

        static void CleanDriver(UpdateContext ctx, CleanupItem it)
        {
            var d = it.Package;
            if (d == null || !IsOemInf(d.Published)) { it.Failed = true; it.Result = "Paquete no válido."; return; }
            if (!ctx.IsAdmin && PnputilForTests == null) { it.Failed = true; it.Result = "Hace falta Actualizador como administrador."; return; }
            ctx.Report("Quitando el controlador viejo " + d.Published + " (" + it.Name + " " + it.OldVersion + ")…");
            if (PnputilForTests == null && !PublishedInfs().Contains(d.Published)) { it.Result = "No se tocó: el paquete ya no está."; return; }
            string inf = d.Published.Trim().ToLowerInvariant();
            // «/delete-driver» desde Windows 10 1607; antes, la forma vieja «-d» (las dos sin forzar).
            bool modern = ctx.Os != null ? ctx.Os.IsWindows10OrLater && ctx.Os.Build >= 14393 : Environment.OSVersion.Version.Major >= 10;
            string args = modern ? "/delete-driver " + inf : "-d " + inf;
            var r = PnputilForTests != null ? PnputilForTests(args) : ProcessRunner.Run(ProcessRunner.SystemExe("pnputil.exe"), args, 120000, ProcessRunner.OemEncoding);
            if (r.Ok)
            {
                it.Done = true;
                it.Result = "Paquete quitado del almacén de controladores.";
                Log.Info("Limpieza: pnputil " + args + " → bien (" + it.Name + " " + it.OldVersion + "; queda la " + it.KeepVersion + ").");
                return;
            }
            it.Failed = true;
            string msg = LastLine(r.Out + "\n" + r.Err);
            it.Result = "Windows no lo quitó" + (msg.Length > 0 ? ": " + msg : " (" + r.Describe() + ")") + " — si lo usa un dispositivo, queda.";
            Log.Warn("Limpieza: pnputil " + args + " → " + r.Describe() + " " + Fmt.Truncate((r.Out + " " + r.Err).Trim(), 300));
        }

        static string LastLine(string text)
        {
            string last = "";
            foreach (string l in (text ?? "").Replace("\r", "").Split('\n')) if (l.Trim().Length > 0) last = l.Trim();
            return Fmt.Truncate(last, 160);
        }

        // ================================================================== Windows Installer

        [DllImport("msi.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
        static extern int MsiQueryProductStateW(string szProduct);

        /// <summary>Estado del producto en Windows Installer; null si no se puede consultar (fuera de Windows, sin msi.dll).</summary>
        public static int? MsiProductState(string productCode)
        {
            if (string.IsNullOrEmpty(productCode) || Environment.OSVersion.Platform != PlatformID.Win32NT) return null;
            try { return MsiQueryProductStateW(productCode); }
            catch (DllNotFoundException) { return null; }
            catch (EntryPointNotFoundException) { return null; }
        }
    }
}
