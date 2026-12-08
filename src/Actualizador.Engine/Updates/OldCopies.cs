// La copia anterior que deja un instalador que pone la versión nueva AL LADO de la vieja (2.0.59).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using Actualizador.Core;
using Actualizador.Inventory;

namespace Actualizador.Updates
{
    /// <summary>
    /// 2.0.59 (diagnóstico del usuario, 08/12/2026): algunos instaladores no reemplazan la versión instalada sino que ponen la nueva en
    /// otra carpeta, con otra entrada en «Aplicaciones», y la vieja queda:
    /// <list type="bullet">
    /// <item>UltiMaker Cura instala cada versión en su carpeta («UltiMaker Cura 5.14.1» al lado de «UltiMaker Cura 5.14.0»);</item>
    /// <item>balenaEtcher 2.1.12 se registra como «Etcher» y deja «balenaEtcher» 2.1.9 (otra carpeta de su actualizador): Actualizador
    /// miraba la carpeta de la vieja y decía «los archivos siguen en la 2.1.9» aunque la 2.1.12 se había instalado bien.</item>
    /// </list>
    /// Con la versión nueva confirmada en una entrada NUEVA (que no estaba antes de instalar) del mismo producto, se desinstala en silencio
    /// la vieja con su propio desinstalador: queda una sola, la última, como si se hubiera actualizado encima. Nunca se toca una copia
    /// que ya estaba antes al lado (otra arquitectura, otra serie, las versiones de Windows App Runtime que usan distintas apps).
    /// </summary>
    public static class OldCopies
    {
        /// <summary>Sólo para las pruebas: los programas instalados ahora.</summary>
        internal static Func<List<InstalledProgram>> ProgramsNowForTests;
        /// <summary>Sólo para las pruebas: ejecutar el desinstalador (archivo, argumentos, como el usuario → resultado).</summary>
        internal static Func<string, string, bool, ProcResult> RunForTests;
        /// <summary>Sólo para las pruebas: si existe el desinstalador.</summary>
        internal static Func<string, bool> FileExistsForTests;
        /// <summary>Cuánto se espera, como mucho, a que la entrada vieja desaparezca, y cada cuánto se mira.</summary>
        internal static int WaitMs = 180000, PollMs = 2000;

        /// <summary>Los programas instalados ahora (se relee el registro).</summary>
        public static List<InstalledProgram> ProgramsNow(UpdateContext ctx)
        {
            if (ProgramsNowForTests != null) return ProgramsNowForTests() ?? new List<InstalledProgram>();
            return InventoryLoader.ReadProgramsNow(ctx != null && ctx.Os != null ? ctx.Os.NativeArchitecture : "");
        }

        static bool SameEntry(InstalledProgram a, InstalledProgram b)
        {
            return a != null && b != null && string.Equals(a.RegistryKey ?? "", b.RegistryKey ?? "", StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(a.Architecture ?? "", b.Architecture ?? "", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>La misma entrada de <paramref name="old"/> en <paramref name="now"/> (sigue instalada), o null.</summary>
        public static InstalledProgram StillThere(List<InstalledProgram> now, InstalledProgram old)
        {
            if (now == null || old == null || string.IsNullOrEmpty(old.RegistryKey)) return null;
            return now.Find(delegate(InstalledProgram q) { return SameEntry(q, old); });
        }

        /// <summary>Nombre para comparar: sólo letras, sin números de versión ni arquitectura.</summary>
        internal static string NameKey(string name)
        {
            string n = ArchWords.Replace((name ?? "").ToLowerInvariant(), " ");
            var sb = new StringBuilder();
            foreach (char ch in n) if (char.IsLetter(ch)) sb.Append(ch);
            return sb.ToString();
        }

        static readonly System.Text.RegularExpressions.Regex ArchWords = new System.Text.RegularExpressions.Regex(
            @"(?<![a-z0-9])(?:x64|x86|amd64|arm64|aarch64|win64|win32|64[- ]?bits?|32[- ]?bits?)(?![a-z0-9])",
            System.Text.RegularExpressions.RegexOptions.Compiled | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>
        /// ¿Es el mismo producto? El mismo editor y un nombre que contiene al otro («balenaEtcher» y «Etcher», «UltiMaker Cura 5.14.0»
        /// y «UltiMaker Cura 5.14.1»). Pública para las pruebas.
        /// </summary>
        public static bool SameProduct(InstalledProgram old, InstalledProgram q)
        {
            if (old == null || q == null) return false;
            string pa = NameKey(old.Publisher), pb = NameKey(q.Publisher);
            if (pa.Length == 0 || pb.Length == 0 || !(pa.StartsWith(pb, StringComparison.Ordinal) || pb.StartsWith(pa, StringComparison.Ordinal))) return false;
            string a = NameKey(old.Name), b = NameKey(q.Name);
            if (a.Length < 4 || b.Length < 4) return false;
            return a.Contains(b) || b.Contains(a);
        }

        /// <summary>
        /// La entrada que ahora tiene <paramref name="version"/> (o una más nueva), que NO estaba en <paramref name="before"/> (la creó el
        /// instalador que se acaba de ejecutar) y es del mismo producto, distinta de <paramref name="old"/>. null si no hay una.
        /// </summary>
        public static InstalledProgram NewEntry(List<InstalledProgram> now, List<InstalledProgram> before, InstalledProgram old, string version,
                                                Predicate<InstalledProgram> sameProduct)
        {
            if (now == null || old == null || VersionUtil.Parse(version) == null) return null;
            foreach (var q in now)
            {
                if (q == null || q.Unregistered || SameEntry(q, old) || VersionUtil.Parse(q.Version) == null || VersionUtil.IsNewer(version, q.Version)) continue;
                if (before != null && before.Exists(delegate(InstalledProgram b) { return SameEntry(b, q); })) continue;
                if (!(sameProduct ?? delegate(InstalledProgram x) { return SameProduct(old, x); })(q)) continue;
                return q;
            }
            return null;
        }

        /// <summary>
        /// ¿Quedó la copia vieja al lado de una nueva? La copia vieja (todavía instalada, con una versión anterior a
        /// <paramref name="version"/>) si la versión nueva está en una entrada nueva del mismo producto; null si no.
        /// </summary>
        public static InstalledProgram LeftBehind(List<InstalledProgram> now, List<InstalledProgram> before, InstalledProgram old, string version,
                                                  Predicate<InstalledProgram> sameProduct, out InstalledProgram fresh)
        {
            fresh = null;
            var stays = StillThere(now, old);
            if (stays == null || VersionUtil.Parse(stays.Version) == null || !VersionUtil.IsNewer(version, stays.Version)) return null;
            fresh = NewEntry(now, before, old, version, sameProduct);
            return fresh != null ? stays : null;
        }

        /// <summary>
        /// Desinstala en silencio la copia vieja con su propio desinstalador y espera a que desaparezca de «Aplicaciones». null si se quitó;
        /// si no, el motivo (en minúscula, para seguir una oración).
        /// </summary>
        public static string Remove(UpdateContext ctx, InstalledProgram old, Action<string> progress)
        {
            if (old == null) return "no se encontró su entrada";
            string why;
            var un = ProgramRules.PlanUninstall(old, false, out why);
            if (un == null) return why ?? "no registra cómo desinstalarse en silencio";
            bool machine = (old.RegistryKey ?? "").StartsWith(@"HKLM\", StringComparison.OrdinalIgnoreCase) || (old.RegistryKey ?? "").StartsWith("HKEY_LOCAL_MACHINE", StringComparison.OrdinalIgnoreCase);
            bool admin = ctx != null && ctx.IsAdmin;
            // Una entrada del usuario se desinstala como el usuario (su desinstalador está en su carpeta: elevado sería darle permisos
            // que no tiene). Una del equipo necesita administrador.
            bool asUser = admin && !machine;
            if (machine && !admin) return "para desinstalarla hace falta ejecutar Actualizador como administrador";
            string exe = un.UsesMsiexec ? Path.Combine(SafePaths.System32, "msiexec.exe") : un.Exe;
            if (!un.UsesMsiexec)
            {
                bool exists = FileExistsForTests != null ? FileExistsForTests(un.Exe) : File.Exists(un.Exe);
                if (!exists) return "no se encuentra su desinstalador (" + un.Exe + ")";
                if (machine && admin && FileExistsForTests == null && SafePaths.IsUserWritableLocation(ProgramRules.DirectoryOf(un.Exe)))
                    return "su desinstalador está en una carpeta que puede modificar cualquier usuario: por seguridad no se ejecuta como administrador";
            }
            if (progress != null) progress("Desinstalando la copia anterior (" + old.Name + " " + old.Version + ")…");
            Log.Info("Copia anterior de " + old.Name + " " + old.Version + " (" + un.Description + (asUser ? ", como el usuario" : "") + "): " + Path.GetFileName(exe) + " " + un.Args);
            ProcResult r;
            if (RunForTests != null) r = RunForTests(exe, un.Args, asUser);
            else if (asUser) r = Unelevated.Run(exe, un.Args, 20 * 60 * 1000, false);
            else r = ProcessRunner.RunInstaller(exe, un.Args, 20 * 60 * 1000, null);
            if (r == null || !r.Started) return "no se pudo ejecutar su desinstalador (" + (r != null ? r.Describe() : "sin resultado") + ")";
            Log.Info("Desinstalador de " + old.Name + " " + old.Version + " terminó: " + r.Describe());
            if (r.TimedOut) return "su desinstalador no terminó en 20 minutos";
            if (un.UsesMsiexec && r.ExitCode != 0 && r.ExitCode != 3010 && r.ExitCode != 1641 && r.ExitCode != 1605)
                return "Windows Installer no pudo desinstalarla (código " + r.ExitCode + ")";
            // NSIS y otros se copian a una carpeta temporal y siguen solos: se espera a que la entrada desaparezca.
            var waited = System.Diagnostics.Stopwatch.StartNew();
            while (true)
            {
                if (StillThere(ProgramsNow(ctx), old) == null) return null;
                if (waited.ElapsedMilliseconds >= WaitMs || (ctx != null && ctx.CancelRequested)) break;
                System.Threading.Thread.Sleep(PollMs);
            }
            return "su desinstalador terminó (código " + r.ExitCode + ") pero sigue figurando en «Aplicaciones»";
        }
    }
}
