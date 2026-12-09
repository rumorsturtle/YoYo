namespace YoYo.Ocr
{
    /// <summary>Одна строка текста, найденная распознаванием, с положением на картинке.</summary>
    internal readonly struct TextLine
    {
        public readonly string Text;
        public readonly double Left;
        public readonly double Right;
        public readonly double Top;
        public readonly double Bottom;

        public TextLine(string text, double left, double right, double top, double bottom)
        {
            Text = text;
            Left = left;
            Right = right;
            Top = top;
            Bottom = bottom;
        }

        public double Height
        {
            get { return Bottom - Top; }
        }
    }
}
