using Claims.Api.Dtos;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/adjusters")]
public class AdjustersController(ClaimsDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<AdjusterDto>> List(CancellationToken ct) =>
        await db.Adjusters.AsNoTracking().OrderBy(a => a.Name)
            .Select(a => new AdjusterDto(a.Id, a.Name, a.Email)).ToListAsync(ct);
}