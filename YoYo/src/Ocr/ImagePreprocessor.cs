using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace YoYo.Ocr
{
    /// <summary>Подготовка картинки к распознаванию: поля, увеличение, при необходимости негатив.</summary>
    internal static class ImagePreprocessor
    {
        /// <summary>Поля вокруг текста: распознавание хуже читает текст, прижатый к краю картинки.</summary>
        public const int Margin = 12;

        /// <summary>Во сколько раз увеличить картинку; 0 — даже без увеличения не помещается в лимит движка.</summary>
        public static int ChooseScale(int width, int height, int maxDimension)
        {
            int scale = height <= 120 ? 3 : ((long)width * height <= 2000000L ? 2 : 1);
            while (scale >= 1 &&
                   ((width + 2 * Margin) * scale > maxDimension || (height + 2 * Margin) * scale > maxDimension))
                scale--;
            return scale;
        }

        /// <summary>Тёмный ли фон (светлый текст на тёмном): по средней яркости уменьшенной копии.</summary>
        public static bool IsDarkBackground(Bitmap source)
        {
            const int size = 16;
            using (var tiny = new Bitmap(size, size, PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(tiny))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBilinear;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(source, new Rectangle(0, 0, size, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel);
                }

                double sum = 0;
                for (int y = 0; y < size; y++)
                {
                    for (int x = 0; x < size; x++)
                    {
                        Color c = tiny.GetPixel(x, y);
                        sum += 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
                    }
                }
                return sum / (size * size) < 110;
            }
        }

        /// <summary>Добавляет поля, увеличивает и (опционально) инвертирует цвета — за один проход.</summary>
        public static Bitmap Prepare(Bitmap source, int scale, bool invert)
        {
            int innerWidth = source.Width * scale;
            int innerHeight = source.Height * scale;
            int margin = Margin * scale;

            var result = new Bitmap(innerWidth + 2 * margin, innerHeight + 2 * margin, PixelFormat.Format32bppArgb);
            try
            {
                Color background = EstimateBackground(source);
                if (invert) background = Color.FromArgb(255, 255 - background.R, 255 - background.G, 255 - background.B);

                using (var g = Graphics.FromImage(result))
                using (var attributes = new ImageAttributes())
                {
                    g.Clear(background);
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.SmoothingMode = SmoothingMode.HighQuality;

                    attributes.SetWrapMode(WrapMode.TileFlipXY);   // без размытой полосы по краям
                    if (invert) attributes.SetColorMatrix(InvertMatrix());

                    g.DrawImage(source, new Rectangle(margin, margin, innerWidth, innerHeight),
                        0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
                }
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        /// <summary>
        /// Цвет фона по четырём углам картинки: берётся средний по яркости, поэтому один угол,
        /// случайно попавший на букву, не окрашивает все поля в цвет текста.
        /// </summary>
        private static Color EstimateBackground(Bitmap source)
        {
            int right = source.Width - 1;
            int bottom = source.Height - 1;
            Color[] corners =
            {
                source.GetPixel(0, 0),
                source.GetPixel(right, 0),
                source.GetPixel(0, bottom),
                source.GetPixel(right, bottom)
            };
            Array.Sort(corners, (a, b) => Luma(a).CompareTo(Luma(b)));
            Color c = corners[1];
            return Color.FromArgb(255, c.R, c.G, c.B);
        }

        private static double Luma(Color c)
        {
            return 0.299 * c.R + 0.587 * c.G + 0.114 * c.B;
        }

        private static ColorMatrix InvertMatrix()
        {
            return new ColorMatrix(new float[][]
            {
                new float[] { -1, 0, 0, 0, 0 },
                new float[] { 0, -1, 0, 0, 0 },
                new float[] { 0, 0, -1, 0, 0 },
                new float[] { 0, 0, 0, 1, 0 },
                new float[] { 1, 1, 1, 0, 1 }
            });
        }
    }
}
