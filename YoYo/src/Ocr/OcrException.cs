using System;

namespace YoYo.Ocr
{
    /// <summary>Сбой распознавания, текст которого можно сразу показать пользователю (что случилось и что делать).</summary>
    internal sealed class OcrException : Exception
    {
        public OcrException(string message) : base(message)
        {
        }
    }
}
