using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>Единственный HttpClient программы (повторное создание клиентов тратит сокеты и память).</summary>
    internal static class HttpGateway
    {
        private static readonly HttpClient Client = CreateClient();

        private static HttpClient CreateClient()
        {
            var handler = new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate | DecompressionMethods.Brotli,
                ConnectTimeout = TimeSpan.FromSeconds(8),
                PooledConnectionIdleTimeout = TimeSpan.FromSeconds(30),
                PooledConnectionLifetime = TimeSpan.FromMinutes(5)
            };

            var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
            return client;
        }

        public static async Task<string> GetStringAsync(string url, CancellationToken ct)
        {
            using (var request = new HttpRequestMessage(HttpMethod.Get, url))
            {
                return await SendAsync(request, ct);
            }
        }

        public static Task<string> PostFormAsync(string url, string field, string value, CancellationToken ct)
        {
            var form = new[] { new KeyValuePair<string, string>(field, value) };
            return PostFormAsync(url, form, null, ct);
        }

        /// <summary>POST с полями формы. userAgent — если нужно представиться иначе, чем остальные запросы (null — как обычно).</summary>
        public static async Task<string> PostFormAsync(string url, IEnumerable<KeyValuePair<string, string>> form,
            string userAgent, CancellationToken ct)
        {
            using (var content = new FormUrlEncodedContent(form))
            using (var request = new HttpRequestMessage(HttpMethod.Post, url) { Content = content })
            {
                if (userAgent != null) request.Headers.TryAddWithoutValidation("User-Agent", userAgent);
                return await SendAsync(request, ct);
            }
        }

        private static async Task<string> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            using (HttpResponseMessage response = await Client.SendAsync(request, ct))
            {
                if (!response.IsSuccessStatusCode)
                {
                    int code = (int)response.StatusCode;
                    string note = code == 429 ? " (слишком много запросов)" : (code == 403 ? " (доступ запрещён)" : "");
                    // 5xx — сбой на стороне сервиса, повтор может помочь; 4xx (в том числе 429) — повтор бесполезен.
                    throw new TranslationException("HTTP " + code + note, code >= 500);
                }
                return await response.Content.ReadAsStringAsync(ct);
            }
        }
    }
}
