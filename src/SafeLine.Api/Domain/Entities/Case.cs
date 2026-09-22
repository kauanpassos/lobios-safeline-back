using Google.Cloud.Firestore;

namespace SafeLine.Api.Domain.Entities;

[FirestoreData]
public class Case
{
    [FirestoreDocumentId]
    public string Id { get; set; } = Guid.NewGuid().ToString();

    [FirestoreProperty]
    public string CategoryId { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Category { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Title { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Content { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Description { get; set; } = string.Empty;

    [FirestoreProperty]
    public string PublicProtocolHash { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Protocol { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Status { get; set; } = "Nova";

    [FirestoreProperty]
    public string Priority { get; set; } = "Média";

    [FirestoreProperty]
    public string CreatedAtWindow { get; set; } = string.Empty;

    [FirestoreProperty]
    public string? UserId { get; set; }

    [FirestoreProperty]
    public List<string> AssignedUserIds { get; set; } = new();

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
