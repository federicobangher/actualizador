// 2.0.79: el panel con desplazamiento de Opciones y de la confirmación, y los campos que la rueda del mouse no cambia sin querer.
using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Actualizador.App
{
    /// <summary>
    /// Panel de arriba hacia abajo con desplazamiento. Al correr la barra, Windows mueve lo que ya estaba dibujado y pide a cada control
    /// que pinte lo que quedó al descubierto; en equipos lentos esos pedidos se atrasan y quedan pedazos de otros controles encima
    /// (pedido del usuario, 29/12/2026: «en algunas computadoras no corre bien todas las opciones»). Después de cada paso se redibuja
    /// todo lo visible de una vez, antes del paso siguiente.
    /// </summary>
    sealed class ScrollPanel : FlowLayoutPanel
    {
        const int WM_HSCROLL = 0x0114, WM_VSCROLL = 0x0115;
        const uint RDW_INVALIDATE = 0x0001, RDW_ERASE = 0x0004, RDW_ALLCHILDREN = 0x0080, RDW_UPDATENOW = 0x0100;

        [DllImport("user32.dll")]
        static extern bool RedrawWindow(IntPtr hWnd, IntPtr lprcUpdate, IntPtr hrgnUpdate, uint flags);

        public ScrollPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        static bool OnWindows { get { return Environment.OSVersion.Platform == PlatformID.Win32NT; } }

        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);
            if (m.Msg == WM_VSCROLL || m.Msg == WM_HSCROLL) RepaintAll();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            RepaintAll();
        }

        /// <summary>Desplaza como la rueda del mouse (la usan los campos de adentro, que no cambian de valor con la rueda).</summary>
        public void WheelBy(int delta)
        {
            if (!VerticalScroll.Visible) return;
            int y = Math.Max(0, -AutoScrollPosition.Y - delta);
            AutoScrollPosition = new System.Drawing.Point(-AutoScrollPosition.X, y);
            RepaintAll();
        }

        void RepaintAll()
        {
            if (!IsHandleCreated) return;
            if (!OnWindows) { Refresh(); return; }
            try { RedrawWindow(Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW); }
            catch (Exception) { Refresh(); }
        }

        /// <summary>El panel con desplazamiento que contiene a <paramref name="c"/>, o null.</summary>
        public static ScrollPanel Of(Control c)
        {
            for (var p = c == null ? null : c.Parent; p != null; p = p.Parent)
            {
                var s = p as ScrollPanel;
                if (s != null) return s;
            }
            return null;
        }
    }

    /// <summary>
    /// Lista desplegable que, cerrada, no cambia de opción con la rueda del mouse: la rueda mueve la ventana. Antes, al recorrer
    /// Opciones con la rueda, pasar por encima de «Tema» o de «Todos los días» los cambiaba sin querer.
    /// </summary>
    sealed class WheelSafeCombo : ComboBox
    {
        const int WM_MOUSEWHEEL = 0x020A;

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_MOUSEWHEEL && !DroppedDown)
            {
                var panel = ScrollPanel.Of(this);
                if (panel != null)
                {
                    panel.WheelBy((short)(((long)m.WParam >> 16) & 0xFFFF));
                    m.Result = IntPtr.Zero;
                    return;
                }
            }
            base.WndProc(ref m);
        }
    }

    /// <summary>Campo numérico que sólo cambia con la rueda si se está escribiendo en él; si no, la rueda mueve la ventana.</summary>
    class WheelSafeNumber : NumericUpDown
    {
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            var panel = ContainsFocus ? null : ScrollPanel.Of(this);
            if (panel == null) { base.OnMouseWheel(e); return; }
            var h = e as HandledMouseEventArgs;
            if (h != null) h.Handled = true;
            panel.WheelBy(e.Delta);
        }
    }
}
