using FinTrack.Api.DTOs.Chat;
using FinTrack.Api.Services.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace FinTrack.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/chat")]
public class ChatController(IChatService chatService) : ControllerBase
{
    // Ask a question about your own money
    [HttpPost]
    [EnableRateLimiting("chat")]
    public async Task<ActionResult<ChatResponse>> Ask(ChatRequest request, CancellationToken cancellationToken) =>
        Ok(await chatService.AskAsync(ChatCaller.From(User), request.Message, cancellationToken));

    // Questions left today (shown on the chat page)
    [HttpGet("usage")]
    public async Task<ActionResult<ChatUsageResponse>> GetUsage(CancellationToken cancellationToken) =>
        Ok(await chatService.GetUsageAsync(ChatCaller.From(User), cancellationToken));
}