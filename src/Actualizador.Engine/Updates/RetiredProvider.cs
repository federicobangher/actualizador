// Actualizador 2.0.75: programas que su fabricante discontinuó y que ya no tienen versión nueva: se desinstalan.
//
// Pedido del usuario (26/12/2026, la computadora del cliente con el control de vulnerabilidades: «Importante: actualizar Microsoft Teams
// classic»): no hay versión nueva de Teams classic. Microsoft dejó de darle soporte el 1/7/2024 y desde el 1/7/2025 dejó de funcionar
// (fin de disponibilidad). Actualizador lo mostraba «Al día» (winget no tiene otra versión de Microsoft.Teams.Classic), y está mal: lo que
// corresponde es desinstalarlo, junto con «Teams Machine-Wide Installer» (que lo vuelve a instalar en cada cuenta que inicia sesión).
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>Qué se sabe de un programa discontinuado.</summary>
    public sealed class RetiredRule
    {
        public string Id = "";
        public Regex Name;
        /// <summary>Condición extra sobre lo instalado (Teams classic registrado como «Microsoft Teams» 1.x con Squirrel).</summary>
        public Func<InstalledProgram, bool> Extra;
        /// <summary>Se desinstala antes que los demás (el que vuelve a instalar al otro).</summary>
        public int Order;
        public string Why = "";
        /// <summary>Lo que reemplaza al programa, o null.</summary>
        public Func<UpdateContext, string> Replacement;
        public string WithoutReplacement = "";
        public string Url = "";
    }

    /// <summary>
    /// Fuente «programas discontinuados»: por cada programa instalado que su fabricante discontinuó, una fila que se «actualiza»
    /// desinstalándolo en silencio con su propio desinstalador (<see cref="OldCopies.Remove"/>: el de una cuenta corre como esa cuenta, el
    /// del equipo como administrador, nunca uno de una carpeta que pueda modificar un usuario). Se marca sola sólo si ya está instalado lo que
    /// lo reemplaza. Las filas de las otras fuentes para el mismo programa se quitan (<see cref="Supersede"/>).
    /// </summary>
    public sealed class RetiredProvider : IUpdateProvider
    {
        public const string ProviderId = "retirados";
        public string Name { get { return ProviderId; } }

        public const string RemoveText = "(desinstalar)";

        public static readonly List<RetiredRule> Rules = BuildRules();

        static List<RetiredRule> BuildRules()
        {
            var list = new List<RetiredRule>();
            const RegexOptions RX = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
            string why = "Microsoft lo discontinuó: sin soporte desde el 1/7/2024 y fuera de servicio desde el 1/7/2025 (dejó de funcionar), sin más " +
                         "actualizaciones de seguridad. No hay versión nueva: lo que corresponde es desinstalarlo.";
            Func<UpdateContext, string> newTeams = delegate(UpdateContext ctx)
            {
                if (ctx == null) return null;
                foreach (var a in ctx.Appx)
                    if (a != null && string.Equals(a.Name, "MSTeams", StringComparison.OrdinalIgnoreCase))
                        return "el Teams nuevo ya está instalado (Microsoft Teams " + (a.Version ?? "") + ")";
                return null;
            };
            string without = "Antes, instalá el Teams nuevo («Microsoft Teams» en Microsoft Store, o winget Microsoft.Teams); después marcala para desinstalar este.";
            list.Add(new RetiredRule
            {
                Id = "teams-machine-wide",
                Name = new Regex(@"^Teams Machine-Wide Installer$", RX),
                Order = 0,
                Why = "Instala el Teams clásico en cada cuenta que inicia sesión. " + why + " Se desinstala primero, para que no lo vuelva a instalar.",
                Replacement = newTeams,
                WithoutReplacement = without,
                Url = "https://learn.microsoft.com/microsoftteams/teams-classic-client-uninstall"
            });
            list.Add(new RetiredRule
            {
                Id = "teams-classic",
                Name = new Regex(@"^Microsoft Teams(?: classic)?$", RX),
                // «Microsoft Teams» a secas sólo si es el clásico: versión 1.x y su actualizador Squirrel (el nuevo es una app de la Store).
                Extra = delegate(InstalledProgram p)
                {
                    if ((p.Name ?? "").Trim().EndsWith("classic", StringComparison.OrdinalIgnoreCase)) return true;
                    var v = VersionUtil.Parse(p.Version);
                    string un = (p.UninstallString ?? "") + " " + (p.QuietUninstallCommand ?? "");
                    return v != null && (p.Version ?? "").Trim().StartsWith("1.", StringComparison.Ordinal) &&
                           un.IndexOf(@"\Microsoft\Teams\Update.exe", StringComparison.OrdinalIgnoreCase) >= 0;
                },
                Order = 1,
                Why = why + " Los chats, reuniones y archivos están en la cuenta de Microsoft 365, no en el equipo.",
                Replacement = newTeams,
                WithoutReplacement = without,
                Url = "https://learn.microsoft.com/microsoftteams/teams-classic-client-end-of-availability"
            });
            return list;
        }

        public static RetiredRule RuleFor(InstalledProgram p)
        {
            if (p == null || string.IsNullOrEmpty(p.Name)) return null;
            foreach (var r in Rules)
                if (r.Name.IsMatch(p.Name.Trim()) && (r.Extra == null || r.Extra(p))) return r;
            return null;
        }

        public string Unavailable(UpdateContext ctx) { return null; }

        public void Scan(UpdateContext ctx, List<UpdateCandidate> output, List<string> notes)
        {
            int n = 0;
            foreach (var p in ctx.Programs)
            {
                var rule = RuleFor(p);
                if (rule == null) continue;
                output.Add(MakeCandidate(ctx, p, rule));
                n++;
            }
            if (n > 0 && notes != null)
                notes.Add(Fmt.Plural(n, "programa instalado está discontinuado por su fabricante", "programas instalados están discontinuados por su fabricante") +
                          " (sin versión nueva ni actualizaciones de seguridad): aparece" + (n == 1 ? "" : "n") + " para desinstalar.");
        }

        public static UpdateCandidate MakeCandidate(UpdateContext ctx, InstalledProgram p, RetiredRule rule)
        {
            var c = new UpdateCandidate();
            c.Kind = UpdateKind.Programa;
            c.Name = p.Name.Trim();
            c.Publisher = p.Publisher;
            c.InstalledVersion = p.Version ?? "";
            c.AvailableVersion = RemoveText;
            c.Source = "Fin de soporte del fabricante";
            c.Identifier = "retirado:" + rule.Id + ":" + (p.RegistryKey ?? p.Name);
            c.ProviderName = ProviderId;
            c.ProviderTag = p;
            c.InfoUrl = rule.Url;
            c.Status = UpdateStatus.Disponible;
            string replaced = rule.Replacement != null ? rule.Replacement(ctx) : null;
            string why;
            if (VendorProvider.IsOtherUser(p))
            {
                c.Detail = rule.Why + " Está instalado para otra cuenta (" + p.Scope.Substring("Usuario ".Length) + "): se desinstala desde esa cuenta, desde " +
                           "Configuración › Aplicaciones (o se quita solo cuando esa cuenta abre el Teams nuevo).";
                c.NotFromHere = true;
                return c;
            }
            if (ProgramRules.PlanUninstall(p, false, out why) == null)
            {
                c.Detail = rule.Why + " No se puede desinstalar en silencio desde acá (" + (why ?? "no registra cómo") + "): desinstalalo desde Configuración › Aplicaciones.";
                c.NotFromHere = true;
                return c;
            }
            c.Installable = true;
            c.Recommended = replaced != null;
            c.Detail = rule.Why + " " + (replaced != null
                ? char.ToUpperInvariant(replaced[0]) + replaced.Substring(1) + ": al actualizar, éste se desinstala en silencio con su propio desinstalador."
                : rule.WithoutReplacement);
            return c;
        }

        /// <summary>
        /// Las filas de las otras fuentes para un programa que aparece para desinstalar (winget lo daba «Al día»; «Teams Machine-Wide
        /// Installer» «convive con…») se quitan: queda una sola fila, la que dice qué hacer. Devuelve cuántas se quitaron.
        /// </summary>
        public static int Supersede(List<UpdateCandidate> all)
        {
            if (all == null) return 0;
            var retired = all.FindAll(delegate(UpdateCandidate c) { return c != null && c.ProviderName == ProviderId; });
            if (retired.Count == 0) return 0;
            return all.RemoveAll(delegate(UpdateCandidate c)
            {
                if (c == null || c.ProviderName == ProviderId || c.Kind != UpdateKind.Programa) return false;
                return retired.Exists(delegate(UpdateCandidate r)
                {
                    return string.Equals((r.Name ?? "").Trim(), (c.Name ?? "").Trim(), StringComparison.OrdinalIgnoreCase) &&
                           (string.IsNullOrEmpty(c.InstalledVersion) || VersionUtil.Compare(r.InstalledVersion, c.InstalledVersion) == 0 ||
                            string.Equals((r.InstalledVersion ?? "").Trim(), (c.InstalledVersion ?? "").Trim(), StringComparison.OrdinalIgnoreCase));
                });
            });
        }

        public void Install(UpdateContext ctx, List<UpdateCandidate> items, Action<UpdateCandidate> changed)
        {
            // Primero lo que vuelve a instalar a los demás (Teams Machine-Wide Installer).
            var ordered = new List<UpdateCandidate>(items);
            ordered.Sort(delegate(UpdateCandidate a, UpdateCandidate b) { return OrderOf(a).CompareTo(OrderOf(b)); });
            foreach (var c in ordered)
            {
                if (ctx.CancelRequested) { c.Status = UpdateStatus.Pendiente; c.Result = InstallTally.CancelledBeforeStart; changed(c); continue; }
                var p = c.ProviderTag as InstalledProgram;
                if (p == null) { InstallerSupport.Fail(c, "No se encontró su entrada en «Aplicaciones»: volvé a buscar actualizaciones"); changed(c); continue; }
                c.Status = UpdateStatus.Instalando;
                c.Result = "Desinstalando " + c.Name + "…";
                changed(c);
                ctx.Report("Desinstalando " + c.Name + " (discontinuado por su fabricante)…");
                string why = OldCopies.Remove(ctx, p, delegate(string text) { c.Result = text; changed(c); });
                if (why == null)
                {
                    c.Status = UpdateStatus.Instalada;
                    c.InstalledVersion = "(desinstalado)";
                    c.Result = "Se desinstaló (discontinuado por su fabricante, sin versión nueva)";
                    Log.Info(c.Name + " " + c.InstalledVersion + ": desinstalado (discontinuado)");
                }
                else
                {
                    InstallerSupport.Fail(c, "No se pudo desinstalar: " + why);
                    Log.Warn(c.Name + ": no se pudo desinstalar: " + why);
                }
                changed(c);
            }
        }

        static int OrderOf(UpdateCandidate c)
        {
            var rule = RuleFor(c != null ? c.ProviderTag as InstalledProgram : null);
            return rule != null ? rule.Order : 99;
        }
    }
}
