using System;

namespace YoYo.Translation
{
    /// <summary>Отказ сервиса перевода. Retry говорит, есть ли смысл повторить тот же запрос (временный сбой) или сразу идти дальше.</summary>
    internal sealed class TranslationException : Exception
    {
        public TranslationException(string message, bool retry) : base(message)
        {
            Retry = retry;
        }

        public bool Retry { get; private set; }
    }
}
