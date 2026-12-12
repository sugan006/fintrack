using FinTrack.Api.Entities;

namespace FinTrack.Api.Services.Chat;

// The reply shown in the app: one sentence plus optional rows for a small table
public record ChatAnswer(string Text, IReadOnlyList<ChatRow> Rows);

// Amount is positive for spending/income totals; in transaction lists, money out is negative
public record ChatRow(string Label, string? Detail, decimal Amount);

// Light copies of the user's data that the answer builder works on (loaded by ChatQueryService)
public record ChatAccount(int Id, string Name, decimal Balance);
public record ChatCategory(int Id, string Name, CategoryType Type);
public record ChatTransaction(
    int Id, DateOnly Date, TransactionType Type, decimal Amount, int AccountId, int? CategoryId, string? Description);