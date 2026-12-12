using Claims.Api.Domain;

namespace Claims.Api.Dtos;

public record StatusCountDto(ClaimStatus Status, int Count);

public record ExposureByCurrencyDto(string Currency, decimal OutstandingExposure, int ClaimsWithExposure);

public record DashboardSummaryDto(
    int OpenClaims,
    int OverdueClaims,
    IReadOnlyList<StatusCountDto> ByStatus,
    IReadOnlyList<ExposureByCurrencyDto> ExposureByCurrency,
    DateTime GeneratedAt);