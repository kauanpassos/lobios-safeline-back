using Google.Cloud.Firestore;

namespace SafeLine.Api.Domain;

[FirestoreData]
public class CaseStatusHistory
{
    [FirestoreDocumentId]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [FirestoreProperty]
    public string CaseId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string PreviousStatus { get; set; } = string.Empty;

    [FirestoreProperty]
    public string NewStatus { get; set; } = string.Empty;

    [FirestoreProperty]
    public string ChangedByUserId { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
