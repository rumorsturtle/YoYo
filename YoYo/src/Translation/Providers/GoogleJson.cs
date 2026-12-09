using System.Text;
using System.Text.Json;

namespace YoYo.Translation.Providers
{
    /// <summary>Разбор ответов Google Translate (у двух адресов форматы немного различаются).</summary>
    internal static class GoogleJson
    {
        public static string ExtractText(string json)
        {
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                JsonElement root = document.RootElement;
                var text = new StringBuilder();

                if (root.ValueKind == JsonValueKind.Object)
                {
                    // {"sentences":[{"trans":"...","orig":"..."}, ...]}
                    JsonElement sentences;
                    if (root.TryGetProperty("sentences", out sentences) && sentences.ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement sentence in sentences.EnumerateArray())
                        {
                            JsonElement trans;
                            if (sentence.ValueKind == JsonValueKind.Object &&
                                sentence.TryGetProperty("trans", out trans) &&
                                trans.ValueKind == JsonValueKind.String)
                                text.Append(trans.GetString());
                        }
                    }
                }
                else if (root.ValueKind == JsonValueKind.Array)
                {
                    // ["перевод"]  или  [["перевод","en"]]
                    foreach (JsonElement item in root.EnumerateArray())
                    {
                        if (item.ValueKind == JsonValueKind.String)
                            text.Append(item.GetString());
                        else if (item.ValueKind == JsonValueKind.Array && item.GetArrayLength() > 0 &&
                                 item[0].ValueKind == JsonValueKind.String)
                            text.Append(item[0].GetString());
                    }
                }
                return text.ToString();
            }
        }
    }
}
