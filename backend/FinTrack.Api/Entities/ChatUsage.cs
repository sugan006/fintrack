namespace FinTrack.Api.Entities;

// How many AI questions were asked per day, for one limit (a user, a demo session, all demo sessions, or the whole app)
public class ChatUsage
{
    public int Id { get; set; }
    public string Key { get; set; } = string.Empty; // "user:5", "demo-session:<token id>", "demo-total", "global"
    public DateOnly Day { get; set; }
    public int Count { get; set; }
}