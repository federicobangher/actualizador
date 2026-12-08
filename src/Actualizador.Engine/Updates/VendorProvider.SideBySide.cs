// Fabricantes: lo que se instala al lado de la versión anterior (UltiMaker Cura), 2.0.59.
using System;
using System.Collections.Generic;
using Actualizador.Core;

namespace Actualizador.Updates
{
    public sealed partial class VendorProvider
    {
        /// <summary>
        /// 2.0.59 (diagnóstico del 08/12/2026: Cura 5.14.0 → 5.14.1 «abre la página para descargar»): Cura instala cada versión en su propia
        /// carpeta. Con la nueva instalada y confirmada en una entrada NUEVA de «Aplicaciones», se desinstala en silencio la vieja con su
        /// propio desinstalador (<see cref="OldCopies"/>). Si no se puede, la actualización queda bien hecha y la fila dice que quedó la
        /// vieja y por qué. La configuración, los perfiles y los complementos de Cura están en el perfil del usuario: la versión nueva
        /// los importa al abrirse, y desinstalar la vieja no los toca.
        /// </summary>
        internal void RemoveOldSideBySide(UpdateContext ctx, UpdateCandidate c, VendorPlan plan, Action<UpdateCandidate> changed)
        {
            if (plan == null || plan.Check == null || !plan.Check.SideBySide || plan.Program == null) return;
            if (c.Status != UpdateStatus.Instalada && c.Status != UpdateStatus.RequiereReinicio) return;
            var check = plan.Check;
            string result = c.Result ?? "";
            var now = InstalledProgramsNow(ctx);
            InstalledProgram fresh;
            var old = OldCopies.LeftBehind(now, ctx.Programs, plan.Program, plan.Latest, delegate(InstalledProgram q) { return check.Applies(q); }, out fresh);
            if (old == null)
            {
                Log.Info(c.Name + ": no quedó una copia anterior al lado de la " + plan.Latest + " (o no se encontró la entrada nueva): no se desinstala nada");
                return;
            }
            ctx.Report("Desinstalando " + old.Name + " (" + check.Product + " instala cada versión al lado de la anterior)…");
            InstallerSupport.Progress(c, changed, "Desinstalando la versión anterior (" + old.Version + ")…");
            string why = OldCopies.Remove(ctx, old, delegate(string text) { InstallerSupport.Progress(c, changed, text); });
            if (why == null)
            {
                c.Result = result + ". Se desinstaló la " + old.Version + " («" + old.Name + "»), que quedaba al lado: " + check.Product +
                           " instala cada versión en su carpeta. La configuración y los perfiles se conservan";
                Log.Info(c.Name + ": se desinstaló la copia anterior " + old.Version);
            }
            else
            {
                c.Result = result + ". Quedó también la " + old.Version + " («" + old.Name + "»), porque " + why + ": desinstalala desde Configuración › Aplicaciones";
                Log.Warn(c.Name + ": no se pudo desinstalar la copia anterior " + old.Version + ": " + why);
            }
        }
    }
}
