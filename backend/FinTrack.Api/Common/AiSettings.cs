namespace FinTrack.Api.Common;

// "Ai" section of appsettings.json; on Render: Ai__Gemini__ApiKey, Ai__Limits__UserDaily, ...
public class AiSettings
{
    public AiProviderSettings Gemini { get; set; } = new();
    public AiProviderSettings Groq { get; set; } = new();
    public ChatLimitSettings Limits { get; set; } = new();
    public string TimeZone { get; set; } = "Asia/Colombo"; // for "today" and the daily reset
}

public class AiProviderSettings
{
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(Model);
}

// Protects the free AI quota (see the Phase 3 plan)
public class ChatLimitSettings
{
    public int UserDaily { get; set; } = 20;        // approved users, per day
    public int DemoSessionDaily { get; set; } = 3;  // each Quick look session, per day
    public int DemoTotalDaily { get; set; } = 30;   // all Quick look sessions together, per day
    public int GlobalDaily { get; set; } = 200;     // the whole app, per day
    public int PerMinute { get; set; } = 5;         // burst limit per user
}