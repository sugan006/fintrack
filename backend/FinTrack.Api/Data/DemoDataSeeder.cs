using FinTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinTrack.Api.Data;

// Creates the shared read-only "Quick look" account with about 3 months of sample data.
// Safe to run on every start: it only (re)generates data when it is missing or older than 20 days.
public static class DemoDataSeeder
{
    public const string DemoEmail = "demo@fintrack.app";

    private static readonly string[] Food = ["Lunch", "Groceries", "Dinner", "Coffee", "Bakery"];
    private static readonly string[] Transport = ["Bus", "Tuk-tuk", "Train", "Fuel"];
    private static readonly string[] Shopping = ["Clothes", "Online order", "Pharmacy", "Phone accessory"];

    public static async Task SeedAsync(AppDbContext db, DateTime? today = null)
    {
        var day = (today ?? DateTime.Today).Date;
        var demo = await db.Users.SingleOrDefaultAsync(u => u.Email == DemoEmail);

        if (demo is null)
        {
            demo = new User
            {
                FullName = "Demo User",
                Email = DemoEmail,
                // Random password: nobody can sign in with a password, only through the demo endpoint.
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString()),
                Role = UserRole.User,
                Status = AccessStatus.Approved,
                ApprovedAt = DateTime.UtcNow,
                IsDemo = true
            };
            db.Users.Add(demo);
            await db.SaveChangesAsync();
        }
        else
        {
            var latest = await db.Transactions
                .Where(t => t.Account.UserId == demo.Id)
                .MaxAsync(t => (DateTime?)t.Date);
            if (latest is DateTime last && last >= day.AddDays(-20))
                return; // the data is still fresh

            // Remove the old sample data (transactions first: accounts can't be deleted while they have transactions).
            var accountIds = await db.Accounts.Where(a => a.UserId == demo.Id).Select(a => a.Id).ToListAsync();
            db.Transactions.RemoveRange(await db.Transactions.Where(t => accountIds.Contains(t.AccountId)).ToListAsync());
            db.Accounts.RemoveRange(await db.Accounts.Where(a => a.UserId == demo.Id).ToListAsync());
            await db.SaveChangesAsync();
        }

        await GenerateAsync(db, demo.Id, day);
    }

    private static async Task GenerateAsync(AppDbContext db, int userId, DateTime day)
    {
        var cash = new Account { UserId = userId, Name = "Cash", Type = AccountType.Cash };
        var bank = new Account { UserId = userId, Name = "Bank", Type = AccountType.Bank };
        var savings = new Account { UserId = userId, Name = "Savings", Type = AccountType.Savings };
        db.Accounts.AddRange(cash, bank, savings);
        await db.SaveChangesAsync(); // gives the accounts their ids

        var random = new Random(2026); // fixed seed: the same realistic data every time
        var transactions = new List<Transaction>();

        void Add(Account account, TransactionType type, decimal amount, DateTime date, string description, int? categoryId, Guid? transferId = null)
        {
            if (date > day) return; // never create future transactions
            transactions.Add(new Transaction
            {
                AccountId = account.Id, Type = type, Amount = amount, Date = date,
                Description = description, CategoryId = categoryId, TransferId = transferId
            });
            account.Balance += type is TransactionType.Income or TransactionType.TransferIn ? amount : -amount;
        }

        void Transfer(Account from, Account to, decimal amount, DateTime date)
        {
            if (date > day) return;
            var id = Guid.NewGuid();
            Add(from, TransactionType.TransferOut, amount, date, $"Transfer to {to.Name}", null, id);
            Add(to, TransactionType.TransferIn, amount, date, $"Transfer from {from.Name}", null, id);
        }

        var start = new DateTime(day.Year, day.Month, 1).AddMonths(-3);
        Add(bank, TransactionType.Income, 120_000m, start, "Opening balance", 2);   // 2 = Other Income
        Add(cash, TransactionType.Income, 10_000m, start, "Opening balance", 2);

        for (var month = start; month <= day; month = month.AddMonths(1))
        {
            var daysInMonth = DateTime.DaysInMonth(month.Year, month.Month);
            DateTime On(int dayOfMonth) => month.AddDays(Math.Min(dayOfMonth, daysInMonth) - 1);
            string Pick(string[] options) => options[random.Next(options.Length)];

            Transfer(bank, cash, 20_000m, On(1));
            Add(bank, TransactionType.Expense, 6_500m, On(5), "Electricity bill", 5);      // 5 = Bills
            Add(bank, TransactionType.Expense, 1_800m, On(7), "Water bill", 5);
            Add(bank, TransactionType.Expense, 2_500m, On(10), "Mobile and internet", 5);

            for (var i = 0; i < 12; i++)   // 3 = Food
                Add(cash, TransactionType.Expense, 600m + random.Next(20) * 100, On(1 + random.Next(28)), Pick(Food), 3);
            for (var i = 0; i < 8; i++)    // 4 = Transport
                Add(cash, TransactionType.Expense, 200m + random.Next(14) * 100, On(1 + random.Next(28)), Pick(Transport), 4);
            for (var i = 0; i < 2; i++)    // 6 = Shopping
                Add(bank, TransactionType.Expense, 3_000m + random.Next(13) * 1_000, On(1 + random.Next(28)), Pick(Shopping), 6);

            Add(bank, TransactionType.Income, 185_000m, On(25), "Monthly salary", 1);       // 1 = Salary
            Transfer(bank, savings, 30_000m, On(26));
        }

        db.Transactions.AddRange(transactions);
        await db.SaveChangesAsync(); // saves the transactions and the updated balances together
    }
}