// 2.0.28: red de seguridad general contra «se instala y vuelve a aparecer».
using System;
using System.Collections.Generic;
using Actualizador.Core;

namespace Actualizador.Updates
{
    /// <summary>
    /// Relevamiento pedido por el usuario (23/11/2026, después de 4 fallas en un día): las cuatro tenían la misma forma. Algo se «instalaba
    /// correctamente» (o fallaba siempre igual) y en la búsqueda siguiente volvía a aparecer igual, marcado: en cada pasada se repetía, sin
    /// resultado (AMD Vega, HP Printer BIDI, Office Hub para todos los usuarios…). Cada caso tiene ahora su arreglo, pero un caso nuevo
    /// (otro fabricante, otro programa) volvería a hacer lo mismo.
    ///
    /// Esto lo ataja para TODAS las fuentes, con el historial de lo instalado en este equipo (historial.jsonl): si lo que se ofrece (mismo
    /// tipo, mismo nombre, misma versión) ya se instaló bien en los últimos <see cref="Window"/>,
    ///  - y quedó «requiere reiniciar» y el equipo todavía no se reinició: la fila queda «requiere reinicio» (no se reinstala);
    ///  - si no, la instalación no quedó: la fila sigue, pero no se marca sola y dice cuándo se instaló y qué suele pasar.
    /// Si ya FALLÓ dos veces con esa versión, tampoco se marca sola y muestra el último error; una sola falla se informa y se reintenta.
    /// </summary>
    public static class RepeatGuard
    {
        /// <summary>Hasta cuándo se mira el historial.</summary>
        public static readonly TimeSpan Window = TimeSpan.FromDays(30);
        /// <summary>Fallas con la misma versión a partir de las cuales no se marca sola.</summary>
        public const int FailuresToUnmark = 2;

        /// <summary>
        /// 2.0.74: ¿falló porque el programa estaba abierto mientras se instalaba? (RunningPrograms.OpenHint y el «no cambió nada» de winget).
        /// Pública para las pruebas.
        /// </summary>
        public static bool WasOpen(string result)
        {
            return (result ?? "").IndexOf("Estaba abierto mientras se instalaba (", StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// 2.0.73: ¿la falla se repite igual cada vez, sin importar el momento? winget no actualiza ese paquete (el fabricante pide su propio
        /// método), no publica la versión para la arquitectura instalada, el programa no es compatible con este Windows, lo bloquea una
        /// directiva, o el manifiesto no trae con qué instalarlo. Pública para las pruebas.
        /// </summary>
        public static bool AlwaysFails(string result)
        {
            string r = result ?? "";
            return r.IndexOf("El paquete no admite actualización directa", StringComparison.Ordinal) >= 0 ||
                   r.IndexOf("winget no publica la ", StringComparison.Ordinal) >= 0 ||
                   r.IndexOf("El programa no es compatible con este sistema", StringComparison.Ordinal) >= 0 ||
                   r.IndexOf("Bloqueada por directiva", StringComparison.Ordinal) >= 0 ||
                   r.IndexOf("No hay una versión compatible para instalar", StringComparison.Ordinal) >= 0 ||
                   WingetProvider.IsStructuralFailure(r);
        }

        /// <summary>Qué hizo con la lista (para el registro y las pruebas).</summary>
        public sealed class Outcome { public int Waiting, Repeated, Failing, FailedOnce, WaitingApp; }

        /// <summary>
        /// 2.0.61: ¿la entrada es una versión ya instalada que se aplica al cerrar el programa? (winget: «reinicie la aplicación», ver
        /// <see cref="WingetProvider.MentionsAppRestart"/>)
        /// </summary>
        public static bool IsAppRestartPending(HistoryEntry e)
        {
            return e != null && e.StatusCode == UpdateStatus.Pendiente.ToString() &&
                   (e.Result ?? "").IndexOf(WingetProvider.AppRestartMarker, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        /// <summary>¿Es la misma versión ofrecida? (texto igual, o el mismo número: «1.0.0.237 (08/04/2019)» = «1.0.0.237 (2019-04-08)»)</summary>
        public static bool SameOffer(string a, string b)
        {
            a = (a ?? "").Trim(); b = (b ?? "").Trim();
            if (a.Length == 0 || b.Length == 0) return false;
            if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
            string va = LeadingVersion(a), vb = LeadingVersion(b);
            return va.Length > 0 && vb.Length > 0 && VersionUtil.Parse(va) != null && VersionUtil.Compare(va, vb) == 0 && va.IndexOf('.') > 0;
        }

        static string LeadingVersion(string s)
        {
            int i = 0;
            while (i < s.Length && (char.IsDigit(s[i]) || s[i] == '.')) i++;
            return s.Substring(0, i).TrimEnd('.');
        }

        /// <summary>Aplica el historial a la lista. <paramref name="rebootedSince"/>: si el equipo se reinició después de esa hora (UTC).</summary>
        public static Outcome Apply(List<UpdateCandidate> all, List<HistoryEntry> history, DateTime nowLocal, Func<DateTime, bool> rebootedSince)
        {
            var o = new Outcome();
            if (all == null || history == null || history.Count == 0) return o;
            // Por nombre: así cada fila mira sólo lo suyo (el historial puede tener miles de entradas).
            var byName = new Dictionary<string, List<HistoryEntry>>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in history)
            {
                if (e == null || string.IsNullOrEmpty(e.Name) || nowLocal - e.When > Window || e.When > nowLocal.AddMinutes(5)) continue;
                List<HistoryEntry> l;
                if (!byName.TryGetValue(e.Name.Trim(), out l)) { l = new List<HistoryEntry>(); byName[e.Name.Trim()] = l; }
                l.Add(e);
            }
            foreach (var c in all)
            {
                if (c == null || c.Status != UpdateStatus.Disponible || !c.Installable || string.IsNullOrEmpty(c.Name)) continue;
                // Una fila que viene de la búsqueda anterior (vueltas de «todo de una vez») ya lo tiene aplicado.
                string d0 = c.Detail ?? "";
                if (d0.StartsWith("Ya se instaló ", StringComparison.Ordinal) || d0.StartsWith("Falló ", StringComparison.Ordinal) || d0.StartsWith("La vez anterior (", StringComparison.Ordinal)) continue;
                List<HistoryEntry> l;
                if (!byName.TryGetValue(c.Name.Trim(), out l)) continue;
                string kind = UpdateCandidate.KindText(c.Kind);
                HistoryEntry lastOk = null, lastFail = null, lastApp = null, lastOpen = null;
                int ok = 0, failed = 0;
                foreach (var e in l)
                {
                    if (e.Kind != kind || !SameOffer(e.Offered, c.AvailableVersion)) continue;
                    if (e.Succeeded) { ok++; if (lastOk == null || e.When >= lastOk.When) lastOk = e; }
                    // 2.0.74: falló porque el programa estaba abierto (Greenshot en el área de notificación): no es una falla del programa ni
                    // de su instalador, y se arregla cerrándolo. No cuenta para «no se marca sola».
                    else if (e.Failed && WasOpen(e.Result)) { if (lastOpen == null || e.When >= lastOpen.When) lastOpen = e; }
                    else if (e.Failed) { failed++; if (lastFail == null || e.When >= lastFail.When) lastFail = e; }
                    else if (IsAppRestartPending(e) && (lastApp == null || e.When >= lastApp.When)) lastApp = e;
                }
                // 2.0.61: lo último fue «se instaló y se aplica al cerrar el programa» (Claude abierto): no se vuelve a bajar e instalar. Si el
                // equipo se reinició después y sigue la versión vieja, el programa ya se cerró y no quedó: se trata como instalada que no quedó.
                if (lastApp != null && (lastOk == null || lastApp.When >= lastOk.When) && (lastFail == null || lastApp.When >= lastFail.When))
                {
                    bool rebooted = rebootedSince != null && rebootedSince(lastApp.When.ToUniversalTime());
                    c.Recommended = false;
                    c.ManualOnly = true;
                    if (!rebooted)
                    {
                        // Sigue en «Disponibles» (todavía tiene la versión vieja, como lo ve Vigía), sin marcarse sola.
                        c.Detail = "Ya se instaló el " + Fmt.Date(lastApp.When) + " y " + WingetProvider.AppRestartMarker + ": cerralo del todo (también desde el área " +
                                   "de notificación) y volvé a abrirlo; no hace falta instalarla de nuevo. " + (c.Detail ?? "");
                        o.WaitingApp++;
                    }
                    else
                    {
                        c.Detail = "Se instaló el " + Fmt.Date(lastApp.When) + " para aplicarse al cerrar el programa, pero después de reiniciar sigue la " + (c.InstalledVersion ?? "") +
                                   ": no quedó. No se marca sola ni con «Marcar todo»; si querés reintentar, marcala a mano con el programa cerrado. " + (c.Detail ?? "");
                        o.Repeated++;
                    }
                    continue;
                }
                // Lo más reciente manda: si después de fallar se instaló bien, cuenta lo bien instalado (y al revés).
                if (lastOk != null && (lastFail == null || lastOk.When >= lastFail.When))
                {
                    bool waiting = lastOk.StatusCode == UpdateStatus.RequiereReinicio.ToString() && rebootedSince != null && !rebootedSince(lastOk.When.ToUniversalTime());
                    if (waiting)
                    {
                        c.Status = UpdateStatus.RequiereReinicio;
                        c.Installable = false;
                        c.Recommended = false;
                        c.Detail = "Ya se instaló el " + Fmt.Date(lastOk.When) + " y falta reiniciar el equipo para que se aplique: no hace falta instalarla de nuevo; " +
                                   DriverFollowUp.RebootHint + ". " + (c.Detail ?? "");
                        o.Waiting++;
                    }
                    else
                    {
                        c.Recommended = false;
                        c.ManualOnly = true;
                        c.Detail = "Ya se instaló " + (ok == 1 ? "el " + Fmt.Date(lastOk.When) : ok + " veces (la última, el " + Fmt.Date(lastOk.When) + ")") +
                                   " y vuelve a aparecer igual: la instalación no queda. " + Hint(c.Kind) + " No se marca sola ni con «Marcar todo», para no repetirla en cada pasada; " +
                                   "si querés reintentar, marcala a mano. " + (c.Detail ?? "");
                        o.Repeated++;
                    }
                    continue;
                }
                if (lastFail == null || (lastOpen != null && lastOpen.When > lastFail.When && failed < FailuresToUnmark))
                {
                    if (lastOpen != null && (lastOk == null || lastOpen.When >= lastOk.When))
                    {
                        c.Detail = "La vez anterior (el " + Fmt.Date(lastOpen.When) + ") no se pudo instalar porque " + c.Name + " estaba abierto. Se vuelve a intentar: dejá " +
                                   "marcada «Cerrar los programas y apps abiertos» (viene marcada) y se cierra justo antes de instalarlo. " + (c.Detail ?? "");
                        o.FailedOnce++;
                    }
                    continue;
                }
                string why = Fmt.Truncate((lastFail.Result ?? "").Trim(), 220);
                // 2.0.73: una falla que no depende del momento no se repite sola ni una vez más (Android Studio: winget no lo actualiza; se
                // volvía a bajar 1,4 GB para fallar igual).
                if (failed < FailuresToUnmark && AlwaysFails(lastFail.Result))
                {
                    c.Recommended = false;
                    c.ManualOnly = true;
                    c.Detail = "Falló el " + Fmt.Date(lastFail.When) + (why.Length > 0 ? ": " + why : "") + ". Es una falla que se repite igual cada vez (no depende " +
                               "del momento): no se marca sola ni con «Marcar todo»; si cambió algo y querés reintentar, marcala a mano. " + (c.Detail ?? "");
                    o.Failing++;
                    continue;
                }
                if (failed >= FailuresToUnmark)
                {
                    c.Recommended = false;
                    c.ManualOnly = true;
                    c.Detail = "Falló " + failed + " veces con esta versión (la última, el " + Fmt.Date(lastFail.When) + (why.Length > 0 ? ": " + why : "") +
                               "). No se marca sola ni con «Marcar todo», para no repetir el mismo error en cada pasada; si querés reintentar, marcala a mano. " + (c.Detail ?? "");
                    o.Failing++;
                }
                else
                {
                    c.Detail = "La vez anterior (el " + Fmt.Date(lastFail.When) + ") falló" + (why.Length > 0 ? ": " + why : "") + ". Se vuelve a intentar. " + (c.Detail ?? "");
                    o.FailedOnce++;
                }
            }
            return o;
        }

        /// <summary>
        /// 2.0.49 (usuario, 28/11/2026 21:01: «cuando algo da falla no tiene que salir de los disponibles; de la única forma que tiene que
        /// salir es cuando se actualiza, si no tiene que estar siempre»). Lo que falló y en la búsqueda siguiente la fuente ya no ofrece
        /// (winget lo da «Al día», la página no se pudo leer, quedó «sin verificar»…) volvía a «Al día y sin verificar» aunque seguía con la
        /// versión vieja. Con el historial de este equipo: si la última vez que se intentó actualizar algo FALLÓ y ninguna copia instalada
        /// llegó a la versión que se ofrecía, la fila vuelve a «Disponibles» con la versión que se ofrecía y el motivo. Sale sólo cuando se
        /// actualiza (la instalada llega a esa versión), cuando ya no está instalado o cuando el usuario lo ignora a propósito.
        /// </summary>
        public static int KeepFailedPending(List<UpdateCandidate> all, List<HistoryEntry> history, DateTime nowLocal, string computer)
        {
            int kept = 0;
            if (all == null || history == null || history.Count == 0) return 0;
            // Lo último que pasó con cada programa (por tipo y nombre), en este equipo y dentro de la ventana.
            var last = new Dictionary<string, HistoryEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in history)
            {
                if (e == null || string.IsNullOrEmpty(e.Name) || nowLocal - e.When > Window || e.When > nowLocal.AddMinutes(5)) continue;
                if (!e.Succeeded && !e.Failed) continue;
                if (!string.IsNullOrEmpty(computer) && !string.IsNullOrEmpty(e.Computer) && !e.Computer.Equals(computer, StringComparison.OrdinalIgnoreCase)) continue;
                string key = e.Kind + "|" + e.Name.Trim();
                HistoryEntry prev;
                if (!last.TryGetValue(key, out prev) || e.When >= prev.When) last[key] = e;
            }
            foreach (var e in last.Values)
            {
                if (!e.Failed) continue;
                string offered = LeadingVersion((e.Offered ?? "").Trim());
                if (offered.Length == 0 || VersionUtil.Parse(offered) == null) continue;
                var rows = all.FindAll(delegate(UpdateCandidate c)
                {
                    return c != null && !string.IsNullOrEmpty(c.Name) && c.Name.Trim().Equals(e.Name.Trim(), StringComparison.OrdinalIgnoreCase) &&
                           UpdateCandidate.KindText(c.Kind) == e.Kind;
                });
                if (rows.Count == 0) continue;                                   // ya no está instalado (o cambió de nombre al actualizarse)
                // 2.0.77: lo que falló era de otra versión mayor que la fuente oficial no ofrece para lo instalado (Epic Games Launcher: la app
                // nueva 0.x y el launcher anterior 1.3.x de winget; Node.js de otra rama): no queda «pendiente» de algo que no corresponde.
                if (rows.Exists(delegate(UpdateCandidate c) { return OtherMajorNotOffered(c, offered); })) continue;
                // ¿Alguna copia (por nombre o por su identificador) ya llegó a la versión que se ofrecía? Entonces se actualizó.
                bool reached = false;
                foreach (var c in all)
                {
                    if (c == null) continue;
                    bool same = rows.Contains(c) || (!string.IsNullOrEmpty(c.Identifier) && rows.Exists(delegate(UpdateCandidate r) { return string.Equals(r.Identifier, c.Identifier, StringComparison.OrdinalIgnoreCase); }));
                    if (!same) continue;
                    string inst = LeadingVersion((c.InstalledVersion ?? "").Trim());
                    if (inst.Length > 0 && VersionUtil.Parse(inst) != null && VersionUtil.Compare(inst, offered) >= 0) { reached = true; break; }
                }
                if (reached) continue;
                foreach (var c in rows)
                {
                    if (c.IgnoredBy != null) continue;
                    // 2.0.56 (grabación del usuario, 06/12/2026 19:32: «AMD PCI» en «Disponibles» con «no se vuelve a ofrecer» y sin poder marcarse):
                    // si Windows ya instaló esa versión y se quedó con la que tiene, no es una falla para reintentar sino su decisión.
                    if (c.KeptByWindows != null) continue;
                    if (c.Status == UpdateStatus.Disponible || c.Status == UpdateStatus.Pendiente || c.Status == UpdateStatus.Fallida ||
                        c.Status == UpdateStatus.Instalando || c.Status == UpdateStatus.RequiereReinicio || c.Status == UpdateStatus.Ignorada) continue;
                    string avail = LeadingVersion((c.AvailableVersion ?? "").Trim());
                    if (avail.Length == 0 || VersionUtil.Parse(avail) == null || VersionUtil.IsNewer(offered, avail)) c.AvailableVersion = e.Offered.Trim();
                    string why = Fmt.Truncate((e.Result ?? "").Trim(), 200);
                    c.Status = UpdateStatus.Disponible;
                    c.Recommended = false;
                    c.Detail = "Falló el " + Fmt.Date(e.When) + " al actualizar a la " + e.Offered.Trim() + (why.Length > 0 ? " (" + why.TrimEnd('.') + ")" : "") +
                               ". Sigue en «Disponibles» hasta que se actualice: la instalada todavía es la " + (c.InstalledVersion ?? "") + ". " + (c.Detail ?? "");
                    kept++;
                }
            }
            return kept;
        }

        static bool OtherMajorNotOffered(UpdateCandidate c, string offered)
        {
            var plan = c != null ? c.ProviderTag as VendorPlan : null;
            if (plan == null || plan.Check == null || !plan.Check.SameMajorOnly) return false;
            string inst = LeadingVersion((c.InstalledVersion ?? "").Trim());
            int a = VendorCatalog.MajorOf(inst), b = VendorCatalog.MajorOf(offered);
            return a >= 0 && b >= 0 && a != b;
        }

        static string Hint(UpdateKind k)
        {
            switch (k)
            {
                case UpdateKind.Controlador:
                    return "Suele ser que Windows siga usando otro controlador (el del fabricante del equipo, o vuelve a ponerlo Windows Update) o que el " +
                           "dispositivo no esté conectado.";
                case UpdateKind.WindowsUpdate:
                    return "Windows no la registró como instalada (a veces la revierte al reiniciar): si se repite, Configuración › Windows Update › " +
                           "Historial muestra el error, y el solucionador de problemas de Windows Update suele arreglarlo.";
                default:
                    return "El programa sigue informando la versión anterior: puede tener otra copia instalada (otra cuenta, otra arquitectura) o " +
                           "terminar de actualizarse recién al abrirlo.";
            }
        }
    }
}
