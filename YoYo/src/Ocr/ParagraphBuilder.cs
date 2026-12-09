using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YoYo.Ocr
{
    /// <summary>
    /// Склеивает строки, найденные распознаванием, в связные абзацы.
    /// Если переводить каждую строку отдельно, предложение рвётся посередине и перевод получается «кривым».
    /// </summary>
    internal static class ParagraphBuilder
    {
        private static readonly Regex Spaces = new Regex(@"\s+", RegexOptions.Compiled);

        public static List<string> Build(IReadOnlyList<TextLine> lines)
        {
            var result = new List<string>();
            if (lines.Count == 0) return result;

            double minLeft = lines.Min(l => l.Left);
            double maxRight = lines.Max(l => l.Right);
            double width = System.Math.Max(1.0, maxRight - minLeft);

            var heights = lines.Select(l => l.Height).OrderBy(h => h).ToList();
            double medianHeight = System.Math.Max(1.0, heights[heights.Count / 2]);

            var paragraphs = new List<StringBuilder>();
            StringBuilder current = null;

            for (int i = 0; i < lines.Count; i++)
            {
                TextLine line = lines[i];
                bool startNew = current == null;

                if (!startNew)
                {
                    TextLine prev = lines[i - 1];
                    bool bigGap = line.Top - prev.Bottom > medianHeight * 0.8;
                    double prevFill = (prev.Right - minLeft) / width;

                    // Новый абзац: заметный зазор; короткая строка, закончившая предложение;
                    // очень короткая строка (заголовок, пункт списка) перед строкой с большой буквы.
                    startNew = bigGap
                               || (prevFill < 0.88 && EndsSentence(prev.Text))
                               || (prevFill < 0.45 && StartsNewItem(line.Text));
                }

                if (startNew)
                {
                    current = new StringBuilder(line.Text);
                    paragraphs.Add(current);
                }
                else
                {
                    Append(current, line.Text);
                }
            }

            foreach (var p in paragraphs)
            {
                string text = Spaces.Replace(p.ToString(), " ").Trim();
                if (text.Any(char.IsLetterOrDigit)) result.Add(text);
            }
            return result;
        }

        private static bool EndsSentence(string s)
        {
            s = s.TrimEnd();
            if (s.Length == 0) return false;
            char c = s[s.Length - 1];
            return c == '.' || c == '!' || c == '?' || c == ':' || c == ';' || c == '"' || c == '”' || c == '…';
        }

        private static bool StartsNewItem(string s)
        {
            if (s.Length == 0) return false;
            char c = s[0];
            return char.IsUpper(c) || char.IsDigit(c) || c == '•' || c == '-' || c == '*' || c == '–' || c == '—';
        }

        private static void Append(StringBuilder paragraph, string next)
        {
            int n = paragraph.Length;
            bool hyphenated = n > 1 && paragraph[n - 1] == '-' && char.IsLetter(paragraph[n - 2])
                              && next.Length > 0 && char.IsLower(next[0]);
            if (hyphenated)
            {
                paragraph.Length = n - 1;   // «trans-» + «lation» → «translation»
                paragraph.Append(next);
            }
            else
            {
                paragraph.Append(' ').Append(next);
            }
        }
    }
}
