using FinTrack.Api.Data;
using FinTrack.Api.Entities;
using FinTrack.Api.Services.Chat;

namespace FinTrack.Tests;

public class ChatQueryServiceTests
{
    private const int FoodCategory = 3;
    private static readonly DateOnly Today = new(2026, 12, 12);

    private readonly AppDbContext _db = TestDb.Create();
    private readonly ChatQueryService _service;

    public ChatQueryServiceTests() => _service = new ChatQueryService(_db);

    private void AddExpense(int accountId, decimal amount, DateTime date)
    {
        _db.Transactions.Add(new Transaction
        {
            AccountId = accountId, Type = TransactionType.Expense, Amount = amount, Date = date, CategoryId = FoodCategory
        });
        _db.SaveChanges();
    }

    [Fact]
    public async Task BuildContext_HasOnlyThisUsersAccountNames()
    {
        TestDb.AddAccount(_db, 1, "Cash", 0);
        TestDb.AddAccount(_db, 2, "Someone else's bank", 0);

        var context = await _service.BuildContextAsync(1, "How much on food?", Today);

        Assert.Equal(new[] { "Cash" }, context.Accounts);
        Assert.Contains("Food", context.Categories);
        Assert.Equal(Today, context.Today);
    }

    [Fact]
    public async Task Answer_UsesOnlyThisUsersTransactionsInThePeriod()
    {
        var mine = TestDb.AddAccount(_db, 1, "Cash", 0);
        var theirs = TestDb.AddAccount(_db, 2, "Cash", 0);
        AddExpense(mine.Id, 1000m, new DateTime(2026, 12, 5));
        AddExpense(mine.Id, 500m, new DateTime(2026, 11, 30)); // last month
        AddExpense(theirs.Id, 9999m, new DateTime(2026, 12, 5)); // another user

        var answer = await _service.AnswerAsync(1, new ChatIntent(ChatIntentType.SpendingTotal, Category: "Food"), Today);

        Assert.Equal("You spent LKR 1,000.00 on Food in December 2026 (1 transaction).", answer.Text);
    }

    [Fact]
    public async Task Answer_IncludesTheWholeLastDay()
    {
        var cash = TestDb.AddAccount(_db, 1, "Cash", 0);
        AddExpense(cash.Id, 750m, new DateTime(2026, 11, 30, 21, 45, 0));

        var answer = await _service.AnswerAsync(1,
            new ChatIntent(ChatIntentType.SpendingTotal, From: new(2026, 11, 1), To: new(2026, 11, 30)), Today);

        Assert.StartsWith("You spent LKR 750.00", answer.Text);
    }

    [Fact]
    public async Task Answer_Balance_UsesAccountBalances()
    {
        TestDb.AddAccount(_db, 1, "Cash", 5000m);
        TestDb.AddAccount(_db, 1, "Bank", 2500m);

        var answer = await _service.AnswerAsync(1, new ChatIntent(ChatIntentType.Balance), Today);

        Assert.Equal("Your total balance across 2 accounts is LKR 7,500.00.", answer.Text);
    }
}