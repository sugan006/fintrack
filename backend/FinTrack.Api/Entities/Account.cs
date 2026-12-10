namespace FinTrack.Api.Entities;

public class Account
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string Name { get; set; } = string.Empty;
    public AccountType Type { get; set; }
    public decimal Balance { get; set; }
    public string Currency { get; set; } = "LKR";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public User User { get; set; } = null!;
    public ICollection<Transaction> Transactions { get; set; } = new List<Transaction>();

    // Concurrency token. On PostgreSQL a uint marked IsRowVersion() maps to the built-in
    // xmin system column, which changes on every update (replaces SQL Server's rowversion).
    public uint RowVersion { get; set; }
}