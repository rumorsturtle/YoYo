using System;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>
    /// Сервис MyMemory: работает без регистрации, но с суточным лимитом (около 5000 символов) и более слабым качеством.
    /// Принимает не более ~500 символов за запрос.
    /// </summary>
    internal sealed class MyMemoryProvider : ITranslationProvider
    {
        public const string DefaultUrl = "https://api.mymemory.translated.net/get";

        private const int MaxPiece = 450;

        private readonly string baseUrl;

        public MyMemoryProvider(string baseUrl = DefaultUrl)
        {
            this.baseUrl = baseUrl;
        }

        public string Name
        {
            get { return "MyMemory"; }
        }

        public async Task<string> TranslateAsync(string text, CancellationToken ct)
        {
            var result = new StringBuilder();
            foreach (string piece in TextChunker.Split(text, MaxPiece))
            {
                string url = baseUrl + "?q=" + Uri.EscapeDataString(piece) +
                             "&langpair=" + TranslationDefaults.Source + "%7C" + TranslationDefaults.Target;
                string json = await HttpGateway.GetStringAsync(url, ct);
                result.Append(ParsePiece(json)).Append(' ');
            }
            return result.ToString().Trim();
        }

        private static string ParsePiece(string json)
        {
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                JsonElement root = document.RootElement;

                JsonElement status;
                if (root.TryGetProperty("responseStatus", out status))
                {
                    int code = 200;
                    if (status.ValueKind == JsonValueKind.Number)
                    {
                        code = status.GetInt32();
                    }
                    else if (status.ValueKind == JsonValueKind.String)
                    {
                        int parsed;
                        if (int.TryParse(status.GetString(), out parsed)) code = parsed;
                    }
                    if (code != 200) throw new TranslationException("ответ сервиса: " + code, false);
                }

                string translated = root.GetProperty("responseData").GetProperty("translatedText").GetString();
                if (string.IsNullOrWhiteSpace(translated) ||
                    translated.StartsWith("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase))
                    throw new TranslationException("лимит сервиса исчерпан (суточный лимит MyMemory)", false);

                return WebUtility.HtmlDecode(translated);
            }
        }
    }
}
