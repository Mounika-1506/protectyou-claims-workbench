using Claims.Api.Domain;
using Xunit;

namespace Claims.Tests;

public class ClaimExposureTests
{
    [Theory]
    [InlineData(ClaimStatus.New, 10000, 0, 10000)]
    [InlineData(ClaimStatus.UnderReview, 10000, 2500.50, 7499.50)]
    [InlineData(ClaimStatus.Approved, 10000, 10000, 0)]
    [InlineData(ClaimStatus.AwaitingDocuments, 5000, 6000, 0)] // never negative
    public void Open_claims_carry_reserve_minus_paid(ClaimStatus status, double reserve, double paid, double expected)
        => Assert.Equal((decimal)expected, ClaimExposure.Outstanding(status, (decimal)reserve, (decimal)paid));

    [Theory]
    [InlineData(ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Settled)]
    [InlineData(ClaimStatus.Closed)]
    public void Finished_claims_carry_no_exposure(ClaimStatus status)
        => Assert.Equal(0m, ClaimExposure.Outstanding(status, 10000m, 0m));
}