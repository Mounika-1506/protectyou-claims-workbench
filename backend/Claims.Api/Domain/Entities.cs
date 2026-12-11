namespace Claims.Api.Domain;

public class Adjuster
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public List<Claim> Claims { get; set; } = [];
}

public class Claimant
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
}

public class Policy
{
    public int Id { get; set; }
    public string PolicyNumber { get; set; } = "";
    public ClaimType Type { get; set; }
    public Market Market { get; set; }
    public decimal CoverageLimit { get; set; }
    public string Currency { get; set; } = "";
}

public class Claim
{
    public int Id { get; set; }
    public string ClaimNumber { get; set; } = "";

    public int PolicyId { get; set; }
    public Policy Policy { get; set; } = null!;
    public int ClaimantId { get; set; }
    public Claimant Claimant { get; set; } = null!;
    public int AdjusterId { get; set; }
    public Adjuster Adjuster { get; set; } = null!;

    public ClaimType Type { get; set; }
    public ClaimStatus Status { get; set; } = ClaimStatus.New;
    public ClaimPriority Priority { get; set; } = ClaimPriority.Medium;

    public DateTime LossDate { get; set; }
    public DateTime ReportedDate { get; set; }
    public DateTime SlaDueDate { get; set; }
    public string Description { get; set; } = "";

    public decimal ReserveAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string Currency { get; set; } = "";

    // Optimistic concurrency token (SQL Server rowversion).
    public byte[] RowVersion { get; set; } = [];

    // Computed, never stored, so it cannot drift from reserve and paid.
    public decimal OutstandingExposure => ClaimExposure.Outstanding(Status, ReserveAmount, PaidAmount);

    public List<ClaimEvent> Events { get; set; } = [];
    public List<ClaimDocument> Documents { get; set; } = [];
    public List<RepairerMessage> RepairerMessages { get; set; } = [];
}

public class ClaimEvent
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = null!;
    public ClaimEventType Type { get; set; }
    public string Text { get; set; } = "";
    public string ActorName { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class ClaimDocument
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = null!;
    public string FileName { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long SizeBytes { get; set; }
    public string StoragePath { get; set; } = "";
    public DateTime UploadedAt { get; set; }
}

public class RepairerMessage
{
    public int Id { get; set; }
    public int ClaimId { get; set; }
    public Claim Claim { get; set; } = null!;
    public string RepairerName { get; set; } = "";
    public string Body { get; set; } = "";
    public MessageStatus Status { get; set; } = MessageStatus.Pending;
    public int Attempts { get; set; }
    public string? LastError { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? SentAt { get; set; }
}