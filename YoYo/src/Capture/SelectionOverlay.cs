using System;
using System.Drawing;
using System.Windows.Forms;
using YoYo.Interop;

namespace YoYo.Capture
{
    /// <summary>
    /// Окно на весь рабочий стол с «замороженным» снимком, на котором пользователь обводит текст.
    /// Снимком (Bitmap) окно не владеет — его освобождает вызывающий код.
    /// </summary>
    internal sealed class SelectionOverlay : Form
    {
        private const string HintText = "Обведите мышью текст для перевода.  Esc или правая кнопка — отмена";
        private const int MinSide = 6;

        private readonly Bitmap shot;
        private readonly Rectangle screenBounds;

        // Кисти, перо и шрифт создаются один раз, а не при каждой перерисовке.
        private readonly SolidBrush dimBrush = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
        private readonly SolidBrush hintBackBrush = new SolidBrush(Color.FromArgb(200, 0, 0, 0));
        private readonly Pen framePen = new Pen(Color.FromArgb(255, 0, 150, 255), 2);
        private readonly Font hintFont = new Font("Tahoma", 15, FontStyle.Regular, GraphicsUnit.Pixel);
        private SizeF hintSize = SizeF.Empty;

        private Point dragStart;
        private Rectangle selection = Rectangle.Empty;
        private bool dragging;
        private Rectangle? chosen;

        /// <summary>Вызывается при закрытии окна: выбранная область (в координатах снимка) или null при отмене.</summary>
        public event Action<Rectangle?> Finished;

        public SelectionOverlay(Bitmap shot, Rectangle screenBounds)
        {
            this.shot = shot;
            this.screenBounds = screenBounds;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Cursor = Cursors.Cross;
            Bounds = screenBounds;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        /// <summary>Принять готовую область (координаты снимка) — повторное нажатие Ё.</summary>
        public void AcceptRegion(Rectangle area)
        {
            var r = Rectangle.Intersect(area, new Rectangle(0, 0, shot.Width, shot.Height));
            if (r.Width < 4 || r.Height < 4) return;
            chosen = r;
            Close();
        }

        protected override void WndProc(ref Message m)
        {
            // Окно обязано точно лежать на рабочем столе — масштабирование при смене DPI отключено.
            if (m.Msg == Win32.WM_DPICHANGED) return;
            base.WndProc(ref m);
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Win32.SetWindowPos(Handle, Win32.HWND_TOPMOST,
                screenBounds.X, screenBounds.Y, screenBounds.Width, screenBounds.Height, Win32.SWP_SHOWWINDOW);
            Activate();
            Win32.SetForegroundWindow(Handle);
            Focus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            var handler = Finished;
            if (handler != null) handler(chosen);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Cancel();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Right)
            {
                Cancel();
                return;
            }
            if (e.Button != MouseButtons.Left) return;

            dragging = true;
            dragStart = e.Location;
            selection = Rectangle.Empty;
            Invalidate();   // убрать подсказку и прежнюю рамку
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!dragging) return;

            var previous = selection;
            int x1 = Clamp(Math.Min(dragStart.X, e.X), ClientSize.Width);
            int y1 = Clamp(Math.Min(dragStart.Y, e.Y), ClientSize.Height);
            int x2 = Clamp(Math.Max(dragStart.X, e.X), ClientSize.Width);
            int y2 = Clamp(Math.Max(dragStart.Y, e.Y), ClientSize.Height);
            selection = Rectangle.FromLTRB(x1, y1, x2, y2);

            // Перерисовываем только изменившуюся часть экрана.
            Invalidate(Rectangle.Inflate(Rectangle.Union(previous, selection), 6, 6));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!dragging || e.Button != MouseButtons.Left) return;
            dragging = false;

            if (selection.Width >= MinSide && selection.Height >= MinSide)
            {
                chosen = selection;
                Close();
            }
            else
            {
                selection = Rectangle.Empty;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.DrawImage(shot, 0, 0, shot.Width, shot.Height);

            if (selection.Width > 0 && selection.Height > 0)
            {
                // Затемняем всё вокруг рамки, сама область остаётся яркой.
                var full = ClientRectangle;
                g.FillRectangle(dimBrush, 0, 0, full.Width, selection.Top);
                g.FillRectangle(dimBrush, 0, selection.Bottom, full.Width, full.Height - selection.Bottom);
                g.FillRectangle(dimBrush, 0, selection.Top, selection.Left, selection.Height);
                g.FillRectangle(dimBrush, selection.Right, selection.Top, full.Width - selection.Right, selection.Height);
                g.DrawRectangle(framePen, selection);
            }
            else
            {
                g.FillRectangle(dimBrush, ClientRectangle);
                if (!dragging) DrawHint(g);
            }
        }

        private void DrawHint(Graphics g)
        {
            if (hintSize.IsEmpty) hintSize = g.MeasureString(HintText, hintFont);

            var primary = Screen.PrimaryScreen.Bounds;
            float x = primary.X - screenBounds.X + 24;
            float y = primary.Y - screenBounds.Y + 24;
            g.FillRectangle(hintBackBrush, x - 8, y - 6, hintSize.Width + 16, hintSize.Height + 12);
            g.DrawString(HintText, hintFont, Brushes.White, x, y);
        }

        private void Cancel()
        {
            chosen = null;
            Close();
        }

        private static int Clamp(int value, int max)
        {
            return Math.Max(0, Math.Min(value, max));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                dimBrush.Dispose();
                hintBackBrush.Dispose();
                framePen.Dispose();
                hintFont.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
