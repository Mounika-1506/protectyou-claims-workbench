using Claims.Api.Domain;
using Claims.Api.Dtos;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/claims/{claimId:int}/documents")]
public class ClaimDocumentsController(ClaimsDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private const long MaxBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
        { ".pdf", ".png", ".jpg", ".jpeg", ".docx" };

    private string Root => Path.Combine(env.ContentRootPath, "uploads");

    [HttpPost]
    [RequestSizeLimit(MaxBytes + 1024 * 1024)]
    public async Task<ActionResult<ClaimDocumentDto>> Upload(int claimId, IFormFile file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
            return Problem(statusCode: 400, title: "No file", detail: "Attach a non-empty file.");
        if (file.Length > MaxBytes)
            return Problem(statusCode: 413, title: "File too large", detail: "The limit is 10 MB.");

        var originalName = Path.GetFileName(file.FileName);
        var ext = Path.GetExtension(originalName);
        if (!Allowed.Contains(ext))
            return Problem(statusCode: 415, title: "File type not allowed",
                detail: $"Allowed: {string.Join(", ", Allowed)}.");

        var actor = await db.Claims.Where(c => c.Id == claimId)
            .Select(c => c.Adjuster.Name).FirstOrDefaultAsync(ct);
        if (actor is null) return NotFound();

        // Stored under a generated name: the client's filename never touches the disk path.
        var relative = Path.Combine(claimId.ToString(), $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}");
        var full = Path.Combine(Root, relative);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);

        // File first, then the row. If the row fails, remove the file: an orphan file is
        // harmless, a row pointing at nothing is not.
        await using (var stream = System.IO.File.Create(full))
            await file.CopyToAsync(stream, ct);

        try
        {
            var doc = new ClaimDocument
            {
                ClaimId = claimId,
                FileName = originalName,
                ContentType = file.ContentType,
                SizeBytes = file.Length,
                StoragePath = relative,
                UploadedAt = DateTime.UtcNow,
            };
            db.ClaimDocuments.Add(doc);
            db.ClaimEvents.Add(new ClaimEvent
            {
                ClaimId = claimId,
                Type = ClaimEventType.DocumentUploaded,
                Text = $"Document uploaded: {originalName}",
                ActorName = actor,
                CreatedAt = doc.UploadedAt,
            });
            await db.SaveChangesAsync(ct);

            return Created($"/api/claims/{claimId}/documents/{doc.Id}",
                new ClaimDocumentDto(doc.Id, doc.FileName, doc.ContentType, doc.SizeBytes, doc.UploadedAt));
        }
        catch
        {
            System.IO.File.Delete(full);
            throw;
        }
    }

    [HttpDelete("{docId:int}")]
    public async Task<IActionResult> Remove(int claimId, int docId, CancellationToken ct)
    {
        var doc = await db.ClaimDocuments.Include(d => d.Claim).ThenInclude(c => c.Adjuster)
            .FirstOrDefaultAsync(d => d.Id == docId && d.ClaimId == claimId, ct);
        if (doc is null) return NotFound();

        db.ClaimDocuments.Remove(doc);
        db.ClaimEvents.Add(new ClaimEvent
        {
            ClaimId = claimId,
            Type = ClaimEventType.DocumentRemoved,
            Text = $"Document removed: {doc.FileName}",
            ActorName = doc.Claim.Adjuster.Name,
            CreatedAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync(ct);

        // Row first, then file: a leftover file is harmless, a row without a file is not.
        System.IO.File.Delete(Path.Combine(Root, doc.StoragePath));
        return NoContent();
    }

    [HttpGet("{docId:int}")]
    public async Task<IActionResult> Download(int claimId, int docId, CancellationToken ct)
    {
        var doc = await db.ClaimDocuments.AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == docId && d.ClaimId == claimId, ct);
        if (doc is null) return NotFound();

        var full = Path.Combine(Root, doc.StoragePath);
        if (!System.IO.File.Exists(full))
            return Problem(statusCode: 404, title: "File missing", detail: "The file is no longer in storage.");

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(full, doc.ContentType, doc.FileName);
    }
}
