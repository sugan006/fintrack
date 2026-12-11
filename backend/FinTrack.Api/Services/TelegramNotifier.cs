using System.Net;
using FinTrack.Api.Common;
using FinTrack.Api.Entities;
using Microsoft.Extensions.Options;

namespace FinTrack.Api.Services;

// Sends admin alerts to a Telegram chat through the Bot API.
public class TelegramNotifier(
    HttpClient http,
    IOptions<TelegramSettings> options,
    ILogger<TelegramNotifier> logger) : INotifier
{
    private readonly TelegramSettings _settings = options.Value;

    public async Task NotifyAccessRequestAsync(User user, CancellationToken cancellationToken = default)
    {
        // User input is HTML-encoded so a name like "<b>" can't break or fake the message.
        var text =
            "🔔 <b>New FinTrack access request</b>\n" +
            $"Name: {Html(user.FullName)}\n" +
            $"Email: {Html(user.Email)}\n" +
            $"Reason: {Html(user.RequestReason ?? "-")}\n" +
            $"Review: {Html(_settings.AdminUrl)}";

        try
        {
            using var response = await http.PostAsJsonAsync(
                $"https://api.telegram.org/bot{_settings.BotToken}/sendMessage",
                new { chat_id = _settings.ChatId, text, parse_mode = "HTML", disable_web_page_preview = true },
                cancellationToken);

            if (!response.IsSuccessStatusCode)
                logger.LogWarning("Telegram alert failed with status code {StatusCode}", (int)response.StatusCode);
        }
        catch (Exception ex)
        {
            // Never let a notification problem break registration. The URL (with the token) is not logged.
            logger.LogWarning("Telegram alert could not be sent: {Error}", ex.GetType().Name);
        }
    }

    private static string Html(string value) => WebUtility.HtmlEncode(value);
}