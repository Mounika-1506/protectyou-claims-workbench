using System.Threading.Channels;
using Claims.Api.Domain;
using Claims.Api.Dtos;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/claims/{claimId:int}/repairer-messages")]
public class RepairerMessagesController(ClaimsDbContext db, Channel<int> queue) : ControllerBase
{
    private static RepairerMessageDto ToDto(RepairerMessage m) =>
        new(m.Id, m.RepairerName, m.Body, m.Status, m.Attempts, m.LastError, m.CreatedAt, m.SentAt);

    /// Returns 202: the message is saved as Pending and delivered in the background.
    [HttpPost]
    public async Task<ActionResult<RepairerMessageDto>> Send(
        int claimId, SendRepairerMessageRequest request, CancellationToken ct)
    {
        var actor = await db.Claims.Where(c => c.Id == claimId)
            .Select(c => c.Adjuster.Name).FirstOrDefaultAsync(ct);
        if (actor is null) return NotFound();

        var msg = new RepairerMessage
        {
            ClaimId = claimId,
            RepairerName = request.RepairerName.Trim(),
            Body = request.Body.Trim(),
            Status = MessageStatus.Pending,
            CreatedAt = DateTime.UtcNow,
        };
        db.RepairerMessages.Add(msg);
        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = claimId,
            Type = ClaimEventType.RepairerMessage,
            Text = $"Message queued for {msg.RepairerName}.",
            ActorName = actor,
            CreatedAt = msg.CreatedAt,
        });
        await db.SaveChangesAsync(ct); // row and event commit together, then signal the worker

        queue.Writer.TryWrite(msg.Id);
        return Accepted($"/api/claims/{claimId}", ToDto(msg));
    }

    [HttpPost("{messageId:int}/retry")]
    public async Task<ActionResult<RepairerMessageDto>> Retry(int claimId, int messageId, CancellationToken ct)
    {
        var msg = await db.RepairerMessages.FirstOrDefaultAsync(m => m.Id == messageId && m.ClaimId == claimId, ct);
        if (msg is null) return NotFound();
        if (msg.Status != MessageStatus.Failed)
            return Problem(statusCode: 409, title: "Not retryable", detail: "Only Failed messages can be retried.");

        msg.Status = MessageStatus.Pending;
        msg.Attempts = 0;
        msg.LastError = null;
        await db.SaveChangesAsync(ct);

        queue.Writer.TryWrite(msg.Id);
        return Accepted($"/api/claims/{claimId}", ToDto(msg));
    }
}