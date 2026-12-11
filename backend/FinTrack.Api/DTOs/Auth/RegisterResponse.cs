namespace FinTrack.Api.DTOs.Auth;

// PendingApproval = true: no token yet, the admin must approve first.
// PendingApproval = false: the user (the admin) is signed in straight away with Auth.
public record RegisterResponse(bool PendingApproval, string Message, AuthResponse? Auth);