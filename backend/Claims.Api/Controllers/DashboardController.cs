using Claims.Api.Domain;
using Claims.Api.Dtos;
using Claims.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Claims.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(ClaimsDbContext db) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<DashboardSummaryDto> Summary(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var claims = db.Claims.AsNoTracking();

        var counts = await claims.GroupBy(c => c.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() }).ToListAsync(ct);

        // Every status appears, even with zero claims, so the UI never has to guess.
        var byStatus = Enum.GetValues<ClaimStatus>()
            .Select(s => new StatusCountDto(s, counts.FirstOrDefault(x => x.Status == s)?.Count ?? 0))
            .ToList();

        var openClaims = byStatus.Where(s => s.Status is ClaimStatus.New
            or ClaimStatus.UnderReview or ClaimStatus.AwaitingDocuments).Sum(s => s.Count);

        var overdue = await claims.CountAsync(c =>
            (c.Status == ClaimStatus.New || c.Status == ClaimStatus.UnderReview
             || c.Status == ClaimStatus.AwaitingDocuments) && c.SlaDueDate < now, ct);

        // Same rule as ClaimExposure: Rejected, Settled and Closed carry no exposure.
        // A check constraint guarantees Paid <= Reserve, so summing then subtracting is safe.
        // Grouped by currency and never converted: conversion needs FX rates I would be inventing.
        var exposure = await claims
            .Where(c => c.Status != ClaimStatus.Rejected && c.Status != ClaimStatus.Settled
                        && c.Status != ClaimStatus.Closed)
            .GroupBy(c => c.Currency)
            .Select(g => new { Currency = g.Key, Reserve = g.Sum(c => c.ReserveAmount),
                               Paid = g.Sum(c => c.PaidAmount), Count = g.Count() })
            .ToListAsync(ct);

        var byCurrency = exposure.OrderBy(e => e.Currency)
            .Select(e => new ExposureByCurrencyDto(e.Currency, e.Reserve - e.Paid, e.Count)).ToList();

        return new DashboardSummaryDto(openClaims, overdue, byStatus, byCurrency, now);
    }
}