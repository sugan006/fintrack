using System.ComponentModel.DataAnnotations;
using FinTrack.Api.Services.Chat;

namespace FinTrack.Api.DTOs.Chat;

public class ChatRequest
{
    [Required]
    [StringLength(300, MinimumLength = 2)]
    public string Message { get; set; } = string.Empty;
}

// Remaining = questions left today (the lowest of the limits that apply to this user)
public record ChatResponse(string Text, IReadOnlyList<ChatRow> Rows, int Remaining, int DailyLimit);

public record ChatUsageResponse(bool Available, int Remaining, int DailyLimit);