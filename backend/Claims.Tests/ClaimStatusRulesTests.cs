using Claims.Api.Domain;
using Xunit;

namespace Claims.Tests;

public class ClaimStatusRulesTests
{
    [Theory]
    [InlineData(ClaimStatus.New, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.AwaitingDocuments)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.AwaitingDocuments, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.Settled)]
    [InlineData(ClaimStatus.Rejected, ClaimStatus.Closed)]
    [InlineData(ClaimStatus.Settled, ClaimStatus.Closed)]
    public void Valid_transitions_are_allowed(ClaimStatus from, ClaimStatus to)
        => Assert.True(ClaimStatusRules.CanTransition(from, to));

    [Theory]
    [InlineData(ClaimStatus.New, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.New, ClaimStatus.Closed)]
    [InlineData(ClaimStatus.UnderReview, ClaimStatus.Settled)]
    [InlineData(ClaimStatus.AwaitingDocuments, ClaimStatus.Approved)]
    [InlineData(ClaimStatus.Approved, ClaimStatus.Rejected)]
    [InlineData(ClaimStatus.Settled, ClaimStatus.UnderReview)]
    [InlineData(ClaimStatus.Closed, ClaimStatus.UnderReview)]
    public void Invalid_transitions_are_rejected(ClaimStatus from, ClaimStatus to)
        => Assert.False(ClaimStatusRules.CanTransition(from, to));

    [Fact]
    public void Closed_is_terminal()
        => Assert.Empty(ClaimStatusRules.AllowedNext(ClaimStatus.Closed));

    [Fact]
    public void A_status_cannot_transition_to_itself()
    {
        foreach (var s in Enum.GetValues<ClaimStatus>())
            Assert.False(ClaimStatusRules.CanTransition(s, s));
    }

    [Fact]
    public void Every_status_has_a_rule_entry()
    {
        foreach (var s in Enum.GetValues<ClaimStatus>())
            Assert.NotNull(ClaimStatusRules.AllowedNext(s));
    }
}