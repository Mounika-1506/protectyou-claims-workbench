namespace Claims.Api.Domain;

public static class ClaimStatusRules
{
    private static readonly IReadOnlyDictionary<ClaimStatus, ClaimStatus[]> Transitions =
        new Dictionary<ClaimStatus, ClaimStatus[]>
        {
            [ClaimStatus.New] = [ClaimStatus.UnderReview],
            [ClaimStatus.UnderReview] = [ClaimStatus.AwaitingDocuments, ClaimStatus.Approved, ClaimStatus.Rejected],
            [ClaimStatus.AwaitingDocuments] = [ClaimStatus.UnderReview],
            [ClaimStatus.Approved] = [ClaimStatus.Settled],
            [ClaimStatus.Rejected] = [ClaimStatus.Closed],
            [ClaimStatus.Settled] = [ClaimStatus.Closed],
            [ClaimStatus.Closed] = [],
        };

    public static IReadOnlyList<ClaimStatus> AllowedNext(ClaimStatus from) => Transitions[from];

    public static bool CanTransition(ClaimStatus from, ClaimStatus to) => Transitions[from].Contains(to);
}