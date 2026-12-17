// 2.0.53: «Más › Limpiar el registro…». La lista de lo que sobra (entradas viejas de programas y paquetes viejos de controladores), para
// revisar y elegir antes de borrar. Lo que sigue instalado de verdad aparece sin casilla, con el motivo.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Windows.Forms;
using Actualizador.Core;
using Actualizador.Updates;

namespace Actualizador.App
{
    sealed class CleanupForm : Form
    {
        // 2.0.64: las fuentes que crea esta ventana se liberan con ella (antes quedaban hasta cerrar el programa: GDI).
        readonly System.Collections.Generic.List<Font> ownFonts = new System.Collections.Generic.List<Font>();
        Font Own(Font f) { ownFonts.Add(f); return f; }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { foreach (var f in ownFonts) f.Dispose(); ownFonts.Clear(); }
            base.Dispose(disposing);
        }

        readonly DataGridView grid = new DataGridView();
        readonly CheckBox chkRestore = new CheckBox();
        readonly Label count = new Label();
        readonly Button ok = new Button();
        readonly List<CleanupItem> items;

        public bool RestorePoint { get { return chkRestore.Checked; } }

        public CleanupForm(Form owner, CleanupScan scan, bool restore, bool admin)
        {
            items = scan.Items;
            float scale = 1f;
            try { using (var g = owner.CreateGraphics()) scale = g.DpiX / 96f; } catch { }
            Func<int, int> S = delegate(int px) { return (int)Math.Round(px * scale); };
            Text = "Limpiar el registro";
            Font = owner.Font;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            ClientSize = new Size(S(1000), S(560));
            MinimumSize = new Size(S(640), S(380));

            var top = new Panel();
            top.Dock = DockStyle.Top;
            top.Padding = new Padding(S(16), S(12), S(16), S(8));
            var title = new Label();
            title.AutoSize = true;
            title.Font = Own(new Font(Font.FontFamily, Font.Size + 2, FontStyle.Bold));
            title.Text = "Entradas viejas que quedaron después de actualizar";
            title.Location = new Point(S(16), S(12));
            var lblNotes = new Label();
            lblNotes.AutoSize = false;
            var notes = new List<string>();
            notes.Add("Se borra sólo lo marcado. De cada programa se guarda antes una copia de su entrada (.reg, doble clic para volver a ponerla); " +
                      "los controladores viejos se quitan del almacén de Windows, que se niega si un dispositivo los usa. La versión última de cada " +
                      "programa y controlador no se toca nunca.");
            foreach (string n in scan.Notes) notes.Add("⚠ " + n);
            lblNotes.Text = string.Join("\r\n", notes.ToArray());
            Theme.SetRole(lblNotes, Theme.Role.Sub);
            top.Controls.AddRange(new Control[] { title, lblNotes });
            top.Resize += delegate
            {
                int w = Math.Max(S(200), top.ClientSize.Width - S(32));
                var size = TextRenderer.MeasureText(lblNotes.Text, lblNotes.Font, new Size(w, 0), TextFormatFlags.WordBreak);
                lblNotes.Bounds = new Rectangle(S(16), title.Bottom + S(6), w, size.Height + S(4));
                top.Height = lblNotes.Bottom + S(10);
            };

            grid.Dock = DockStyle.Fill;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.MultiSelect = false;
            grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            grid.ColumnHeadersHeight = S(32);
            grid.RowTemplate.Height = S(28);
            grid.DefaultCellStyle.Padding = new Padding(S(4), 0, S(4), 0);
            grid.ColumnHeadersDefaultCellStyle.Font = Own(new Font(Font, FontStyle.Bold));
            grid.ShowCellToolTips = true;
            try { typeof(DataGridView).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(grid, true, null); } catch { }
            var chk = new DataGridViewCheckBoxColumn();
            chk.HeaderText = "";
            chk.Width = S(34);
            chk.Resizable = DataGridViewTriState.False;
            grid.Columns.Add(chk);
            foreach (string col in new[] { "Tipo", "Nombre", "Se borra", "Queda", "Motivo" })
            {
                var c = new DataGridViewTextBoxColumn();
                c.HeaderText = col;
                c.ReadOnly = true;
                c.SortMode = DataGridViewColumnSortMode.NotSortable;
                grid.Columns.Add(c);
            }
            grid.Columns[1].Width = S(96);
            grid.Columns[2].Width = S(300);
            grid.Columns[3].Width = S(110);
            grid.Columns[4].Width = S(110);
            grid.Columns[5].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[5].MinimumWidth = S(200);
            foreach (var it in items)
            {
                int i = grid.Rows.Add(it.CanDelete && it.Selected, it.KindText, it.Name, it.OldVersion, it.KeepVersion, it.Reason);
                var row = grid.Rows[i];
                row.Tag = it;
                row.Cells[0].ReadOnly = !it.CanDelete;
                foreach (DataGridViewCell cell in row.Cells) cell.ToolTipText = it.Where + "\r\n" + it.Reason;
                if (!it.CanDelete) row.DefaultCellStyle.ForeColor = Theme.SubText;
            }
            // La casilla cambia el modelo enseguida (sin esperar a salir de la celda).
            grid.CurrentCellDirtyStateChanged += delegate { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
            grid.CellValueChanged += delegate(object s, DataGridViewCellEventArgs e)
            {
                if (e.RowIndex < 0 || e.ColumnIndex != 0) return;
                var it = grid.Rows[e.RowIndex].Tag as CleanupItem;
                if (it != null && it.CanDelete) it.Selected = Convert.ToBoolean(grid.Rows[e.RowIndex].Cells[0].Value);
                UpdateCount();
            };

            // El detalle de la fila elegida (el motivo entero y dónde está), debajo de la lista.
            var detail = new Label();
            detail.Dock = DockStyle.Bottom;
            detail.AutoSize = false;
            detail.Height = S(64);
            detail.Padding = new Padding(S(16), S(8), S(16), S(6));
            Theme.SetRole(detail, Theme.Role.Sub);
            grid.SelectionChanged += delegate
            {
                var it = grid.CurrentRow == null ? null : grid.CurrentRow.Tag as CleanupItem;
                detail.Text = it == null ? "" : it.Name + " " + it.OldVersion + " — " + it.Reason + "\r\n" + it.Where;
            };

            var bottom = new Panel();
            bottom.Dock = DockStyle.Bottom;
            bottom.Height = S(56);
            bottom.Padding = new Padding(S(16), S(10), S(12), S(10));
            Theme.SetRole(bottom, Theme.Role.Surface);
            chkRestore.Text = "Crear un punto de restauración antes";
            chkRestore.AutoSize = true;
            chkRestore.Checked = restore && admin;
            chkRestore.Enabled = admin;
            chkRestore.Location = new Point(S(16), S(18));
            count.AutoSize = true;
            Theme.SetRole(count, Theme.Role.Sub);
            ok.Text = "Limpiar";
            ok.DialogResult = DialogResult.OK;
            ok.Size = new Size(S(120), S(34));
            ok.Font = Own(new Font(Font, FontStyle.Bold));
            Theme.SetRole(ok, Theme.Role.Good);
            var cancel = new Button();
            cancel.Text = "Cancelar";
            cancel.DialogResult = DialogResult.Cancel;
            cancel.Size = new Size(S(100), S(34));
            var markAll = new Button();
            markAll.Text = "Marcar todo";
            markAll.Size = new Size(S(120), S(34));
            markAll.Click += delegate { ToggleAll(); };
            bottom.Controls.AddRange(new Control[] { chkRestore, count, markAll, cancel, ok });
            bottom.Resize += delegate
            {
                int y = (bottom.ClientSize.Height - ok.Height) / 2;
                ok.Location = new Point(bottom.ClientSize.Width - S(12) - ok.Width, y);
                cancel.Location = new Point(ok.Left - S(8) - cancel.Width, y);
                markAll.Location = new Point(cancel.Left - S(8) - markAll.Width, y);
                chkRestore.Location = new Point(S(16), (bottom.ClientSize.Height - chkRestore.Height) / 2);
                count.Location = new Point(chkRestore.Right + S(16), (bottom.ClientSize.Height - count.Height) / 2);
            };
            AcceptButton = ok;
            CancelButton = cancel;

            Controls.Add(grid);
            Controls.Add(top);
            Controls.Add(detail);
            Controls.Add(bottom);
            Theme.Apply(this);
            UpdateCount();
        }

        void ToggleAll()
        {
            bool all = true;
            foreach (var it in items) if (it.CanDelete && !it.Selected) { all = false; break; }
            foreach (DataGridViewRow row in grid.Rows)
            {
                var it = row.Tag as CleanupItem;
                if (it == null || !it.CanDelete) continue;
                it.Selected = !all;
                row.Cells[0].Value = it.Selected;
            }
            UpdateCount();
        }

        void UpdateCount()
        {
            int n = 0, total = 0;
            foreach (var it in items) { if (it.CanDelete) total++; if (it.CanDelete && it.Selected) n++; }
            count.Text = n + " de " + total + " marcadas";
            ok.Enabled = n > 0;
        }
    }
}
