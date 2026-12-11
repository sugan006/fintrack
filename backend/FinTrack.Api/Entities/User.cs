namespace FinTrack.Api.Entities;

public class User
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // Access control
    public UserRole Role { get; set; } = UserRole.User;
    public AccessStatus Status { get; set; } = AccessStatus.Pending;
    public string? RequestReason { get; set; }      // why they want access (shown to the admin)
    public DateTime? ApprovedAt { get; set; }
    public DateTime? AccessExpiresAt { get; set; }  // null = no expiry (admin)
    public bool IsDemo { get; set; }                // the shared read-only "Quick look" account

    public ICollection<Account> Accounts { get; set; } = new List<Account>();
}