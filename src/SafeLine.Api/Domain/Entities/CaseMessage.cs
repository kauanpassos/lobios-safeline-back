using Google.Cloud.Firestore;

namespace SafeLine.Api.Domain.Entities;

[FirestoreData]
public class CaseMessage
{
    [FirestoreDocumentId]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [FirestoreProperty]
    public string CaseId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string? UserId { get; set; }

    [FirestoreProperty]
    public string? SenderUserId { get; set; }

    [FirestoreProperty]
    public string SenderRole { get; set; } = string.Empty;

    [FirestoreProperty]
    public string SenderType { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Content { get; set; } = string.Empty;

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime SentAt { get; set; } = DateTime.UtcNow;
}
