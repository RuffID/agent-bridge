using System.Buffers.Text;
using System.Text.Json;

namespace AgentBridge.Tokenization;

/// <summary>Распознаёт только замкнутую форму inline-фотографии пользователя без connector-issued состояния.</summary>
internal static class InlineImageContent
{
    /// <summary>Не загружает URL и не декодирует изображение; неизвестные и повторяющиеся поля не получают доверия.</summary>
    internal static bool IsValid(JsonElement part)
    {
        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (JsonProperty property in part.EnumerateObject())
        {
            if (!seen.Add(property.Name))
            {
                return false;
            }

            if (property.Name is not ("type" or "image_url" or "detail"))
            {
                return false;
            }
        }

        if (!part.TryGetProperty("image_url", out JsonElement url) || url.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        if (part.TryGetProperty("detail", out JsonElement detail))
        {
            if (detail.ValueKind != JsonValueKind.String || detail.GetString() is not ("auto" or "low" or "high"))
            {
                return false;
            }
        }

        string value = url.GetString()!;
        int comma = value.IndexOf(',');
        if (comma < 0)
        {
            return false;
        }

        string header = value[..comma].ToLowerInvariant();
        if (header is not ("data:image/jpeg;base64" or "data:image/png;base64" or "data:image/webp;base64" or "data:image/gif;base64"))
        {
            return false;
        }

        return Base64.IsValid(value.AsSpan(comma + 1), out int decodedLength) && decodedLength > 0;
    }
}
