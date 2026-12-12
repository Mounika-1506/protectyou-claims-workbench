using Claims.Api.Domain;
using Claims.Api.Dtos;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/claims/{claimId:int}/notes")]
public class ClaimNotesController(ClaimsDbContext db) : ControllerBase
{
    /// Notes are append-only timeline events, so they need no If-Match.
    [HttpPost]
    public async Task<ActionResult<ClaimEventDto>> Add(int claimId, AddNoteRequest request, CancellationToken ct)
    {
        var actor = await db.Claims.Where(c => c.Id == claimId)
            .Select(c => c.Adjuster.Name).FirstOrDefaultAsync(ct);
        if (actor is null) return NotFound();

        var ev = new ClaimEvent
        {
            ClaimId = claimId,
            Type = ClaimEventType.Note,
            Text = request.Text.Trim(),
            ActorName = actor, // no auth yet: attributed to the assigned adjuster
            CreatedAt = DateTime.UtcNow,
        };
        db.ClaimEvents.Add(ev);
        await db.SaveChangesAsync(ct);

        return Created($"/api/claims/{claimId}",
            new ClaimEventDto(ev.Id, ev.Type, ev.Text, ev.ActorName, ev.CreatedAt));
    }
}