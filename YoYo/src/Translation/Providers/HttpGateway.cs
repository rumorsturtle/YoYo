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

            var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(20) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd(
                "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
            return client;
        }

        public static async Task<string> GetStringAsync(string url, CancellationToken ct)
        {
            using (HttpResponseMessage response = await Client.GetAsync(url, ct))
            {
                return await ReadBodyAsync(response, ct);
            }
        }

        public static async Task<string> PostFormAsync(string url, string field, string value, CancellationToken ct)
        {
            var form = new[] { new KeyValuePair<string, string>(field, value) };
            using (var content = new FormUrlEncodedContent(form))
            using (HttpResponseMessage response = await Client.PostAsync(url, content, ct))
            {
                return await ReadBodyAsync(response, ct);
            }
        }

        private static async Task<string> ReadBodyAsync(HttpResponseMessage response, CancellationToken ct)
        {
            if (!response.IsSuccessStatusCode)
            {
                int code = (int)response.StatusCode;
                throw new HttpRequestException("HTTP " + code + (code == 429 ? " (слишком много запросов)" : ""));
            }
            return await response.Content.ReadAsStringAsync(ct);
        }
    }
}
