using System.Text.Json;

namespace Jellyfin.Plugin.CcSync.ClipCorn.Model;

/// <summary>
/// A free-text list column such as <c>ANIMESEASON</c> or <c>SPECIALVERSION</c>
/// (<c>columnTypes/CCStringList.java</c>): a JSON array of strings, stored as <c>''</c> when empty.
/// Blank values are dropped, the rest trimmed and de-duplicated.
/// </summary>
public static class CcStringList
{
    public static bool TryParse(string? json, out IReadOnlyList<string> values)
    {
        values = [];

        if (string.IsNullOrWhiteSpace(json) || json == "[]")
        {
            return true;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            var list = new List<string>();
            foreach (var element in doc.RootElement.EnumerateArray())
            {
                if (element.ValueKind != JsonValueKind.String)
                {
                    return false;
                }

                var value = element.GetString()!.Trim();
                if (value.Length > 0 && !list.Contains(value, StringComparer.Ordinal))
                {
                    list.Add(value);
                }
            }

            values = list;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}
