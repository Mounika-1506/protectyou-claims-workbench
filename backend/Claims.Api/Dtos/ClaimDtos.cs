using System.ComponentModel.DataAnnotations;
using Claims.Api.Domain;

namespace Claims.Api.Dtos;

public enum ClaimSort { Triage, Sla, Exposure, Reported }

public class ClaimListQuery
{
    public ClaimStatus? Status { get; set; }
    public int? AdjusterId { get; set; }
    public ClaimPriority? Priority { get; set; }
    public Market? Market { get; set; }
    public string? Search { get; set; }
    public ClaimSort Sort { get; set; } = ClaimSort.Triage;

    [Range(1, int.MaxValue)] public int Page { get; set; } = 1;
    [Range(1, 100)] public int PageSize { get; set; } = 25;
}

public record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public record ClaimListItemDto(
    int Id, string ClaimNumber, string ClaimantName, int AdjusterId, string AdjusterName,
    Market Market, ClaimType Type, ClaimStatus Status, ClaimPriority Priority,
    DateTime ReportedDate, DateTime SlaDueDate, bool IsOverdue,
    decimal ReserveAmount, decimal PaidAmount, decimal OutstandingExposure, string Currency);

public record ClaimantDto(int Id, string Name, string Email, string Phone);
public record AdjusterDto(int Id, string Name, string Email);
public record PolicyDto(int Id, string PolicyNumber, ClaimType Type, Market Market, decimal CoverageLimit, string Currency);
public record ClaimEventDto(int Id, ClaimEventType Type, string Text, string ActorName, DateTime CreatedAt);
public record ClaimDocumentDto(int Id, string FileName, string ContentType, long SizeBytes, DateTime UploadedAt);
public record RepairerMessageDto(int Id, string RepairerName, string Body, MessageStatus Status,
    int Attempts, string? LastError, DateTime CreatedAt, DateTime? SentAt);

public record ClaimDetailDto(
    int Id, string ClaimNumber, ClaimType Type, ClaimStatus Status, ClaimPriority Priority,
    DateTime LossDate, DateTime ReportedDate, DateTime SlaDueDate, bool IsOverdue, string Description,
    decimal ReserveAmount, decimal PaidAmount, decimal OutstandingExposure, string Currency,
    string Version,
    IReadOnlyList<ClaimStatus> AllowedTransitions,
    PolicyDto Policy, ClaimantDto Claimant, AdjusterDto Adjuster,
    IReadOnlyList<ClaimEventDto> Events,
    IReadOnlyList<ClaimDocumentDto> Documents,
    IReadOnlyList<RepairerMessageDto> RepairerMessages);
public class ChangeStatusRequest
{
    [Required]
    public ClaimStatus? Status { get; set; }
}

public record StatusChangedDto(
    int Id, ClaimStatus Status, string Version, IReadOnlyList<ClaimStatus> AllowedTransitions);

public class AddNoteRequest
{
    [Required, StringLength(2000)]
    public string Text { get; set; } = "";
}

public class SendRepairerMessageRequest
{
    [Required, StringLength(100)]
    public string RepairerName { get; set; } = "";

    [Required, StringLength(4000)]
    public string Body { get; set; } = "";
}