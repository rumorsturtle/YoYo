using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace YoYo.Ocr.Tesseract
{
    /// <summary>
    /// Разбирает ответ Tesseract в формате TSV: слова (уровень 5) с рамками собираются в строки.
    /// Колонки: level, page_num, block_num, par_num, line_num, word_num, left, top, width, height, conf, text.
    /// Лишние и непонятные строки пропускаются, поэтому разбор не падает на неожиданном ответе.
    /// </summary>
    internal static class TsvParser
    {
        /// <summary>Слова с уверенностью ниже этого значения (в процентах) — обычно мусор от значков и рамок.</summary>
        private const double MinWordConfidence = 15;

        public static List<TextLine> Parse(string tsv)
        {
            var lines = new List<TextLine>();
            if (string.IsNullOrEmpty(tsv)) return lines;

            string currentKey = null;
            var text = new StringBuilder();
            double left = 0, top = 0, right = 0, bottom = 0;

            foreach (string rawRow in tsv.Split('\n'))
            {
                string row = rawRow.TrimEnd('\r');
                string[] f = row.Split('\t');
                if (f.Length < 12) continue;

                int level, page, block, par, lineNo, x, y, w, h;
                if (!int.TryParse(f[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out level) || level != 5) continue;
                if (!int.TryParse(f[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out page)) continue;
                if (!int.TryParse(f[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out block)) continue;
                if (!int.TryParse(f[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out par)) continue;
                if (!int.TryParse(f[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out lineNo)) continue;
                if (!int.TryParse(f[6], NumberStyles.Integer, CultureInfo.InvariantCulture, out x)) continue;
                if (!int.TryParse(f[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out y)) continue;
                if (!int.TryParse(f[8], NumberStyles.Integer, CultureInfo.InvariantCulture, out w)) continue;
                if (!int.TryParse(f[9], NumberStyles.Integer, CultureInfo.InvariantCulture, out h)) continue;

                double confidence;
                if (!double.TryParse(f[10], NumberStyles.Float, CultureInfo.InvariantCulture, out confidence)) continue;
                if (confidence < MinWordConfidence) continue;

                string word = string.Join("\t", f, 11, f.Length - 11).Trim();
                if (word.Length == 0) continue;

                string key = page + "." + block + "." + par + "." + lineNo;
                if (key != currentKey)
                {
                    Flush(lines, text, left, right, top, bottom);
                    currentKey = key;
                    left = x;
                    top = y;
                    right = x + w;
                    bottom = y + h;
                }
                else
                {
                    if (x < left) left = x;
                    if (y < top) top = y;
                    if (x + w > right) right = x + w;
                    if (y + h > bottom) bottom = y + h;
                }

                if (text.Length > 0) text.Append(' ');
                text.Append(word);
            }

            Flush(lines, text, left, right, top, bottom);
            return lines;
        }

        private static void Flush(List<TextLine> lines, StringBuilder text, double left, double right, double top, double bottom)
        {
            if (text.Length == 0) return;
            lines.Add(new TextLine(text.ToString(), left, right, top, bottom));
            text.Length = 0;
        }
    }
}
