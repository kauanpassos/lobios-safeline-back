using Google.Cloud.Firestore;

namespace SafeLine.Api.Domain.Entities;

[FirestoreData]
public class Attachment
{
    [FirestoreDocumentId]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [FirestoreProperty]
    public string CaseId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string StorageKey { get; set; } = string.Empty;

    [FirestoreProperty]
    public string FileName { get; set; } = string.Empty;

    [FirestoreProperty]
    public string ContentType { get; set; } = string.Empty;

    [FirestoreProperty]
    public long FileSize { get; set; }

    [FirestoreProperty]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;
}
