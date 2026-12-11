namespace FinTrack.Api.Common;

// Settings for the access approval flow (section "Access" in configuration).
public class AccessSettings
{
    // This email always becomes the administrator (set it in user-secrets / Render, not in Git).
    public string AdminEmail { get; set; } = string.Empty;

    // How long access lasts when the admin approves a user without choosing a duration.
    public int DefaultAccessDays { get; set; } = 7;
}