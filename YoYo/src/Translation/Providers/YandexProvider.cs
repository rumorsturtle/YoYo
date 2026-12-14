using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>
    /// Яндекс Переводчик через открытый адрес, который использует мобильное приложение (ключ и регистрация не нужны).
    /// Это НЕОФИЦИАЛЬНЫЙ путь: официальный API платный. Яндекс может изменить или закрыть адрес без предупреждения,
    /// тогда сервис просто ответит ошибкой, а в режиме «Авто» программа возьмёт следующий сервис.
    /// Формат запроса взят из открытых программ, которые работают с этим адресом.
    /// </summary>
    internal sealed class YandexProvider : ITranslationProvider
    {
        public const string DefaultUrl = "https://translate.yandex.net/api/v1/tr.json/translate";

        private const string UserAgent = "ru.yandex.translate/22.11.8.22364114 (samsung SM-A505GM; Android 12)";

        // В разных открытых программах идентификатор сеанса называется по-разному: пробуем оба названия.
        private static readonly string[] SessionParameters = { "sid", "ucid" };

        private readonly string url;
        private readonly string session = Guid.NewGuid().ToString("N");   // случайный код сеанса, нигде не регистрируется
        private int counter;
        private int preferredParameter;   // какое название приняло сервис в прошлый раз

        public YandexProvider(string url = DefaultUrl)
        {
            this.url = url;
        }

        public string Name
        {
            get { return "Яндекс"; }
        }

        public async Task<string> TranslateAsync(string text, CancellationToken ct)
        {
            var form = new[]
            {
                new KeyValuePair<string, string>("text", text),
                new KeyValuePair<string, string>("lang", TranslationDefaults.Source + "-" + TranslationDefaults.Target)
            };

            TranslationException lastRejection = null;
            for (int i = 0; i < SessionParameters.Length; i++)
            {
                int index = (preferredParameter + i) % SessionParameters.Length;
                string id = session + "-" + Interlocked.Increment(ref counter) + "-0";
                string requestUrl = url + "?" + SessionParameters[index] + "=" + id + "&srv=android&format=text";

                try
                {
                    string json = await HttpGateway.PostFormAsync(requestUrl, form, UserAgent, ct);
                    string result = Parse(json);
                    preferredParameter = index;
                    return result;
                }
                catch (TranslationException ex) when (!ex.Retry)
                {
                    // Сервис ответил отказом (формат не принят) — пробуем второе название параметра.
                    lastRejection = ex;
                }
            }
            throw lastRejection;
        }

        private static string Parse(string json)
        {
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                JsonElement root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                    throw new TranslationException("неожиданный ответ сервера", false);

                JsonElement code;
                if (root.TryGetProperty("code", out code) && code.ValueKind == JsonValueKind.Number && code.GetInt32() != 200)
                {
                    JsonElement message;
                    string detail = root.TryGetProperty("message", out message) && message.ValueKind == JsonValueKind.String
                        ? ": " + message.GetString() : "";
                    throw new TranslationException("ответ сервиса " + code.GetInt32() + detail, false);
                }

                JsonElement texts;
                if (!root.TryGetProperty("text", out texts) || texts.ValueKind != JsonValueKind.Array)
                    throw new TranslationException("в ответе нет перевода", false);

                var result = new StringBuilder();
                foreach (JsonElement item in texts.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.String) continue;
                    if (result.Length > 0) result.Append(' ');
                    result.Append(item.GetString());
                }
                return result.ToString();
            }
        }
    }
}
