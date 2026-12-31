// 2.0.80: apps que se actualizan solas y cuyo instalador de winget no sirve para actualizarlas una vez instaladas (Claude).
using System;
using System.Collections.Generic;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>
    /// 2.0.80 (diagnóstico del usuario, 31/12/2026 00:32): «Claude» 19.39161.4.0 → 19.56994.1 falló con winget las dos veces de ese día
    /// («Error del instalador con el código de salida: 0x80070002: The system cannot find the file specified»), y también el 6 y el 19/12
    /// con otras versiones; entre una vez y otra la app pasó sola de la 6.28899 a la 18.19841 y a la 19.39161. Anthropic documenta que
    /// Claude Desktop busca una versión nueva cada cuatro horas, más o menos, y la instala sola (claude.com/docs/desktop/deploy-windows).
    /// La fila sigue en «Disponibles» (está desactualizada, y Vigía también la lista), pero no se marca, no se intenta con winget (repetía
    /// el mismo error en cada pasada) ni abre una página: dice que se actualiza sola.
    /// </summary>
    public static class SelfUpdatingApps
    {
        sealed class App
        {
            public string WingetId;
            public string Text;
        }

        static readonly App[] Apps =
        {
            new App
            {
                WingetId = "Anthropic.Claude",
                Text = "Claude se actualiza sola: según Anthropic, busca una versión nueva cada cuatro horas, más o menos, y la instala sin que " +
                       "tengas que hacer nada. Actualizador no la actualiza con winget: con Claude ya instalada, ese instalador termina con " +
                       "error (0x80070002, «no se encuentra el archivo»). Para tenerla antes, abrí Claude y dejala abierta un rato."
            },
        };

        /// <summary>El texto para una fila de winget de una de estas apps, o null si no es una de ellas. Público para las pruebas.</summary>
        public static string NoteFor(string wingetId)
        {
            string id = (wingetId ?? "").Trim();
            foreach (var a in Apps)
                if (id.Equals(a.WingetId, StringComparison.OrdinalIgnoreCase)) return a.Text;
            return null;
        }

        /// <summary>
        /// Las filas de winget de estas apps con versión nueva quedan en «Disponibles» sin marcar y sin instalarse desde acá, con la
        /// explicación. Devuelve cuántas cambió.
        /// </summary>
        public static int Apply(List<UpdateCandidate> all)
        {
            int n = 0;
            if (all == null) return 0;
            foreach (var c in all)
            {
                if (c == null || c.Kind != UpdateKind.Programa || c.IgnoredBy != null) continue;
                if (c.ProviderName != WingetProvider.ProviderId) continue;
                if (c.Status != UpdateStatus.Disponible && c.Status != UpdateStatus.Pendiente) continue;
                string text = NoteFor(c.Identifier);
                if (text == null) continue;
                c.Installable = false;
                c.Recommended = false;
                c.NotFromHere = true;
                c.Status = UpdateStatus.Disponible;
                c.Detail = text;
                n++;
            }
            return n;
        }
    }
}
