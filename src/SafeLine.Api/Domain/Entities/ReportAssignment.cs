using Google.Cloud.Firestore;

namespace SafeLine.Api.Domain.Entities;

[FirestoreData]
public class ReportAssignment
{
    [FirestoreDocumentId]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [FirestoreProperty]
    public string UserId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string AssignedByUserId { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;
}
