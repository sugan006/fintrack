namespace FinTrack.Api.Services.Chat;

public enum ChatIntentType
{
    Unsupported,
    SpendingTotal,
    IncomeTotal,
    SpendingByCategory,
    TopExpenses,
    Balance,
    CompareMonths,
    ListTransactions
}

// What the user is asking for. The AI only fills this in; every number comes from our database.
public record ChatIntent(
    ChatIntentType Intent,
    string? Category = null,
    string? Account = null,
    DateOnly? From = null,
    DateOnly? To = null,
    int? Limit = null);

// Everything the AI is allowed to see: the question and names. Never amounts or transactions.
public record ChatContext(
    string Question,
    DateOnly Today,
    IReadOnlyList<string> Accounts,
    IReadOnlyList<string> Categories);