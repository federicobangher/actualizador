// 2.0.53: ventana principal — limpieza del registro (Más › Limpiar el registro…).
using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Forms;
using Actualizador.Core;
using Actualizador.Core.Security;
using Actualizador.Inventory;
using Actualizador.Updates;

namespace Actualizador.App
{
    sealed partial class MainForm
    {
        /// <summary>Busca lo que sobra (programas y controladores), lo muestra para elegir y borra lo marcado.</summary>
        void StartRegistryCleanup()
        {
            if (busy) return;
            if (!Policy.Current.AllowRegistryCleanup)
            {
                MessageBox.Show(this, "La política de la empresa no permite limpiar el registro.", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (demo) { lblStatus.Text = "Modo demostración: no se limpia nada."; return; }
            var ctx = UsableContext();
            SetBusy(true, ctx, "Buscando entradas viejas en el registro…");
            CleanupScan scan = null;
            RunBackground("limpieza-analisis", delegate { scan = RegistryCleanup.Analyze(ctx, true, true); }, delegate(Exception err)
            {
                SetBusy(false, null, null);
                if (err is OperationCanceledByUserException || ctx.CancelRequested) { lblStatus.Text = "Limpieza del registro cancelada."; return; }
                if (err != null) { Program.ShowError(err); return; }
                if (scan == null || scan.Items.Count == 0)
                {
                    lblStatus.Text = "El registro está limpio: no quedaron entradas de versiones viejas.";
                    MessageBox.Show(this, "El registro está limpio: de cada programa y controlador figura sólo la versión que está instalada." +
                                    (scan != null && scan.Notes.Count > 0 ? "\n\n" + string.Join("\n", scan.Notes.ToArray()) : ""),
                                    AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                lblStatus.Text = Fmt.Plural(scan.Deletable, "entrada vieja para limpiar", "entradas viejas para limpiar") + ".";
                bool restore;
                using (var dlg = new CleanupForm(this, scan, settings.RestorePoint, isAdmin))
                {
                    if (dlg.ShowDialog(this) != DialogResult.OK) { lblStatus.Text = "No se limpió nada."; return; }
                    restore = dlg.RestorePoint;
                }
                RunCleanup(ctx, scan.Items, restore);
            });
        }

        void RunCleanup(UpdateContext ctx, List<CleanupItem> items, bool restore)
        {
            SetBusy(true, ctx, "Limpiando el registro…");
            CleanupOutcome outcome = null;
            RunBackground("limpieza", delegate { outcome = RegistryCleanup.Clean(ctx, items, restore, null); }, delegate(Exception err)
            {
                SetBusy(false, null, null);
                InventoryLoader.Invalidate(ctx);
                if (err != null) { Program.ShowError(err); return; }
                if (outcome == null) return;
                lblStatus.Text = outcome.Text();
                var sb = new StringBuilder(outcome.Text());
                var problems = items.FindAll(delegate(CleanupItem i) { return i.CanDelete && i.Selected && !i.Done; });
                if (problems.Count > 0)
                {
                    sb.Append("\n\n");
                    for (int i = 0; i < problems.Count && i < 8; i++)
                        sb.Append("• ").Append(Fmt.Truncate(problems[i].Name, 60)).Append(" ").Append(problems[i].OldVersion).Append(": ").Append(problems[i].Result).Append("\n");
                    if (problems.Count > 8) sb.Append("… y ").Append(problems.Count - 8).Append(" más (detalle en el registro).\n");
                }
                if (outcome.BackupFolder.Length > 0)
                {
                    sb.Append("\n\nLa copia de las entradas borradas quedó en:\n").Append(outcome.BackupFolder).Append("\n\n¿Abrir esa carpeta?");
                    if (MessageBox.Show(this, sb.ToString(), AppInfo.Name, MessageBoxButtons.YesNo,
                                        outcome.Failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                        OpenPath(outcome.BackupFolder);
                }
                else MessageBox.Show(this, sb.ToString(), AppInfo.Name, MessageBoxButtons.OK, outcome.Failed > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);
            });
        }
    }
}
