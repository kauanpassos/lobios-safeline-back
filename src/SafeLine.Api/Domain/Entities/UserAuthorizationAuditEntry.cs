using Google.Cloud.Firestore;

namespace SafeLine.Api.Domain.Entities;

[FirestoreData]
public sealed class UserAuthorizationAuditEntry
{
    [FirestoreDocumentId]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [FirestoreProperty]
    public string ActorUserId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string AffectedUserId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Operation { get; set; } = string.Empty;

    [FirestoreProperty]
    public string AssignmentType { get; set; } = string.Empty;

    [FirestoreProperty]
    public string AssignmentValue { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime OccurredAt { get; set; }
}
