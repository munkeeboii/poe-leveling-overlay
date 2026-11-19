using System;
using System.Drawing;
using System.Windows.Forms;

namespace PoeLevelingOverlay
{
    /// <summary>
    /// A borderless, always-on-top window whose picture has per-pixel transparency
    /// and which never takes keyboard focus. Optionally lets mouse clicks pass through.
    /// </summary>
    class LayeredForm : Form
    {
        bool clickThrough;

        protected LayeredForm(bool clickThrough)
        {
            this.clickThrough = clickThrough;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
        }

        public bool ClickThrough
        {
            get { return clickThrough; }
            set
            {
                clickThrough = value;
                if (!IsHandleCreated) return;
                int ex = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
                if (value) ex |= Native.WS_EX_TRANSPARENT;
                else ex &= ~Native.WS_EX_TRANSPARENT;
                Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex);
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE | Native.WS_EX_TOPMOST;
                if (clickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void OnPaintBackground(PaintEventArgs e) { }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_MOUSEACTIVATE)
            {
                // Clicking or dragging must not pull focus out of the game.
                m.Result = (IntPtr)Native.MA_NOACTIVATE;
                return;
            }
            base.WndProc(ref m);
        }

        /// <summary>Shows the bitmap as the window's contents, resizing the window to fit it.</summary>
        protected void SetBitmap(Bitmap bmp, int opacityPercent)
        {
            if (!IsHandleCreated || IsDisposed) return;

            // Resize through the normal route first: the layered update below would change the
            // window's size without telling the form, leaving Size and Bounds out of date.
            if (Size != bmp.Size) Size = bmp.Size;

            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;
            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = Native.SelectObject(memDc, hBitmap);

                Native.SIZE size = new Native.SIZE();
                size.CX = bmp.Width;
                size.CY = bmp.Height;
                Native.POINT src = new Native.POINT();
                Native.POINT dst = new Native.POINT();
                dst.X = Left;
                dst.Y = Top;

                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION();
                blend.BlendOp = Native.AC_SRC_OVER;
                blend.SourceConstantAlpha = (byte)(Math.Max(0, Math.Min(100, opacityPercent)) * 255 / 100);
                blend.AlphaFormat = Native.AC_SRC_ALPHA;

                Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref blend, Native.ULW_ALPHA);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) Native.SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) Native.DeleteObject(hBitmap);
                Native.DeleteDC(memDc);
                Native.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }
    }

    static class Placement
    {
        /// <summary>
        /// Finds a spot for a window of the given size next to the anchor: to its right if
        /// there is room, otherwise left, below or above, always kept on the anchor's screen.
        /// </summary>
        public static Point Beside(Rectangle anchor, Size size, int gap)
        {
            Rectangle area = Screen.FromRectangle(anchor).WorkingArea;
            Point p;

            if (anchor.Right + gap + size.Width <= area.Right) p = new Point(anchor.Right + gap, anchor.Top);
            else if (anchor.Left - gap - size.Width >= area.Left) p = new Point(anchor.Left - gap - size.Width, anchor.Top);
            else if (anchor.Bottom + gap + size.Height <= area.Bottom) p = new Point(anchor.Left, anchor.Bottom + gap);
            else p = new Point(anchor.Left, anchor.Top - gap - size.Height);

            p.X = Math.Max(area.Left, Math.Min(area.Right - size.Width, p.X));
            p.Y = Math.Max(area.Top, Math.Min(area.Bottom - size.Height, p.Y));
            return p;
        }
    }
}
