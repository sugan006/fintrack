using System.Globalization;
using FinTrack.Api.Entities;

namespace FinTrack.Api.Services.Chat;

// Turns a ChatIntent into an answer using templates. All numbers are calculated here,
// never by the AI. Pure code (no database), so every rule is easy to test.
public static class ChatAnswerBuilder
{
    private const int MaxRows = 20;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public const string HelpText =
        "I can answer questions about your money in FinTrack, for example:\n" +
        "• How much did I spend on food this month?\n" +
        "• Where did my money go last month?\n" +
        "• My 5 biggest expenses in November\n" +
        "• What's my total balance?\n" +
        "• Did I spend more this month than last month?\n" +
        "• Show my transport transactions last week";

    // The date range of transactions an intent needs (null = no transactions needed)
    public static (DateOnly From, DateOnly To)? DataRange(ChatIntent intent, DateOnly today) => intent.Intent switch
    {
        ChatIntentType.Unsupported or ChatIntentType.Balance => null,
        ChatIntentType.CompareMonths => (CompareMonths(intent, today).Previous.From, CompareMonths(intent, today).Current.To),
        _ => Period(intent, today),
    };

    public static ChatAnswer Build(
        ChatIntent intent,
        DateOnly today,
        IReadOnlyList<ChatAccount> accounts,
        IReadOnlyList<ChatCategory> categories,
        IReadOnlyList<ChatTransaction> transactions)
    {
        if (intent.Intent == ChatIntentType.Unsupported) return Reply(HelpText);

        // Names from the AI must match the user's real data
        ChatCategory? category = null;
        if (intent.Category is not null)
        {
            category = categories.FirstOrDefault(c => c.Name.Equals(intent.Category, StringComparison.OrdinalIgnoreCase));
            if (category is null)
                return Reply($"I couldn't find a category called \"{intent.Category}\". Your categories are: {string.Join(", ", categories.Select(c => c.Name))}.");
        }

        ChatAccount? account = null;
        if (intent.Account is not null)
        {
            account = accounts.FirstOrDefault(a => a.Name.Equals(intent.Account, StringComparison.OrdinalIgnoreCase));
            if (account is null)
                return Reply(accounts.Count == 0
                    ? "You don't have any accounts yet."
                    : $"I couldn't find an account called \"{intent.Account}\". Your accounts are: {string.Join(", ", accounts.Select(a => a.Name))}.");
        }

        // "How much did I spend on Salary?" really means income
        var type = intent.Intent;
        if (type == ChatIntentType.SpendingTotal && category?.Type == CategoryType.Income) type = ChatIntentType.IncomeTotal;
        if (type == ChatIntentType.IncomeTotal && category?.Type == CategoryType.Expense) type = ChatIntentType.SpendingTotal;

        var names = categories.ToDictionary(c => c.Id, c => c.Name);
        var accountNames = accounts.ToDictionary(a => a.Id, a => a.Name);

        IEnumerable<ChatTransaction> Filtered(DateOnly from, DateOnly to) => transactions.Where(t =>
            t.Date >= from && t.Date <= to &&
            (category is null || t.CategoryId == category.Id) &&
            (account is null || t.AccountId == account.Id));

        switch (type)
        {
            case ChatIntentType.Balance:
                return BalanceAnswer(accounts, account);

            case ChatIntentType.SpendingTotal:
            case ChatIntentType.IncomeTotal:
            {
                var (from, to) = Period(intent, today);
                var isIncome = type == ChatIntentType.IncomeTotal;
                var items = Filtered(from, to).Where(t => t.Type == (isIncome ? TransactionType.Income : TransactionType.Expense)).ToList();
                var period = PeriodLabel(from, to);
                var what = isIncome ? "income" : "expenses";
                if (items.Count == 0)
                    return Reply($"You have no {(category is null ? "" : category.Name + " ")}{what}{AccountPart(account, isIncome)} {period}.");

                var total = items.Sum(t => t.Amount);
                var text = isIncome
                    ? $"You received {Money(total)}{(category is null ? "" : " from " + category.Name)}{AccountPart(account, true)} {period} ({Count(items.Count)})."
                    : $"You spent {Money(total)}{(category is null ? "" : " on " + category.Name)}{AccountPart(account, false)} {period} ({Count(items.Count)}).";
                // Without a category, also show the breakdown
                var rows = category is null ? ByCategoryRows(items, names, total) : [];
                return new ChatAnswer(text, rows);
            }

            case ChatIntentType.SpendingByCategory:
            {
                var (from, to) = Period(intent, today);
                var items = Filtered(from, to).Where(t => t.Type == TransactionType.Expense).ToList();
                var period = PeriodLabel(from, to);
                if (items.Count == 0) return Reply($"You have no expenses{AccountPart(account, false)} {period}.");

                var total = items.Sum(t => t.Amount);
                var rows = ByCategoryRows(items, names, total);
                var top = rows[0];
                return new ChatAnswer(
                    $"You spent {Money(total)}{AccountPart(account, false)} {period}. The biggest share was {top.Label} ({Money(top.Amount)}, {Percent(top.Amount, total)}%).",
                    rows);
            }

            case ChatIntentType.TopExpenses:
            {
                var (from, to) = Period(intent, today);
                var limit = Math.Clamp(intent.Limit ?? 5, 1, MaxRows);
                var items = Filtered(from, to).Where(t => t.Type == TransactionType.Expense)
                    .OrderByDescending(t => t.Amount).ThenByDescending(t => t.Date).ThenByDescending(t => t.Id)
                    .Take(limit).ToList();
                var period = PeriodLabel(from, to);
                var what = category is null ? "expenses" : category.Name + " expenses";
                if (items.Count == 0) return Reply($"You have no {what}{AccountPart(account, false)} {period}.");

                var rows = items.Select(t => new ChatRow(Title(t, names), Detail(t, names, accountNames), t.Amount)).ToList();
                return new ChatAnswer(
                    items.Count == 1 ? $"Your biggest {Singular(what)} {period}:" : $"Your {items.Count} biggest {what} {period}:",
                    rows);
            }

            case ChatIntentType.CompareMonths:
            {
                var (current, previous) = CompareMonths(intent, today);
                var spentIn = (DateOnly from, DateOnly to) => Filtered(from, to).Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount);
                var now = spentIn(current.From, current.To);
                var before = spentIn(previous.From, previous.To);
                var nowLabel = MonthLabel(current.From);
                var beforeLabel = MonthLabel(previous.From);
                var on = category is null ? "" : " on " + category.Name;
                var rows = new List<ChatRow>
                {
                    new(nowLabel, null, now),
                    new(beforeLabel, null, before),
                };

                string text;
                if (now == 0 && before == 0)
                    text = $"You spent nothing{on} in {nowLabel} or {beforeLabel}.";
                else if (before == 0)
                    text = $"You spent {Money(now)}{on} in {nowLabel}, and nothing in {beforeLabel}.";
                else if (now == before)
                    text = $"You spent the same{on} in {nowLabel} and {beforeLabel}: {Money(now)}.";
                else
                {
                    var difference = Math.Abs(now - before);
                    var direction = now > before ? "more" : "less";
                    text = $"You spent {Money(now)}{on} in {nowLabel}: {Money(difference)} ({Percent(difference, before)}%) {direction} than {beforeLabel} ({Money(before)}).";
                }

                if (today >= current.From && today < current.To)
                    text += $" {current.From.ToString("MMMM", Invariant)} isn't over yet.";
                return new ChatAnswer(text, rows);
            }

            case ChatIntentType.ListTransactions:
            {
                var (from, to) = Period(intent, today);
                var limit = Math.Clamp(intent.Limit ?? 10, 1, MaxRows);
                var all = Filtered(from, to).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToList();
                var period = PeriodLabel(from, to);
                var what = category is null ? "transactions" : category.Name + " transactions";
                if (all.Count == 0) return Reply($"You have no {what}{InAccount(account)} {period}.");

                var shown = all.Take(limit).ToList();
                var rows = shown.Select(t => new ChatRow(Title(t, names), Detail(t, names, accountNames), IsMoneyIn(t) ? t.Amount : -t.Amount)).ToList();
                var text = all.Count > shown.Count
                    ? $"Your {shown.Count} most recent {what}{InAccount(account)} {period} (out of {all.Count}):"
                    : $"Your {what}{InAccount(account)} {period}:";
                return new ChatAnswer(text, rows);
            }

            default:
                return Reply(HelpText);
        }
    }

    private static ChatAnswer BalanceAnswer(IReadOnlyList<ChatAccount> accounts, ChatAccount? account)
    {
        if (account is not null) return Reply($"Your {account.Name} balance is {Money(account.Balance)}.");
        if (accounts.Count == 0) return Reply("You don't have any accounts yet.");

        var total = accounts.Sum(a => a.Balance);
        var rows = accounts.OrderByDescending(a => a.Balance).Take(MaxRows)
            .Select(a => new ChatRow(a.Name, null, a.Balance)).ToList();
        var text = accounts.Count == 1
            ? $"Your total balance is {Money(total)}."
            : $"Your total balance across {accounts.Count} accounts is {Money(total)}.";
        return new ChatAnswer(text, rows);
    }

    // ---- Periods ----

    // The requested period, cleaned up: defaults to this month, never reversed, at most a year
    public static (DateOnly From, DateOnly To) Period(ChatIntent intent, DateOnly today)
    {
        var from = intent.From;
        var to = intent.To;

        if (from is null && to is null) return (MonthStart(today), MonthEnd(today));
        from ??= MonthStart(to!.Value);
        to ??= from.Value > today ? MonthEnd(from.Value) : today;
        if (from > to) (from, to) = (to, from);
        if (to.Value.DayNumber - from.Value.DayNumber > 366) from = to.Value.AddDays(-365);
        // "This month" often comes back as the 1st..today: treat it as the whole month, so it reads "in December 2026"
        if (from.Value == MonthStart(today) && to.Value == today) to = MonthEnd(today);
        return (from.Value, to.Value);
    }

    private static ((DateOnly From, DateOnly To) Current, (DateOnly From, DateOnly To) Previous) CompareMonths(ChatIntent intent, DateOnly today)
    {
        var start = MonthStart(intent.To ?? intent.From ?? today);
        var previousStart = start.AddMonths(-1);
        return ((start, MonthEnd(start)), (previousStart, MonthEnd(previousStart)));
    }

    private static DateOnly MonthStart(DateOnly date) => new(date.Year, date.Month, 1);
    private static DateOnly MonthEnd(DateOnly date) => MonthStart(date).AddMonths(1).AddDays(-1);

    public static string PeriodLabel(DateOnly from, DateOnly to)
    {
        if (from == to) return $"on {from.ToString("d MMM yyyy", Invariant)}";
        if (from == MonthStart(from) && to == MonthEnd(from)) return $"in {MonthLabel(from)}";
        return $"from {from.ToString("d MMM yyyy", Invariant)} to {to.ToString("d MMM yyyy", Invariant)}";
    }

    private static string MonthLabel(DateOnly date) => date.ToString("MMMM yyyy", Invariant);

    // ---- Text helpers ----

    public static string Money(decimal amount) => "LKR " + amount.ToString("N2", Invariant);

    private static int Percent(decimal part, decimal total) =>
        total == 0 ? 0 : (int)Math.Round(part / total * 100, MidpointRounding.AwayFromZero);

    private static string Count(int count) => count == 1 ? "1 transaction" : $"{count} transactions";

    private static string Singular(string what) => what.EndsWith('s') ? what[..^1] : what;

    private static string AccountPart(ChatAccount? account, bool moneyIn) =>
        account is null ? "" : (moneyIn ? " into " : " from ") + account.Name;

    private static string InAccount(ChatAccount? account) => account is null ? "" : " in " + account.Name;

    private static bool IsMoneyIn(ChatTransaction t) => t.Type is TransactionType.Income or TransactionType.TransferIn;

    private static string Title(ChatTransaction t, Dictionary<int, string> categoryNames) =>
        !string.IsNullOrWhiteSpace(t.Description) ? t.Description
        : t.CategoryId is int id && categoryNames.TryGetValue(id, out var name) ? name
        : t.Type switch
        {
            TransactionType.TransferIn => "Transfer in",
            TransactionType.TransferOut => "Transfer out",
            _ => t.Type.ToString(),
        };

    private static string Detail(ChatTransaction t, Dictionary<int, string> categoryNames, Dictionary<int, string> accountNames)
    {
        var parts = new List<string> { t.Date.ToString("d MMM yyyy", Invariant) };
        if (t.Type is TransactionType.TransferIn or TransactionType.TransferOut) parts.Add("Transfer");
        else if (t.CategoryId is int id && categoryNames.TryGetValue(id, out var name)) parts.Add(name);
        if (accountNames.TryGetValue(t.AccountId, out var account)) parts.Add(account);
        return string.Join(" · ", parts);
    }

    private static List<ChatRow> ByCategoryRows(List<ChatTransaction> items, Dictionary<int, string> names, decimal total) =>
        items
            .GroupBy(t => t.CategoryId)
            .Select(g => new
            {
                Name = g.Key is int id && names.TryGetValue(id, out var name) ? name : "Uncategorized",
                Amount = g.Sum(t => t.Amount),
                Count = g.Count(),
            })
            .OrderByDescending(g => g.Amount)
            .Take(MaxRows)
            .Select(g => new ChatRow(g.Name, $"{Percent(g.Amount, total)}% · {Count(g.Count)}", g.Amount))
            .ToList();

    private static ChatAnswer Reply(string text) => new(text, []);
}