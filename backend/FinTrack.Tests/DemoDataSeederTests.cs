using FinTrack.Api.Common;
using FinTrack.Api.Data;
using FinTrack.Api.Entities;
using FinTrack.Api.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;

namespace FinTrack.Tests;

public class DemoDataSeederTests
{
    private static readonly DateTime Today = new(2026, 12, 11);

    [Fact]
    public async Task Creates_an_approved_demo_user_with_three_accounts()
    {
        using var db = TestDb.Create();
        await DemoDataSeeder.SeedAsync(db, Today);

        var demo = db.Users.Single(u => u.Email == DemoDataSeeder.DemoEmail);
        Assert.True(demo.IsDemo);
        Assert.Equal(AccessStatus.Approved, demo.Status);
        Assert.Equal(3, db.Accounts.Count(a => a.UserId == demo.Id));
    }

    [Fact]
    public async Task Account_balances_match_their_transactions()
    {
        using var db = TestDb.Create();
        await DemoDataSeeder.SeedAsync(db, Today);

        foreach (var account in db.Accounts.Include(a => a.Transactions).Where(a => a.User.IsDemo))
        {
            var expected = account.Transactions.Sum(t =>
                t.Type is TransactionType.Income or TransactionType.TransferIn ? t.Amount : -t.Amount);
            Assert.Equal(expected, account.Balance);
            Assert.True(account.Balance >= 0, $"{account.Name} should not be negative");
        }
    }

    [Fact]
    public async Task No_transactions_are_in_the_future()
    {
        using var db = TestDb.Create();
        await DemoDataSeeder.SeedAsync(db, Today);

        Assert.DoesNotContain(db.Transactions, t => t.Date > Today);
    }

    [Fact]
    public async Task Running_again_with_fresh_data_changes_nothing()
    {
        using var db = TestDb.Create();
        await DemoDataSeeder.SeedAsync(db, Today);
        var count = db.Transactions.Count();

        await DemoDataSeeder.SeedAsync(db, Today.AddDays(5));

        Assert.Equal(count, db.Transactions.Count());
        Assert.Single(db.Users, u => u.IsDemo);
    }

    [Fact]
    public async Task Old_data_is_regenerated_around_the_new_date()
    {
        using var db = TestDb.Create();
        await DemoDataSeeder.SeedAsync(db, Today);

        var later = Today.AddMonths(2);
        await DemoDataSeeder.SeedAsync(db, later);

        Assert.True(db.Transactions.Max(t => t.Date) > later.AddDays(-20));
        Assert.Equal(3, db.Accounts.Count(a => a.User.IsDemo));
    }

    [Fact]
    public async Task Demo_login_returns_a_token_with_the_demo_claim()
    {
        using var db = TestDb.Create();
        await DemoDataSeeder.SeedAsync(db, Today);
        var service = new AuthService(db,
            Options.Create(new JwtSettings { Issuer = "t", Audience = "t", Key = new string('k', 48), ExpiryMinutes = 60 }),
            Options.Create(new AccessSettings()),
            new FakeNotifier());

        var result = await service.DemoLoginAsync();

        var token = new JsonWebTokenHandler().ReadJsonWebToken(result.Token);
        Assert.Contains(token.Claims, c => c.Type == "demo" && c.Value == "true");
        Assert.Equal("User", result.Role);
    }

    [Fact]
    public async Task Demo_login_fails_when_no_demo_account_exists()
    {
        using var db = TestDb.Create();
        var service = new AuthService(db,
            Options.Create(new JwtSettings { Issuer = "t", Audience = "t", Key = new string('k', 48), ExpiryMinutes = 60 }),
            Options.Create(new AccessSettings()),
            new FakeNotifier());

        await Assert.ThrowsAsync<NotFoundException>(() => service.DemoLoginAsync());
    }
}