using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using YoYo.Translation.Providers;

namespace YoYo.Translation
{
    /// <summary>
    /// Перевод с несколькими сервисами по очереди: если один не ответил или заблокировал,
    /// берётся следующий. Абзацы переводятся параллельно (не более трёх запросов одновременно).
    /// </summary>
    internal sealed class TranslationService
    {
        private const int MaxParallelRequests = 3;
        private const int ChunkSize = 1200;
        private const int CacheLimit = 200;
        private const int AttemptsPerProvider = 2;
        private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);

        private readonly ITranslationProvider[] providers =
        {
            new GoogleGtxProvider(),
            new GoogleLegacyProvider(),
            new MyMemoryProvider()
        };

        private readonly DateTime[] blockedUntil;
        private readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly object gate = new object();

        public TranslationService()
        {
            blockedUntil = new DateTime[providers.Length];
        }

        public async Task<TranslationResult> TranslateAsync(IReadOnlyList<string> paragraphs, CancellationToken ct)
        {
            var result = new TranslationResult();
            var limiter = new SemaphoreSlim(MaxParallelRequests);   // не держит системных ресурсов, Dispose не нужен

            Task<string>[] tasks = paragraphs
                .Select(p => TranslateParagraphAsync(p, result, limiter, ct))
                .ToArray();

            string[] translated = await Task.WhenAll(tasks);
            result.Text = string.Join("\r\n\r\n", translated);
            return result;
        }

        private async Task<string> TranslateParagraphAsync(
            string paragraph, TranslationResult result, SemaphoreSlim limiter, CancellationToken ct)
        {
            string cached;
            lock (gate)
            {
                if (cache.TryGetValue(paragraph, out cached))
                {
                    result.MarkSuccess();
                    return cached;
                }
            }

            await limiter.WaitAsync(ct);
            try
            {
                var parts = new List<string>();
                bool complete = true;

                foreach (string chunk in TextChunker.Split(paragraph, ChunkSize))
                {
                    string translated = await TranslateChunkAsync(chunk, result, ct);
                    if (translated == null)
                    {
                        complete = false;
                        result.MarkChunkFailed();
                        parts.Add(chunk);   // не переведённое показываем как есть
                    }
                    else
                    {
                        parts.Add(translated);
                    }
                }

                string joined = string.Join(" ", parts);
                if (complete) Remember(paragraph, joined);
                return joined;
            }
            finally
            {
                limiter.Release();
            }
        }

        private async Task<string> TranslateChunkAsync(string chunk, TranslationResult result, CancellationToken ct)
        {
            foreach (int index in ProviderOrder())
            {
                ITranslationProvider provider = providers[index];

                for (int attempt = 1; attempt <= AttemptsPerProvider; attempt++)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        string text = await provider.TranslateAsync(chunk, ct);
                        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("пустой ответ");

                        lock (gate) blockedUntil[index] = DateTime.MinValue;
                        result.MarkSuccess();
                        return text.Trim();
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        result.AddError(provider.Name + ": " + Describe(ex));
                        if (attempt < AttemptsPerProvider) await Task.Delay(400, ct);
                    }
                }

                lock (gate) blockedUntil[index] = DateTime.UtcNow + Cooldown;
            }
            return null;
        }

        /// <summary>Сервисы, которые недавно подвели, пробуем в последнюю очередь (но всё же пробуем).</summary>
        private List<int> ProviderOrder()
        {
            DateTime now = DateTime.UtcNow;
            lock (gate)
            {
                return Enumerable.Range(0, providers.Length)
                    .OrderBy(i => blockedUntil[i] > now ? 1 : 0)
                    .ToList();
            }
        }

        private void Remember(string source, string translation)
        {
            lock (gate)
            {
                if (cache.Count >= CacheLimit) cache.Clear();   // кэш ограничен, память не растёт
                cache[source] = translation;
            }
        }

        private static string Describe(Exception ex)
        {
            if (ex is TaskCanceledException || ex is TimeoutException) return "нет ответа (таймаут)";
            if (ex is JsonException) return "неожиданный ответ сервера (возможно, блокировка)";

            var http = ex as HttpRequestException;
            if (http != null && http.InnerException != null) return http.Message + " (" + http.InnerException.Message + ")";
            return ex.Message;
        }
    }
}
