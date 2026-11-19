using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Windows.Forms;

namespace PoeLevelingOverlay
{
    /// <summary>
    /// The small cog in the overlay's top-right corner. The overlay itself lets every click
    /// through to the game, so the cog is its own tiny window that can be clicked.
    /// </summary>
    class CogForm : LayeredForm
    {
        bool hover;
        int opacityPercent = 100;

        public event EventHandler Clicked;

        public CogForm() : base(false)
        {
            Text = "PoE Leveling Overlay Cog";
            Cursor = Cursors.Hand;
            Size = new Size(18, 18);
        }

        /// <summary>Moves the cog to the given screen rectangle and matches the overlay's opacity.</summary>
        public void Place(Rectangle bounds, int overlayOpacity)
        {
            // Never let the cog fade so far that it cannot be found again.
            int opacity = Math.Max(50, overlayOpacity);
            bool redraw = bounds.Size != Size || opacity != opacityPercent;

            opacityPercent = opacity;
            Bounds = bounds;
            if (redraw) Redraw();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Redraw();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Redraw();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = false;
            Redraw();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Left && Clicked != null) Clicked(this, EventArgs.Empty);
        }

        void Redraw()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;

            using (Bitmap bmp = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    // The backing square also makes the whole button clickable, not just the cog's teeth.
                    using (SolidBrush back = new SolidBrush(Color.FromArgb(hover ? 190 : 70, 40, 40, 48)))
                    {
                        g.FillRectangle(back, 0, 0, Width, Height);
                    }

                    Color color = hover ? Color.FromArgb(240, 208, 144) : Color.FromArgb(185, 185, 190);
                    DrawGear(g, new RectangleF(0, 0, Width, Height), color);
                }
                SetBitmap(bmp, opacityPercent);
            }
        }

        static void DrawGear(Graphics g, RectangleF r, Color color)
        {
            const int teeth = 8;
            float cx = r.X + r.Width / 2f;
            float cy = r.Y + r.Height / 2f;
            float outer = r.Width * 0.40f;
            float inner = outer * 0.72f;
            float hole = outer * 0.34f;

            PointF[] pts = new PointF[teeth * 4];
            for (int i = 0; i < teeth; i++)
            {
                double a = i * 2.0 * Math.PI / teeth;
                pts[i * 4 + 0] = Polar(cx, cy, inner, a - 0.30);
                pts[i * 4 + 1] = Polar(cx, cy, outer, a - 0.17);
                pts[i * 4 + 2] = Polar(cx, cy, outer, a + 0.17);
                pts[i * 4 + 3] = Polar(cx, cy, inner, a + 0.30);
            }

            using (GraphicsPath path = new GraphicsPath(FillMode.Alternate))
            using (SolidBrush brush = new SolidBrush(color))
            {
                path.AddPolygon(pts);
                path.AddEllipse(cx - hole, cy - hole, hole * 2f, hole * 2f);
                g.FillPath(brush, path);
            }
        }

        static PointF Polar(float cx, float cy, float radius, double angle)
        {
            return new PointF(cx + radius * (float)Math.Cos(angle), cy + radius * (float)Math.Sin(angle));
        }
    }
}
