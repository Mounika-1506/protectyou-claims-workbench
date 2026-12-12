using Claims.Api.Domain;
using Claims.Api.Dtos;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/claims")]
public class ClaimsController(ClaimsDbContext db) : ControllerBase
{
    /// Caseload list. Default sort is triage order, done in SQL so paging stays correct:
    /// open claims first, then overdue, then priority, then SLA date, then exposure.
    [HttpGet]
    public async Task<ActionResult<PagedResult<ClaimListItemDto>>> List(
        [FromQuery] ClaimListQuery q, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var claims = db.Claims.AsNoTracking();

        if (q.Status is { } status) claims = claims.Where(c => c.Status == status);
        if (q.AdjusterId is { } adjusterId) claims = claims.Where(c => c.AdjusterId == adjusterId);
        if (q.Priority is { } priority) claims = claims.Where(c => c.Priority == priority);
        if (q.Market is { } market) claims = claims.Where(c => c.Policy.Market == market);
        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            var term = q.Search.Trim();
            claims = claims.Where(c =>
                c.ClaimNumber.Contains(term) ||
                c.Claimant.Name.Contains(term) ||
                c.Policy.PolicyNumber.Contains(term));
        }

        var total = await claims.CountAsync(ct);

        // Explicit comparisons (not array.Contains) keep the SQL translation predictable.
        var rows = claims.Select(c => new
        {
            c.Id, c.ClaimNumber,
            ClaimantName = c.Claimant.Name,
            c.AdjusterId,
            AdjusterName = c.Adjuster.Name,
            Market = c.Policy.Market,
            c.Type, c.Status, c.Priority, c.ReportedDate, c.SlaDueDate,
            c.ReserveAmount, c.PaidAmount, c.Currency,
            IsOpen = c.Status == ClaimStatus.New || c.Status == ClaimStatus.UnderReview
                     || c.Status == ClaimStatus.AwaitingDocuments,
            IsOverdue = (c.Status == ClaimStatus.New || c.Status == ClaimStatus.UnderReview
                         || c.Status == ClaimStatus.AwaitingDocuments) && c.SlaDueDate < now,
            // Priority is stored as text, so rank it explicitly. Alphabetical order would be wrong.
            Rank = c.Priority == ClaimPriority.Critical ? 4
                 : c.Priority == ClaimPriority.High ? 3
                 : c.Priority == ClaimPriority.Medium ? 2 : 1,
            // Same rule as ClaimExposure.Outstanding, expressed so SQL can sort on it.
            Exposure = (c.Status == ClaimStatus.Rejected || c.Status == ClaimStatus.Settled
                        || c.Status == ClaimStatus.Closed) ? 0m
                     : (c.ReserveAmount - c.PaidAmount > 0m ? c.ReserveAmount - c.PaidAmount : 0m),
        });

        var ordered = q.Sort switch
        {
            ClaimSort.Sla => rows.OrderByDescending(r => r.IsOpen).ThenBy(r => r.SlaDueDate).ThenBy(r => r.Id),
            ClaimSort.Exposure => rows.OrderByDescending(r => r.Exposure).ThenBy(r => r.Id),
            ClaimSort.Reported => rows.OrderBy(r => r.ReportedDate).ThenBy(r => r.Id),
            _ => rows.OrderByDescending(r => r.IsOpen)
                     .ThenByDescending(r => r.IsOverdue)
                     .ThenByDescending(r => r.Rank)
                     .ThenBy(r => r.SlaDueDate)
                     .ThenByDescending(r => r.Exposure)
                     .ThenBy(r => r.Id),
        };

        var page = await ordered.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToListAsync(ct);

        var items = page.Select(r => new ClaimListItemDto(
            r.Id, r.ClaimNumber, r.ClaimantName, r.AdjusterId, r.AdjusterName,
            r.Market, r.Type, r.Status, r.Priority, r.ReportedDate, r.SlaDueDate, r.IsOverdue,
            r.ReserveAmount, r.PaidAmount, r.Exposure, r.Currency)).ToList();

        return new PagedResult<ClaimListItemDto>(items, q.Page, q.PageSize, total);
    }

    /// Claim detail. The ETag is the rowversion; the status endpoint will require it in If-Match.
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ClaimDetailDto>> Get(int id, CancellationToken ct)
    {
        var c = await db.Claims.AsNoTracking().AsSplitQuery()
            .Include(x => x.Policy).Include(x => x.Claimant).Include(x => x.Adjuster)
            .Include(x => x.Events).Include(x => x.Documents).Include(x => x.RepairerMessages)
            .FirstOrDefaultAsync(x => x.Id == id, ct);

        if (c is null) return NotFound();

        var version = Convert.ToBase64String(c.RowVersion);
        Response.Headers.ETag = $"\"{version}\"";

        var isOpen = c.Status is ClaimStatus.New or ClaimStatus.UnderReview or ClaimStatus.AwaitingDocuments;

        return new ClaimDetailDto(
            c.Id, c.ClaimNumber, c.Type, c.Status, c.Priority,
            c.LossDate, c.ReportedDate, c.SlaDueDate, isOpen && c.SlaDueDate < DateTime.UtcNow, c.Description,
            c.ReserveAmount, c.PaidAmount, c.OutstandingExposure, c.Currency,
            version,
            ClaimStatusRules.AllowedNext(c.Status),
            new PolicyDto(c.Policy.Id, c.Policy.PolicyNumber, c.Policy.Type, c.Policy.Market, c.Policy.CoverageLimit, c.Policy.Currency),
            new ClaimantDto(c.Claimant.Id, c.Claimant.Name, c.Claimant.Email, c.Claimant.Phone),
            new AdjusterDto(c.Adjuster.Id, c.Adjuster.Name, c.Adjuster.Email),
            c.Events.OrderByDescending(e => e.CreatedAt)
                .Select(e => new ClaimEventDto(e.Id, e.Type, e.Text, e.ActorName, e.CreatedAt)).ToList(),
            c.Documents.OrderByDescending(d => d.UploadedAt)
                .Select(d => new ClaimDocumentDto(d.Id, d.FileName, d.ContentType, d.SizeBytes, d.UploadedAt)).ToList(),
            c.RepairerMessages.OrderByDescending(m => m.CreatedAt)
                .Select(m => new RepairerMessageDto(m.Id, m.RepairerName, m.Body, m.Status, m.Attempts, m.LastError, m.CreatedAt, m.SentAt)).ToList());
    }
        /// Validated status transition. Requires If-Match (the ETag from GET).
    /// 428 missing header, 400 malformed header, 404 unknown claim,
    /// 409 stale version, 422 transition not allowed.
    [HttpPatch("{id:int}/status")]
    public async Task<ActionResult<StatusChangedDto>> ChangeStatus(
        int id, ChangeStatusRequest request, CancellationToken ct)
    {
        if (!Request.Headers.TryGetValue("If-Match", out var header) || string.IsNullOrWhiteSpace(header))
            return Problem(statusCode: 428, title: "Precondition required",
                detail: "Send the claim's ETag in an If-Match header.");

        byte[] expected;
        try
        {
            var raw = header.ToString().Trim();
            if (raw.StartsWith("W/")) raw = raw[2..];
            expected = Convert.FromBase64String(raw.Trim('"'));
        }
        catch (FormatException)
        {
            return Problem(statusCode: 400, title: "Invalid If-Match header",
                detail: "If-Match must be an ETag returned by GET /api/claims/{id}.");
        }

        var claim = await db.Claims.Include(c => c.Adjuster).FirstOrDefaultAsync(c => c.Id == id, ct);
        if (claim is null) return NotFound();

        if (!claim.RowVersion.SequenceEqual(expected))
            return Problem(statusCode: 409, title: "Claim was modified by someone else",
                detail: "Reload the claim and try again.");

        var target = request.Status!.Value;
        if (!ClaimStatusRules.CanTransition(claim.Status, target))
        {
            var problem = new ProblemDetails
            {
                Status = 422,
                Title = "Invalid status transition",
                Detail = $"A claim in {claim.Status} cannot move to {target}.",
            };
            problem.Extensions["allowedTransitions"] =
                ClaimStatusRules.AllowedNext(claim.Status).Select(s => s.ToString()).ToArray();
            return UnprocessableEntity(problem);
        }

        var from = claim.Status;
        claim.Status = target;

        // Tell EF which version the caller saw, so the UPDATE's WHERE clause
        // catches a change made between our read and our write.
        db.Entry(claim).Property(c => c.RowVersion).OriginalValue = expected;

        // The event and the status change share one SaveChanges, so one transaction.
        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = claim.Id,
            Type = ClaimEventType.StatusChange,
            Text = $"Status changed from {from} to {target}.",
            ActorName = claim.Adjuster.Name, // no auth yet: attribute to the assigned adjuster
            CreatedAt = DateTime.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Problem(statusCode: 409, title: "Claim was modified by someone else",
                detail: "Reload the claim and try again.");
        }

        var version = Convert.ToBase64String(claim.RowVersion);
        Response.Headers.ETag = $"\"{version}\"";
        return new StatusChangedDto(claim.Id, claim.Status, version, ClaimStatusRules.AllowedNext(claim.Status));
    }
}