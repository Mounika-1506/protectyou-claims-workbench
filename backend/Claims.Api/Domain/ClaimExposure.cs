namespace Claims.Api.Domain;

public static class ClaimExposure
{
    /// Outstanding liability: reserve minus paid, never negative.
    /// Rejected, Settled and Closed claims carry no further exposure.
    public static decimal Outstanding(ClaimStatus status, decimal reserve, decimal paid)
    {
        if (status is ClaimStatus.Rejected or ClaimStatus.Settled or ClaimStatus.Closed)
            return 0m;
        return Math.Max(reserve - paid, 0m);
    }
}