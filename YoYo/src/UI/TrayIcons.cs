using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Reflection;
using System.Windows.Forms;
using YoYo.Core;
using YoYo.Interop;

namespace YoYo.UI
{
    internal static class TrayIcons
    {
        /// <summary>Значок для трея: берётся из встроенного app.ico нужного размера. Вызывающий обязан освободить Icon.</summary>
        public static Icon Create()
        {
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico"))
                {
                    if (stream != null) return new Icon(stream, SystemInformation.SmallIconSize);
                }
            }
            catch (Exception ex)
            {
                Logger.Error(ex);
            }
            return CreateFallback();
        }

        /// <summary>Запасной значок (буква «Y» на синем круге) — на случай, если встроенный не загрузился.</summary>
        private static Icon CreateFallback()
        {
            using (var bitmap = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bitmap))
                using (var circle = new SolidBrush(Color.FromArgb(0, 102, 204)))
                using (var font = new Font("Arial", 18, FontStyle.Bold, GraphicsUnit.Pixel))
                using (var format = new StringFormat())
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    g.Clear(Color.Transparent);
                    g.FillEllipse(circle, 1, 1, 30, 30);

                    format.Alignment = StringAlignment.Center;
                    format.LineAlignment = StringAlignment.Center;
                    g.DrawString("Y", font, Brushes.White, new RectangleF(0, 0, 32, 32), format);
                }

                // Icon.FromHandle не владеет дескриптором, поэтому делаем копию и сразу освобождаем исходный.
                IntPtr handle = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(handle))
                    {
                        return (Icon)temporary.Clone();
                    }
                }
                finally
                {
                    Win32.DestroyIcon(handle);
                }
            }
        }
    }
}
