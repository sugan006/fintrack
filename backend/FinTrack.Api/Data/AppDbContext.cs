using FinTrack.Api.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace FinTrack.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
public DbSet<Account> Accounts => Set<Account>();
public DbSet<Category> Categories => Set<Category>();
public DbSet<Transaction> Transactions => Set<Transaction>();
public DbSet<ChatUsage> ChatUsages => Set<ChatUsage>();

protected override void OnModelCreating(ModelBuilder modelBuilder)
{
     modelBuilder.Entity<User>(e =>
    {
        e.Property(u => u.FullName).HasMaxLength(100).IsRequired();
        e.Property(u => u.Email).HasMaxLength(256).IsRequired();
        e.HasIndex(u => u.Email).IsUnique();
        e.Property(u => u.PasswordHash).IsRequired();

        // Stored as text ("Admin", "Pending"...) like the other enums, so the data is readable.
        e.Property(u => u.Role).HasConversion<string>().HasMaxLength(20)
         .HasDefaultValue(UserRole.User);
        e.Property(u => u.Status).HasConversion<string>().HasMaxLength(20)
         .HasDefaultValue(AccessStatus.Pending);
        e.Property(u => u.RequestReason).HasMaxLength(300);
        e.HasIndex(u => u.Status); // the admin page lists users by status
    });

    modelBuilder.Entity<Account>(e =>
    {
        e.Property(a => a.Name).HasMaxLength(100).IsRequired();
        e.Property(a => a.Type).HasConversion<string>().HasMaxLength(20);
        e.Property(a => a.Balance).HasPrecision(18, 2);
        e.Property(a => a.Currency).HasMaxLength(3);
        e.HasOne(a => a.User)
         .WithMany(u => u.Accounts)
         .HasForeignKey(a => a.UserId)
         .OnDelete(DeleteBehavior.Cascade);
        e.Property(a => a.RowVersion).IsRowVersion();
    });

    modelBuilder.Entity<Category>(e =>
    {
        e.Property(c => c.Name).HasMaxLength(50).IsRequired();
        e.Property(c => c.Type).HasConversion<string>().HasMaxLength(20);
    });

    modelBuilder.Entity<Transaction>(e =>
    {
        e.Property(t => t.Type).HasConversion<string>().HasMaxLength(20);
        e.Property(t => t.Amount).HasPrecision(18, 2);
        e.Property(t => t.Description).HasMaxLength(250);
        e.HasIndex(t => new { t.AccountId, t.Date });
        e.HasOne(t => t.Account)
         .WithMany(a => a.Transactions)
         .HasForeignKey(t => t.AccountId)
         .OnDelete(DeleteBehavior.Restrict);
        e.HasOne(t => t.Category)
         .WithMany()
         .HasForeignKey(t => t.CategoryId)
         .OnDelete(DeleteBehavior.SetNull);
        e.HasIndex(t => t.TransferId);
    });

    modelBuilder.Entity<Category>().HasData(
    new Category { Id = 1, Name = "Salary", Type = CategoryType.Income },
    new Category { Id = 2, Name = "Other Income", Type = CategoryType.Income },
    new Category { Id = 3, Name = "Food", Type = CategoryType.Expense },
    new Category { Id = 4, Name = "Transport", Type = CategoryType.Expense },
    new Category { Id = 5, Name = "Bills", Type = CategoryType.Expense },
    new Category { Id = 6, Name = "Shopping", Type = CategoryType.Expense }
);
    // User timestamps are always stored in UTC. PostgreSQL returns them without a time zone,
    // so mark them as UTC when reading; the API then sends them with a "Z" and browsers convert correctly.
    var utc = new ValueConverter<DateTime, DateTime>(
        v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
    var utcNullable = new ValueConverter<DateTime?, DateTime?>(
        v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    modelBuilder.Entity<User>(e =>
    {
        e.Property(u => u.CreatedAt).HasConversion(utc);
        e.Property(u => u.ApprovedAt).HasConversion(utcNullable);
        e.Property(u => u.AccessExpiresAt).HasConversion(utcNullable);
    });
    
    modelBuilder.Entity<ChatUsage>(entity =>
    {
        entity.Property(u => u.Key).HasMaxLength(100);
        entity.HasIndex(u => new { u.Key, u.Day }).IsUnique();
    });
}
}