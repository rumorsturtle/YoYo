using System.Collections.Generic;

namespace YoYo.Translation
{
    /// <summary>Итог перевода: текст и сведения о сбоях (для понятного сообщения пользователю).</summary>
    internal sealed class TranslationResult
    {
        private readonly object gate = new object();
        private readonly List<string> errors = new List<string>();
        private bool anySuccess;
        private int failedChunks;

        public string Text { get; set; } = "";

        /// <summary>Хотя бы один кусок текста переведён.</summary>
        public bool AnySuccess
        {
            get { lock (gate) return anySuccess; }
        }

        /// <summary>Сколько кусков текста не удалось перевести ни одним сервисом.</summary>
        public int FailedChunks
        {
            get { lock (gate) return failedChunks; }
        }

        public string[] Errors
        {
            get { lock (gate) return errors.ToArray(); }
        }

        public void MarkSuccess()
        {
            lock (gate) anySuccess = true;
        }

        public void MarkChunkFailed()
        {
            lock (gate) failedChunks++;
        }

        public void AddError(string message)
        {
            lock (gate)
            {
                if (!errors.Contains(message)) errors.Add(message);
            }
        }
    }
}
