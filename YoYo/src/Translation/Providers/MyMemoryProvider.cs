using System;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace YoYo.Translation.Providers
{
    /// <summary>Третий, независимый от Google сервис. Принимает не более ~500 символов за запрос.</summary>
    internal sealed class MyMemoryProvider : ITranslationProvider
    {
        private const int MaxPiece = 450;

        public string Name
        {
            get { return "MyMemory"; }
        }

        public async Task<string> TranslateAsync(string text, CancellationToken ct)
        {
            var result = new StringBuilder();
            foreach (string piece in TextChunker.Split(text, MaxPiece))
            {
                string url = "https://api.mymemory.translated.net/get?q=" + Uri.EscapeDataString(piece) +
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
                    if (code != 200) throw new InvalidOperationException("ответ сервиса: " + code);
                }

                string translated = root.GetProperty("responseData").GetProperty("translatedText").GetString();
                if (string.IsNullOrWhiteSpace(translated) ||
                    translated.StartsWith("MYMEMORY WARNING", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("лимит сервиса исчерпан");

                return WebUtility.HtmlDecode(translated);
            }
        }
    }
}
