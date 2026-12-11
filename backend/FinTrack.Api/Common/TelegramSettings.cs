namespace FinTrack.Api.Common;

// Section "Telegram" in configuration. Leave BotToken empty to turn notifications off.
public class TelegramSettings
{
    public string BotToken { get; set; } = string.Empty;
    public string ChatId { get; set; } = string.Empty;

    // Link included in the alert so the admin can open the approval page.
    public string AdminUrl { get; set; } = "https://fintrack-suganjan.netlify.app/admin";

    public bool IsConfigured => !string.IsNullOrWhiteSpace(BotToken) && !string.IsNullOrWhiteSpace(ChatId);
}