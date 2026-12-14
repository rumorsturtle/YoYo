using System;
using System.Drawing;
using System.Windows.Forms;
using YoYo.Core;
using YoYo.Interop;

namespace YoYo.UI
{
    /// <summary>
    /// Окно с результатом. Открывается сразу, текст обновляется по мере готовности
    /// («Распознаю…» → «Перевожу…» → перевод). Закрывается Esc, средней кнопкой или кликом мимо окна.
    /// </summary>
    internal sealed class ResultWindow : Form
    {
        private readonly AppSettings settings;
        private readonly TextBox textBox;
        private readonly ContextMenuStrip noMenu = new ContextMenuStrip();
        private readonly OutsideClickHook outsideClick;
        private readonly Pen borderPen;   // перо рамки создаётся один раз, а не при каждой перерисовке

        private Rectangle anchor = new Rectangle(100, 100, 400, 50);
        private Font textFont;
        private int textFontDpi;
        private bool movedByUser;
        private bool wasActivated;

        private bool dragging;
        private Point dragStartCursor;
        private Point dragStartLocation;

        public ResultWindow(AppSettings settings)
        {
            this.settings = settings;

            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            KeyPreview = true;
            Padding = new Padding(12);
            BackColor = settings.Scheme.Back;
            ForeColor = settings.Scheme.Fore;
            borderPen = new Pen(Color.FromArgb(160, settings.Scheme.Fore));

            textBox = new TextBox();
            textBox.Multiline = true;
            textBox.ReadOnly = true;
            textBox.BorderStyle = BorderStyle.None;
            textBox.Dock = DockStyle.Fill;
            textBox.BackColor = settings.Scheme.Back;
            textBox.ForeColor = settings.Scheme.Fore;
            textBox.ScrollBars = ScrollBars.None;
            textBox.ContextMenuStrip = noMenu;   // убирает стандартное меню, чтобы правая кнопка работала как «перетащить»
            textBox.TabStop = false;
            Controls.Add(textBox);

            textBox.MouseDown += OnPointerDown;
            textBox.MouseMove += OnPointerMove;
            textBox.MouseUp += OnPointerUp;
            MouseDown += OnPointerDown;
            MouseMove += OnPointerMove;
            MouseUp += OnPointerUp;

            outsideClick = new OutsideClickHook(this, Close);
        }

        /// <summary>Запоминает область, рядом с которой нужно показать окно (координаты экрана).</summary>
        public void PlaceNear(Rectangle screenArea)
        {
            anchor = screenArea;
        }

        public void SetText(string text)
        {
            if (IsDisposed) return;
            textBox.Text = text ?? "";
            Relayout();
            textBox.Select(0, 0);
        }

        // ---------- Жизненный цикл ----------

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Win32.WM_DPICHANGED) return;
            base.WndProc(ref m);
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            Relayout();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Relayout();
            textBox.Select(0, 0);
            Activate();
            outsideClick.Install();
        }

        protected override void OnActivated(EventArgs e)
        {
            base.OnActivated(e);
            wasActivated = true;
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            // Запасной вариант на случай, если глобальный перехват мыши не удалось включить.
            if (wasActivated && !outsideClick.IsInstalled && !IsDisposed) Close();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            outsideClick.Dispose();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape) Close();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                outsideClick.Dispose();
                noMenu.Dispose();
                borderPen.Dispose();
                if (textFont != null)
                {
                    textFont.Dispose();
                    textFont = null;
                }
            }
            base.Dispose(disposing);
        }

        // ---------- Перетаскивание правой кнопкой / закрытие средней ----------

        private void OnPointerDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Middle)
            {
                Close();
                return;
            }
            if (e.Button != MouseButtons.Right) return;

            dragging = true;
            dragStartCursor = Control.MousePosition;
            dragStartLocation = Location;
            ((Control)sender).Capture = true;
        }

        private void OnPointerMove(object sender, MouseEventArgs e)
        {
            if (!dragging) return;
            Point cursor = Control.MousePosition;
            movedByUser = true;
            Location = new Point(dragStartLocation.X + cursor.X - dragStartCursor.X,
                                 dragStartLocation.Y + cursor.Y - dragStartCursor.Y);
        }

        private void OnPointerUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            dragging = false;
            ((Control)sender).Capture = false;
        }

        // ---------- Размер и положение ----------

        private void EnsureFont(int dpi)
        {
            if (textFont != null && textFontDpi == dpi) return;

            var newFont = new Font("Tahoma", settings.FontSize * dpi / 72f, FontStyle.Regular, GraphicsUnit.Pixel);
            textBox.Font = newFont;
            if (textFont != null) textFont.Dispose();
            textFont = newFont;
            textFontDpi = dpi;
        }

        private void Relayout()
        {
            if (IsDisposed) return;

            Rectangle area = Screen.FromRectangle(anchor).WorkingArea;

            int dpi = 96;
            if (IsHandleCreated)
            {
                uint windowDpi = Win32.GetDpiForWindow(Handle);
                if (windowDpi >= 48) dpi = (int)windowDpi;
            }
            EnsureFont(dpi);

            int width = Math.Max(420, Math.Min(anchor.Width + 24, 800));
            width = Math.Min(width, area.Width - 20);

            int textWidth = width - Padding.Horizontal - 6;
            string text = textBox.Text.Length == 0 ? " " : textBox.Text;
            Size measured = TextRenderer.MeasureText(text, textFont, new Size(textWidth, 100000),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.TextBoxControl);

            int height = measured.Height + textFont.Height + Padding.Vertical;
            int maxHeight = Math.Max(150, (int)(area.Height * 0.7));
            bool needsScroll = height > maxHeight;
            if (needsScroll) height = maxHeight;
            textBox.ScrollBars = needsScroll ? ScrollBars.Vertical : ScrollBars.None;

            int x, y;
            if (movedByUser)
            {
                x = Left;
                y = Top;
            }
            else
            {
                x = Math.Max(area.Left + 5, Math.Min(anchor.Left, area.Right - width - 5));
                y = anchor.Bottom + 8;                                   // под выделенной областью
                if (y + height > area.Bottom - 5)
                {
                    int above = anchor.Top - height - 8;                // иначе над ней
                    y = above >= area.Top + 5 ? above : Math.Max(area.Top + 5, area.Bottom - height - 5);
                }
            }
            SetBounds(x, y, width, height);
        }
    }
}
