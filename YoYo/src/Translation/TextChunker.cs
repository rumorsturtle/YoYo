using System.Collections.Generic;

namespace YoYo.Translation
{
    internal static class TextChunker
    {
        private static readonly char[] SentenceEnds = { '.', '!', '?' };

        /// <summary>Режет длинный текст на куски не длиннее max, по возможности по границам предложений.</summary>
        public static IEnumerable<string> Split(string text, int max)
        {
            text = text.Trim();
            while (text.Length > max)
            {
                int cut = text.LastIndexOfAny(SentenceEnds, max - 1);
                if (cut < max / 3)
                {
                    cut = text.LastIndexOf(' ', max - 1);
                    if (cut <= 0) cut = max - 1;
                }
                cut++;

                string piece = text.Substring(0, cut).Trim();
                if (piece.Length > 0) yield return piece;
                text = text.Substring(cut).Trim();
            }
            if (text.Length > 0) yield return text;
        }
    }
}
