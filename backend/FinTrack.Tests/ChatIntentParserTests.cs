using FinTrack.Api.Services.Chat;

namespace FinTrack.Tests;

public class ChatIntentParserTests
{
    [Fact]
    public void Parse_ValidJson_ReturnsAllFields()
    {
        var intent = ChatIntentParser.Parse(
            """{"intent":"spending_total","category":"Food","account":null,"from":"2026-11-01","to":"2026-11-30","limit":null}""");

        Assert.Equal(new ChatIntent(ChatIntentType.SpendingTotal, "Food", null,
            new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30), null), intent);
    }

    [Fact]
    public void Parse_JsonInsideCodeFenceAndText_StillWorks()
    {
        var intent = ChatIntentParser.Parse("Sure!\n```json\n{\"intent\": \"TOP_EXPENSES\", \"limit\": \"5\"}\n```");

        Assert.NotNull(intent);
        Assert.Equal(ChatIntentType.TopExpenses, intent.Intent);
        Assert.Equal(5, intent.Limit);
    }

    [Fact]
    public void Parse_UnknownIntentName_IsUnsupported()
    {
        var intent = ChatIntentParser.Parse("""{"intent":"tell_a_joke"}""");

        Assert.Equal(ChatIntentType.Unsupported, intent?.Intent);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("I can't help with that.")]
    [InlineData("{broken")]
    [InlineData("""{"category":"Food"}""")]
    public void Parse_UnusableReply_ReturnsNull(string? reply)
    {
        Assert.Null(ChatIntentParser.Parse(reply));
    }

    [Fact]
    public void Parse_DateInWrongFormat_IsIgnored()
    {
        var intent = ChatIntentParser.Parse("""{"intent":"balance","from":"last month","to":"30/11/2026"}""");

        Assert.NotNull(intent);
        Assert.Null(intent.From);
        Assert.Null(intent.To);
    }

    [Fact]
    public void SystemInstruction_ContainsDateAndNamesOnly()
    {
        var context = new ChatContext("How much on food?", new DateOnly(2026, 12, 12), ["Cash", "Bank"], ["Food", "Bills"]);

        var prompt = ChatPrompt.SystemInstruction(context);

        Assert.Contains("2026-12-12 (Saturday)", prompt);
        Assert.Contains("Categories: Food, Bills", prompt);
        Assert.Contains("Accounts: Cash, Bank", prompt);
        Assert.DoesNotContain("How much on food?", prompt); // the question is sent separately
    }
}