// Windows Update: reparar los archivos de componentes de Windows (DISM) y reintentar, 2.0.59.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Actualizador.Core;

namespace Actualizador.Updates
{
    public sealed partial class WindowsUpdateProvider
    {
        /// <summary>
        /// 2.0.59 (diagnóstico del 08/12/2026: «2026-12 Actualización de seguridad (KB5135566)» falló con 0x800F081F): ante los errores de
        /// archivos de componentes faltantes o dañados, Actualizador hace solo lo que antes le pedía al técnico: «DISM /Online /Cleanup-Image
        /// /RestoreHealth» (baja de Windows Update los archivos que faltan y repara el almacén de componentes) y vuelve a instalar lo que
        /// falló. Una sola vez por tanda. Se puede apagar para las pruebas.
        /// </summary>
        public static bool AutoRepair = true;

        /// <summary>Plazo de la reparación con DISM (en un disco rígido viejo puede tardar más de media hora).</summary>
        public static TimeSpan RepairLimit = TimeSpan.FromMinutes(90);

        /// <summary>Sólo para las pruebas: la reparación (devuelve el resultado de DISM).</summary>
        internal static Func<ProcResult> RepairForTests;
        /// <summary>Sólo para las pruebas: el reintento de una actualización (pone el resultado en la fila).</summary>
        internal static Action<UpdateCandidate> RetryForTests;

        /// <summary>El último error de cada fila en esta tanda (para saber cuáles se reparan con DISM).</summary>
        readonly Dictionary<UpdateCandidate, int> lastError = new Dictionary<UpdateCandidate, int>();

        void Remember(UpdateCandidate c, int hresult)
        {
            if (c == null) return;
            lock (lastError) lastError[c] = hresult;
        }

        /// <summary>Sólo para las pruebas: anotar el error de una fila como lo haría la instalación.</summary>
        internal void RememberForTests(UpdateCandidate c, int hresult) { Remember(c, hresult); }

        /// <summary>
        /// ¿Este error se arregla reparando el almacén de componentes con DISM? Archivos de origen que faltan (0x800F081F), almacén dañado
        /// (0x800F0831, 0x80073712) y los de la pila de servicio que dicen lo mismo (0x800F0984, 0x800F0986). Pública para las pruebas.
        /// </summary>
        public static bool NeedsComponentRepair(int hresult)
        {
            switch (unchecked((uint)hresult))
            {
                case 0x800F081F:   // CBS_E_SOURCE_MISSING
                case 0x800F0831:   // CBS_E_STORE_CORRUPTION
                case 0x80073712:   // ERROR_SXS_COMPONENT_STORE_CORRUPT
                case 0x800F0984:   // PSFX_E_MATCHING_BINARY_MISSING
                case 0x800F0986:   // PSFX_E_APPLY_FORWARD_DELTA_FAILED
                    return true;
                default:
                    return false;
            }
        }

        /// <summary>Las filas de la tanda que fallaron por archivos de componentes (y no son controladores). Pública para las pruebas.</summary>
        public List<UpdateCandidate> NeedingRepair(List<UpdateCandidate> rows)
        {
            var list = new List<UpdateCandidate>();
            if (rows == null) return list;
            lock (lastError)
                foreach (var c in rows)
                {
                    int hr;
                    if (c != null && c.Status == UpdateStatus.Fallida && lastError.TryGetValue(c, out hr) && NeedsComponentRepair(hr)) list.Add(c);
                }
            return list;
        }

        static readonly Regex DismPercent = new Regex(@"(\d{1,3}(?:[.,]\d)?)\s?%", RegexOptions.Compiled | RegexOptions.CultureInvariant);

        /// <summary>
        /// Repara con DISM y reintenta lo que había fallado por archivos de componentes. Si DISM no puede (sin conexión con Windows Update,
        /// o el daño es mayor), la fila dice qué se intentó y qué sigue.
        /// </summary>
        internal void RepairAndRetry(UpdateContext ctx, List<UpdateCandidate> rows, Action<UpdateCandidate> changed)
        {
            var broken = NeedingRepair(rows);
            if (broken.Count == 0) return;
            var errors = new Dictionary<UpdateCandidate, string>();
            foreach (var c in broken)
            {
                errors[c] = c.Result ?? "";
                c.Status = UpdateStatus.Instalando;
                c.Result = "Faltan o están dañados archivos de Windows: reparándolos con DISM (puede tardar de 10 a 30 minutos)…";
                changed(c);
            }
            Log.Info("Windows Update: " + Fmt.Plural(broken.Count, "actualización falló", "actualizaciones fallaron") +
                     " por archivos de componentes de Windows; se repara con DISM /RestoreHealth y se reintenta");
            ctx.Report("Reparando los archivos de Windows con DISM (/RestoreHealth) para poder instalar " + Fmt.Truncate(broken[0].Name, 80) +
                       (broken.Count > 1 ? " y " + Fmt.Plural(broken.Count - 1, "otra", "otras") : "") + "… puede tardar de 10 a 30 minutos");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            ProcResult r;
            try { r = RepairForTests != null ? RepairForTests() : RunDism(ctx, broken, changed); }
            catch (Exception ex) { r = new ProcResult(); r.StartError = ex.Message; }
            bool repaired = r != null && r.Started && !r.TimedOut && (r.ExitCode == 0 || r.ExitCode == 3010);
            Log.Info("DISM /RestoreHealth terminó en " + Fmt.Elapsed(sw.Elapsed) + ": " + (r != null ? r.Describe() : "sin resultado"));
            if (!repaired)
            {
                string why = r == null || !r.Started ? "no se pudo ejecutar DISM" + (r != null && !string.IsNullOrEmpty(r.StartError) ? " (" + r.StartError + ")" : "")
                           : r.TimedOut ? "DISM no terminó en " + Fmt.Duration(RepairLimit)
                           : "DISM terminó con el código " + Fmt.Hex(r.ExitCode) + (unchecked((uint)r.ExitCode) == 0x800F081F
                               ? ": no pudo bajar los archivos que faltan de Windows Update" : "");
                foreach (var c in broken)
                {
                    c.Status = UpdateStatus.Fallida;
                    c.Result = errors[c].TrimEnd('.') + ". Actualizador intentó repararlo solo con DISM /RestoreHealth y no pudo (" + why + "). " +
                               "Reiniciá el equipo, revisá que tenga Internet y volvé a actualizar; si se repite, ejecutá «sfc /scannow» en una consola de administrador";
                    changed(c);
                }
                return;
            }
            foreach (var c in broken)
            {
                if (ctx.CancelRequested) { c.Status = UpdateStatus.Pendiente; c.Result = "Cancelada después de reparar los archivos de Windows: volvé a actualizar"; changed(c); continue; }
                ctx.Report("Archivos de Windows reparados: se vuelve a instalar " + c.Name + "…");
                lock (lastError) lastError.Remove(c);
                if (RetryForTests != null) RetryForTests(c); else InstallOne(ctx, c, changed);
                if (c.Status == UpdateStatus.Instalada || c.Status == UpdateStatus.RequiereReinicio)
                    c.Result = (c.Result ?? "").TrimEnd('.') + " (antes se repararon los archivos de Windows con DISM, porque había fallado: " + ShortError(errors[c]) + ")";
                else if (c.Status == UpdateStatus.Fallida)
                    c.Result = (c.Result ?? "").TrimEnd('.') + ". Ya se repararon los archivos de Windows con DISM y volvió a fallar: reiniciá el equipo y volvé a actualizar " +
                               "(algunas reparaciones se completan al reiniciar); si se repite, ejecutá «sfc /scannow» en una consola de administrador";
                changed(c);
            }
        }

        /// <summary>«Error (0x800F081F)» del texto del error, para recordarlo en el resultado.</summary>
        static string ShortError(string result)
        {
            string r = result ?? "";
            int colon = r.IndexOf(':');
            return (colon > 0 ? r.Substring(0, colon) : Fmt.Truncate(r, 60)).Trim();
        }

        ProcResult RunDism(UpdateContext ctx, List<UpdateCandidate> rows, Action<UpdateCandidate> changed)
        {
            string dism = Path.Combine(SafePaths.System32, "Dism.exe");
            string last = "";
            return ProcessRunner.Run(dism, "/Online /Cleanup-Image /RestoreHealth", (int)RepairLimit.TotalMilliseconds, Encoding.UTF8, delegate(string line)
            {
                var m = DismPercent.Match(line ?? "");
                if (!m.Success) { if (!string.IsNullOrWhiteSpace(line)) Log.Info("  DISM: " + line.Trim()); return; }
                string pct = m.Groups[1].Value.Replace(',', '.');
                int dot = pct.IndexOf('.');
                if (dot > 0) pct = pct.Substring(0, dot);
                if (pct == last) return;
                last = pct;
                ctx.Report("Reparando los archivos de Windows con DISM… " + pct + " %");
                foreach (var c in rows) InstallerSupport.Progress(c, changed, "Reparando los archivos de Windows con DISM: " + pct + " %…");
            });
        }
    }
}
