using FinTrack.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Services.Chat;

// Loads only this user's data (and only the dates needed), then lets ChatAnswerBuilder do the maths
public class ChatQueryService(AppDbContext db) : IChatQueryService
{
    public async Task<ChatContext> BuildContextAsync(int userId, string question, DateOnly today, CancellationToken cancellationToken = default)
    {
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Name)
            .Select(a => a.Name)
            .ToListAsync(cancellationToken);

        var categories = await db.Categories.AsNoTracking()
            .OrderBy(c => c.Id)
            .Select(c => c.Name)
            .ToListAsync(cancellationToken);

        return new ChatContext(question, today, accounts, categories);
    }

    public async Task<ChatAnswer> AnswerAsync(int userId, ChatIntent intent, DateOnly today, CancellationToken cancellationToken = default)
    {
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.UserId == userId)
            .Select(a => new ChatAccount(a.Id, a.Name, a.Balance))
            .ToListAsync(cancellationToken);

        var categories = await db.Categories.AsNoTracking()
            .Select(c => new ChatCategory(c.Id, c.Name, c.Type))
            .ToListAsync(cancellationToken);

        var transactions = new List<ChatTransaction>();
        if (ChatAnswerBuilder.DataRange(intent, today) is { } range)
        {
            var start = range.From.ToDateTime(TimeOnly.MinValue);
            var end = range.To.AddDays(1).ToDateTime(TimeOnly.MinValue); // includes the whole last day

            var rows = await db.Transactions.AsNoTracking()
                .Where(t => t.Account.UserId == userId && t.Date >= start && t.Date < end)
                .Select(t => new { t.Id, t.Date, t.Type, t.Amount, t.AccountId, t.CategoryId, t.Description })
                .ToListAsync(cancellationToken);

            transactions = rows
                .Select(t => new ChatTransaction(t.Id, DateOnly.FromDateTime(t.Date), t.Type, t.Amount, t.AccountId, t.CategoryId, t.Description))
                .ToList();
        }

        return ChatAnswerBuilder.Build(intent, today, accounts, categories, transactions);
    }
}