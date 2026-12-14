using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using YoYo.Core;
using YoYo.Translation.Providers;

namespace YoYo.Translation
{
    /// <summary>
    /// Перевод выбранным способом: одним сервисом или несколькими по очереди («Авто»).
    /// Если сервис не ответил, берётся следующий из режима. Абзацы переводятся параллельно (не более трёх запросов одновременно).
    /// </summary>
    internal sealed class TranslationService
    {
        private const int MaxParallelRequests = 3;
        private const int ChunkSize = 1200;
        private const int CacheLimit = 200;
        private const int AttemptsPerProvider = 2;
        private static readonly TimeSpan Cooldown = TimeSpan.FromSeconds(60);

        private readonly Dictionary<ITranslationProvider, DateTime> blockedUntil = new Dictionary<ITranslationProvider, DateTime>();
        private readonly Dictionary<string, string> cache = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly object gate = new object();

        public async Task<TranslationResult> TranslateAsync(IReadOnlyList<string> paragraphs, TranslationMode mode, CancellationToken ct)
        {
            var result = new TranslationResult();
            var limiter = new SemaphoreSlim(MaxParallelRequests);   // не держит системных ресурсов, Dispose не нужен

            Task<string>[] tasks = paragraphs
                .Select(p => TranslateParagraphAsync(p, mode, result, limiter, ct))
                .ToArray();

            string[] translated = await Task.WhenAll(tasks);
            result.Text = string.Join("\r\n\r\n", translated);
            return result;
        }

        private async Task<string> TranslateParagraphAsync(
            string paragraph, TranslationMode mode, TranslationResult result, SemaphoreSlim limiter, CancellationToken ct)
        {
            // Ключ кэша включает режим: перевод, сделанный одним сервисом, не выдаётся за перевод другого.
            string cacheKey = mode.Id + "\u0001" + paragraph;

            string cached;
            lock (gate)
            {
                if (cache.TryGetValue(cacheKey, out cached))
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
                    string translated = await TranslateChunkAsync(chunk, mode, result, ct);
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
                if (complete) Remember(cacheKey, joined);
                return joined;
            }
            finally
            {
                limiter.Release();
            }
        }

        private async Task<string> TranslateChunkAsync(string chunk, TranslationMode mode, TranslationResult result, CancellationToken ct)
        {
            foreach (ITranslationProvider provider in ProviderOrder(mode))
            {
                for (int attempt = 1; attempt <= AttemptsPerProvider; attempt++)
                {
                    ct.ThrowIfCancellationRequested();
                    try
                    {
                        string text = await provider.TranslateAsync(chunk, ct);
                        if (string.IsNullOrWhiteSpace(text)) throw new InvalidOperationException("пустой ответ");

                        lock (gate) blockedUntil[provider] = DateTime.MinValue;
                        result.MarkSuccess();
                        return text.Trim();
                    }
                    catch (OperationCanceledException) when (ct.IsCancellationRequested)
                    {
                        throw;
                    }
                    catch (Exception ex)
                    {
                        string reason = Describe(ex);
                        result.AddError(provider.Name + ": " + reason);
                        Logger.Warn("Перевод, " + provider.Name + ": " + reason);

                        // Повторяем только временные сбои; отказ, блокировку и таймаут повторять бессмысленно — сразу к следующему сервису.
                        if (!IsRetryable(ex) || attempt == AttemptsPerProvider) break;
                        await Task.Delay(400, ct);
                    }
                }

                lock (gate) blockedUntil[provider] = DateTime.UtcNow + Cooldown;
            }
            return null;
        }

        /// <summary>Порядок сервисов режима; недавно подводившие пробуются в последнюю очередь (но всё же пробуются).</summary>
        private List<ITranslationProvider> ProviderOrder(TranslationMode mode)
        {
            DateTime now = DateTime.UtcNow;
            lock (gate)
            {
                return mode.Providers
                    .OrderBy(p => IsBlocked(p, now) ? 1 : 0)
                    .ToList();
            }
        }

        private bool IsBlocked(ITranslationProvider provider, DateTime now)
        {
            DateTime until;
            return blockedUntil.TryGetValue(provider, out until) && until > now;
        }

        private void Remember(string key, string translation)
        {
            lock (gate)
            {
                if (cache.Count >= CacheLimit) cache.Clear();   // кэш ограничен, память не растёт
                cache[key] = translation;
            }
        }

        private static bool IsRetryable(Exception ex)
        {
            var translation = ex as TranslationException;
            if (translation != null) return translation.Retry;
            if (ex is TaskCanceledException || ex is TimeoutException) return false;   // нет ответа — повтор вряд ли поможет
            return ex is HttpRequestException;                                          // обрыв соединения — бывает временным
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
