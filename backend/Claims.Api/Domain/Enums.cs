namespace Claims.Api.Domain;

public enum ClaimStatus { New, UnderReview, AwaitingDocuments, Approved, Rejected, Settled, Closed }
public enum ClaimType { Motor, Property }
public enum ClaimPriority { Low, Medium, High, Critical }
public enum Market { UnitedKingdom, Germany, France, Spain, Poland, Sweden }
public enum ClaimEventType { Note, StatusChange, DocumentUploaded, RepairerMessage, DocumentRemoved }
public enum MessageStatus { Pending, Sent, Failed }
