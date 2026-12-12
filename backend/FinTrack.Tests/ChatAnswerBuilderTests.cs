using FinTrack.Api.Entities;
using FinTrack.Api.Services.Chat;
using static FinTrack.Api.Services.Chat.ChatIntentType;

namespace FinTrack.Tests;

public class ChatAnswerBuilderTests
{
    private static readonly DateOnly Today = new(2026, 12, 12);

    private static readonly List<ChatAccount> Accounts = [new(1, "Cash", 10_000m), new(2, "Bank", 150_000m)];

    private static readonly List<ChatCategory> Categories =
    [
        new(1, "Salary", CategoryType.Income),
        new(3, "Food", CategoryType.Expense),
        new(4, "Transport", CategoryType.Expense),
        new(5, "Bills", CategoryType.Expense),
    ];

    private static readonly List<ChatTransaction> Transactions =
    [
        new(1, new(2026, 12, 2), TransactionType.Expense, 1200m, 1, 3, "Lunch"),
        new(2, new(2026, 12, 5), TransactionType.Expense, 6500m, 2, 5, "Electricity bill"),
        new(3, new(2026, 12, 9), TransactionType.Expense, 300m, 1, 4, "Bus"),
        new(4, new(2026, 11, 25), TransactionType.Income, 185000m, 2, 1, "Salary"),
        new(5, new(2026, 11, 10), TransactionType.Expense, 4000m, 1, 3, null),
        new(6, new(2026, 12, 1), TransactionType.TransferIn, 20000m, 1, null, null),
        new(7, new(2026, 12, 1), TransactionType.TransferOut, 20000m, 2, null, null),
    ];

    private static ChatAnswer Answer(ChatIntent intent) =>
        ChatAnswerBuilder.Build(intent, Today, Accounts, Categories, Transactions);

    [Fact]
    public void SpendingTotal_WithCategory_DefaultsToThisMonth_IgnoresCase()
    {
        var answer = Answer(new ChatIntent(SpendingTotal, Category: "food"));

        Assert.Equal("You spent LKR 1,200.00 on Food in December 2026 (1 transaction).", answer.Text);
        Assert.Empty(answer.Rows);
    }

    [Fact]
    public void SpendingTotal_WithoutCategory_ShowsBreakdownAndSkipsTransfers()
    {
        var answer = Answer(new ChatIntent(SpendingTotal));

        Assert.Equal("You spent LKR 8,000.00 in December 2026 (3 transactions).", answer.Text);
        Assert.Equal(["Bills", "Food", "Transport"], answer.Rows.Select(r => r.Label));
        Assert.Equal("81% · 1 transaction", answer.Rows[0].Detail);
    }

    [Fact]
    public void SpendingTotal_OnIncomeCategory_AnswersAsIncome()
    {
        var answer = Answer(new ChatIntent(SpendingTotal, "Salary", null, new(2026, 11, 1), new(2026, 11, 30)));

        Assert.Equal("You received LKR 185,000.00 from Salary in November 2026 (1 transaction).", answer.Text);
    }

    [Fact]
    public void UnknownCategory_ListsTheRealOnes()
    {
        var answer = Answer(new ChatIntent(SpendingTotal, Category: "Rent"));

        Assert.Equal("I couldn't find a category called \"Rent\". Your categories are: Salary, Food, Transport, Bills.", answer.Text);
    }

    [Fact]
    public void NoMatchingData_SaysSo()
    {
        var answer = Answer(new ChatIntent(SpendingTotal, From: new(2026, 10, 1), To: new(2026, 10, 31)));

        Assert.Equal("You have no expenses in October 2026.", answer.Text);
    }

    [Fact]
    public void SpendingByCategory_NamesTheBiggestShare()
    {
        var answer = Answer(new ChatIntent(SpendingByCategory));

        Assert.Equal("You spent LKR 8,000.00 in December 2026. The biggest share was Bills (LKR 6,500.00, 81%).", answer.Text);
        Assert.Equal(3, answer.Rows.Count);
    }

    [Fact]
    public void TopExpenses_RespectsLimitAndOrder()
    {
        var answer = Answer(new ChatIntent(TopExpenses, Limit: 2));

        Assert.Equal("Your 2 biggest expenses in December 2026:", answer.Text);
        Assert.Equal(["Electricity bill", "Lunch"], answer.Rows.Select(r => r.Label));
        Assert.Equal("5 Dec 2026 · Bills · Bank", answer.Rows[0].Detail);
    }

    [Fact]
    public void Balance_TotalAndPerAccount()
    {
        var all = Answer(new ChatIntent(Balance));
        var one = Answer(new ChatIntent(Balance, Account: "bank"));

        Assert.Equal("Your total balance across 2 accounts is LKR 160,000.00.", all.Text);
        Assert.Equal(["Bank", "Cash"], all.Rows.Select(r => r.Label));
        Assert.Equal("Your Bank balance is LKR 150,000.00.", one.Text);
    }

    [Fact]
    public void CompareMonths_WithCategory_ShowsDifferenceAndUnfinishedMonth()
    {
        var answer = Answer(new ChatIntent(CompareMonths, Category: "Food"));

        Assert.Equal(
            "You spent LKR 1,200.00 on Food in December 2026: LKR 2,800.00 (70%) less than November 2026 (LKR 4,000.00). December isn't over yet.",
            answer.Text);
        Assert.Equal([1200m, 4000m], answer.Rows.Select(r => r.Amount));
    }

    [Fact]
    public void ListTransactions_ForAccount_SignsAmountsAndIncludesTransfers()
    {
        var answer = Answer(new ChatIntent(ListTransactions, null, "Cash", new(2026, 12, 1), new(2026, 12, 12)));

        Assert.Equal("Your transactions in Cash in December 2026:", answer.Text);
        Assert.Equal([-300m, -1200m, 20000m], answer.Rows.Select(r => r.Amount));
        Assert.Equal("Transfer in", answer.Rows[2].Label);
    }

    [Fact]
    public void ListTransactions_MoreThanLimit_SaysHowManyInTotal()
    {
        var answer = Answer(new ChatIntent(ListTransactions, Limit: 2));

        Assert.Equal("Your 2 most recent transactions in December 2026 (out of 5):", answer.Text);
    }

    [Fact]
    public void Unsupported_ReturnsHelpText()
    {
        Assert.Equal(ChatAnswerBuilder.HelpText, Answer(new ChatIntent(Unsupported)).Text);
    }

    [Fact]
    public void Period_IsCleanedUp()
    {
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)),
            ChatAnswerBuilder.Period(new ChatIntent(SpendingTotal), Today));

        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 10)), // reversed dates are swapped
            ChatAnswerBuilder.Period(new ChatIntent(SpendingTotal, From: new(2026, 12, 10), To: new(2026, 12, 1)), Today));

        Assert.Equal((new DateOnly(2025, 12, 1), new DateOnly(2026, 12, 1)), // at most about a year
            ChatAnswerBuilder.Period(new ChatIntent(SpendingTotal, From: new(2024, 1, 1), To: new(2026, 12, 1)), Today));
        
        Assert.Equal((new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 31)), // 1st..today reads as the whole month
            ChatAnswerBuilder.Period(new ChatIntent(SpendingTotal, From: new(2026, 12, 1), To: Today), Today));
    }
}