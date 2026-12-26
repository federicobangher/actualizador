// 2.0.56: la lista final, sin filas repetidas ni «sin verificar» que sí tienen respuesta.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>
    /// Grabación del usuario (06/12/2026 19:32, Windows 11 Pro 26H2): en «Al día y sin verificar» aparecían
    ///  - «Copilot» 158.0.4370.61 dos veces: una «Al día» (winget) y otra «No verificable» (otra entrada del registro con el mismo nombre y versión);
    ///  - «Photos», la app Fotos de Microsoft Store, como programa «No verificable» además de su fila de la Store;
    ///  - «Mozilla Maintenance Service» «No verificable»: es el servicio con el que Firefox (o Thunderbird) se actualiza solo, y va con él.
    /// Esto corre al final de la búsqueda, cuando ya se compararon todas las fuentes, y sólo toca filas «No verificable».
    /// </summary>
    public static class ListCleanup
    {
        /// <summary>Qué hizo (para el registro y las pruebas).</summary>
        public sealed class Outcome { public int Duplicates, StoreApps, Companions; }

        public static Outcome Apply(List<UpdateCandidate> all) { return Apply(all, null); }

        public static Outcome Apply(List<UpdateCandidate> all, List<InstalledProgram> programs)
        {
            var o = new Outcome();
            if (all == null || all.Count == 0) return o;
            o.Duplicates = DropVerifiedDuplicates(all);
            o.StoreApps = DropStoreAppsListedAsPrograms(all);
            o.Companions = FollowParents(all) + WithGpg4win(all, programs);
            return o;
        }

        static readonly Regex GnuPGName = new Regex(@"^(?:GNU Privacy Guard|GnuPG)(?:\s+\(?\d{1,3}(?:\.\d{1,4}){1,3}\)?)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        static readonly Regex Gpg4winName = new Regex(@"^Gpg4win(?:\s+\(\d{1,3}(?:\.\d{1,4}){1,3}\))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>
        /// 2.0.74 (pedido del usuario, 26/12/2026, la computadora del cliente: «Urgente: GNU Privacy Guard», que fallaba sola): Gpg4win instala
        /// GnuPG y lo registra aparte («GNU Privacy Guard» 2.2.27, la que trae Gpg4win 3.1.15). Se actualiza actualizando Gpg4win; por su
        /// cuenta winget no tiene la versión nueva para 32 bits, y la de 64 bits encima dejaría otra copia. Con Gpg4win instalado en la
        /// misma carpeta de programas (o sin carpeta conocida), la fila de GnuPG dice eso y no se instala sola. Si quedó en otra carpeta, es
        /// otra instalación y no se toca.
        /// </summary>
        public static int WithGpg4win(List<UpdateCandidate> all, List<InstalledProgram> programs)
        {
            int n = 0;
            var gpg4win = all.Find(delegate(UpdateCandidate p) { return p != null && p.Kind == UpdateKind.Programa && Gpg4winName.IsMatch((p.Name ?? "").Trim()); });
            if (gpg4win == null) return 0;
            string gpg4winRoot = ProgramsRoot(programs, gpg4win.Name, gpg4win.InstalledVersion);
            foreach (var c in all)
            {
                if (c == null || c == gpg4win || c.Kind != UpdateKind.Programa || !GnuPGName.IsMatch((c.Name ?? "").Trim())) continue;
                if (c.Status != UpdateStatus.Disponible && c.Status != UpdateStatus.NoVerificable && c.Status != UpdateStatus.Fallida) continue;
                string root = ProgramsRoot(programs, c.Name, c.InstalledVersion);
                if (root.Length > 0 && gpg4winRoot.Length > 0 && !root.Equals(gpg4winRoot, StringComparison.OrdinalIgnoreCase)) continue;
                string g = gpg4win.Name.Trim();
                bool pending = gpg4win.Status == UpdateStatus.Disponible || gpg4win.Status == UpdateStatus.Pendiente || gpg4win.Status == UpdateStatus.Fallida;
                c.Installable = false;
                c.Recommended = false;
                c.ManualOnly = false;
                c.NotFromHere = true;
                if (c.Status == UpdateStatus.Fallida) c.Status = UpdateStatus.Disponible;
                c.Detail = "Lo instaló " + g + " y se actualiza con él: " +
                           (pending ? g + " tiene una actualización en «Disponibles»" + (string.IsNullOrEmpty(gpg4win.AvailableVersion) ? "" : " (" + gpg4win.AvailableVersion + ")") +
                                      " que trae la GnuPG nueva: actualizá Gpg4win."
                                    : "cuando Gpg4win publica una versión nueva, trae la GnuPG nueva.") +
                           " Por separado no se instala desde acá: winget no tiene la versión nueva para 32 bits y la de 64 bits encima dejaría otra copia.";
                n++;
            }
            return n;
        }

        /// <summary>La carpeta de programas donde está instalado («C:\Program Files (x86)»), o "" si no se sabe.</summary>
        static string ProgramsRoot(List<InstalledProgram> programs, string name, string version)
        {
            if (programs == null) return "";
            foreach (var p in programs)
            {
                if (p == null || !string.Equals((p.Name ?? "").Trim(), (name ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                if (!string.IsNullOrEmpty(version) && !SameVersion(p.Version, version)) continue;
                string dir = VendorProvider.InstallDirOf(p).Replace('/', '\\').TrimEnd('\\');
                int cut = dir.LastIndexOf('\\');
                return cut > 0 ? dir.Substring(0, cut) : "";
            }
            return "";
        }

        static bool Unverified(UpdateCandidate c)
        {
            return c != null && c.Kind == UpdateKind.Programa && c.Status == UpdateStatus.NoVerificable && c.OfficialSourceError == null && c.IgnoredBy == null;
        }

        static bool Verified(UpdateCandidate c)
        {
            return c != null && c.Status != UpdateStatus.NoVerificable && c.Status != UpdateStatus.Error;
        }

        static string Key(string name) { return Regex.Replace((name ?? "").Trim(), @"\s+", " ").ToUpperInvariant(); }

        static bool UnknownVersion(string v)
        {
            v = (v ?? "").Trim();
            return v.Length == 0 || v == "Desconocida" || VersionUtil.Parse(v) == null;
        }

        static bool SameVersion(string a, string b)
        {
            if (string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase)) return true;
            return VersionUtil.Parse(a) != null && VersionUtil.Parse(b) != null && VersionUtil.Compare(a, b) == 0;
        }

        /// <summary>
        /// El mismo programa (mismo nombre y versión) dos veces, una comparada y otra «No verificable»: sobra la segunda. Con versiones
        /// distintas son dos instalaciones (una vieja que quedó al lado) y quedan las dos.
        /// </summary>
        public static int DropVerifiedDuplicates(List<UpdateCandidate> all)
        {
            var verified = new Dictionary<string, List<UpdateCandidate>>();
            foreach (var c in all)
            {
                if (c == null || (c.Kind != UpdateKind.Programa && c.Kind != UpdateKind.Store) || !Verified(c) || string.IsNullOrEmpty(c.Name)) continue;
                List<UpdateCandidate> l;
                if (!verified.TryGetValue(Key(c.Name), out l)) { l = new List<UpdateCandidate>(); verified[Key(c.Name)] = l; }
                l.Add(c);
            }
            return all.RemoveAll(delegate(UpdateCandidate c)
            {
                if (!Unverified(c)) return false;
                List<UpdateCandidate> same;
                if (!verified.TryGetValue(Key(c.Name), out same)) return false;
                foreach (var v in same)
                    if (SameVersion(c.InstalledVersion, v.InstalledVersion))
                    {
                        Log.Info(c.Name + " " + c.InstalledVersion + ": fila repetida sin verificar (ya está comparada) — se quita");
                        return true;
                    }
                return false;
            });
        }

        static readonly Regex Words = new Regex(@"[\p{L}\p{N}]{3,}", RegexOptions.CultureInvariant);
        static readonly HashSet<string> Filler = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "microsoft", "app", "apps", "windows", "for", "the", "para", "de", "del" };

        static HashSet<string> Tokens(string s)
        {
            var t = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (Match m in Words.Matches(s ?? "")) if (!Filler.Contains(m.Value)) t.Add(m.Value);
            return t;
        }

        /// <summary>
        /// Una app de Microsoft Store que además figura como programa (la misma versión, y el nombre del programa está en el de la app:
        /// «Photos» → «Microsoft Photos»): su fila es la de la Store, que la actualiza con «Todas las apps de Microsoft Store».
        /// </summary>
        public static int DropStoreAppsListedAsPrograms(List<UpdateCandidate> all)
        {
            var store = all.FindAll(delegate(UpdateCandidate c) { return c != null && c.Kind == UpdateKind.Store && c.Identifier != StoreProvider.AllAppsId && !string.IsNullOrEmpty(c.Name); });
            if (store.Count == 0) return 0;
            return all.RemoveAll(delegate(UpdateCandidate c)
            {
                if (!Unverified(c) || UnknownVersion(c.InstalledVersion)) return false;
                var mine = Tokens(c.Name);
                if (mine.Count == 0) return false;
                foreach (var s in store)
                {
                    if (!SameVersion(c.InstalledVersion, s.InstalledVersion)) continue;
                    var theirs = Tokens(s.Name);
                    bool all2 = true;
                    foreach (string t in mine) if (!theirs.Contains(t)) { all2 = false; break; }
                    if (!all2) continue;
                    Log.Info(c.Name + " " + c.InstalledVersion + ": es la app de Microsoft Store «" + s.Name + "» — se deja sólo su fila de la Store");
                    return true;
                }
                return false;
            });
        }

        /// <summary>Un componente que se actualiza solo junto con su programa principal.</summary>
        sealed class Companion
        {
            public Regex Name, Parent;
            public string ParentLabel, How;
        }

        static readonly Companion[] Companions =
        {
            new Companion
            {
                Name = new Regex(@"^Mozilla Maintenance Service$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                Parent = new Regex(@"^Mozilla (?:Firefox|Thunderbird)\b|^Firefox\b|^Thunderbird\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
                ParentLabel = "Firefox o Thunderbird",
                How = "es el servicio con el que Firefox y Thunderbird se actualizan solos sin pedir permiso de administrador; lo instala y lo actualiza " +
                      "el propio navegador, y Mozilla no lo publica por separado",
            },
        };

        /// <summary>
        /// Un componente («Mozilla Maintenance Service») va con su programa: si el programa está al día, el componente también; si el
        /// programa tiene una actualización, se dice que al actualizarlo se actualiza el componente. Sin el programa, queda «sin verificar».
        /// </summary>
        public static int FollowParents(List<UpdateCandidate> all)
        {
            int n = 0;
            foreach (var c in all)
            {
                if (!Unverified(c)) continue;
                foreach (var comp in Companions)
                {
                    if (!comp.Name.IsMatch((c.Name ?? "").Trim())) continue;
                    var parents = all.FindAll(delegate(UpdateCandidate p) { return p != null && p != c && p.Kind == UpdateKind.Programa && comp.Parent.IsMatch((p.Name ?? "").Trim()); });
                    if (parents.Count == 0)
                    {
                        c.Detail = "Componente de " + comp.ParentLabel + ": " + comp.How + ". No se encontró el programa principal instalado: si ya lo " +
                                   "desinstalaste, este servicio quedó de más y se puede desinstalar.";
                        n++;
                        break;
                    }
                    var pending = parents.Find(delegate(UpdateCandidate p) { return p.Status == UpdateStatus.Disponible || p.Status == UpdateStatus.Pendiente || p.Status == UpdateStatus.Fallida; });
                    var unknown = parents.Find(delegate(UpdateCandidate p) { return p.Status == UpdateStatus.NoVerificable || p.Status == UpdateStatus.Error; });
                    if (pending != null)
                        c.Detail = "Componente de " + pending.Name + ": " + comp.How + ". " + pending.Name + " tiene una actualización en «Disponibles»: al " +
                                   "actualizarlo se actualiza también este servicio.";
                    else if (unknown != null)
                        c.Detail = "Componente de " + unknown.Name + ": " + comp.How + ". Va al día cuando " + unknown.Name + " lo está.";
                    else
                    {
                        c.Status = UpdateStatus.AlDia;
                        c.AvailableVersion = "";
                        c.Source = "Con " + parents[0].Name;
                        c.Detail = "Componente de " + parents[0].Name + ": " + comp.How + ". " + parents[0].Name + " está al día, y este servicio con él.";
                    }
                    n++;
                    break;
                }
            }
            return n;
        }
    }
}
