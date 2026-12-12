using System.Globalization;
using System.Text.Json;

namespace FinTrack.Api.Services.Chat;

// Reads the JSON the AI replied with. Every provider uses this, so they all behave the same.
public static class ChatIntentParser
{
    private static readonly Dictionary<string, ChatIntentType> Intents = new(StringComparer.OrdinalIgnoreCase)
    {
        ["spending_total"] = ChatIntentType.SpendingTotal,
        ["income_total"] = ChatIntentType.IncomeTotal,
        ["spending_by_category"] = ChatIntentType.SpendingByCategory,
        ["top_expenses"] = ChatIntentType.TopExpenses,
        ["balance"] = ChatIntentType.Balance,
        ["compare_months"] = ChatIntentType.CompareMonths,
        ["list_transactions"] = ChatIntentType.ListTransactions,
        ["unsupported"] = ChatIntentType.Unsupported,
    };

    // null = the reply wasn't usable (no JSON, or no intent), so the caller can try another provider
    public static ChatIntent? Parse(string? reply)
    {
        var json = ExtractJsonObject(reply);
        if (json is null) return null;

        try
        {
            using var document = JsonDocument.Parse(json);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;

            var intentText = GetString(root, "intent");
            if (intentText is null) return null;

            // A working model that invents an intent name: treat it as a question we can't answer
            var intent = Intents.GetValueOrDefault(intentText, ChatIntentType.Unsupported);

            return new ChatIntent(
                intent,
                GetString(root, "category"),
                GetString(root, "account"),
                GetDate(root, "from"),
                GetDate(root, "to"),
                GetInt(root, "limit"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // Models sometimes wrap the JSON in ```json fences or add a sentence around it
    private static string? ExtractJsonObject(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        return start >= 0 && end > start ? text[start..(end + 1)] : null;
    }

    private static string? GetString(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind != JsonValueKind.String) return null;
        var text = value.GetString()?.Trim();
        return string.IsNullOrEmpty(text) ? null : text;
    }

    private static DateOnly? GetDate(JsonElement root, string name) =>
        DateOnly.TryParseExact(GetString(root, name), "yyyy-MM-dd", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out var date) ? date : null;

    private static int? GetInt(JsonElement root, string name)
    {
        if (!root.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number)) return number;
        if (value.ValueKind == JsonValueKind.String && int.TryParse(value.GetString(), out number)) return number;
        return null;
    }
}