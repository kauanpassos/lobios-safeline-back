using Google.Cloud.Firestore;

namespace SafeLine.Api.Domain.Entities;

[FirestoreData]
public class User
{
    [FirestoreDocumentId]
    public string Id { get; set; } = string.Empty;

    [FirestoreProperty]
    public string Email { get; set; } = string.Empty;

    [FirestoreProperty]
    public bool EmailVerified { get; set; }

    [FirestoreProperty]
    public List<string> Roles { get; set; } = ["COLLABORATOR"];

    [FirestoreProperty]
    public List<string> Permissions { get; set; } = [];

    [FirestoreProperty]
    public long AuthorizationVersion { get; set; }

    [FirestoreProperty]
    public string? Name { get; set; }

    [FirestoreProperty]
    public string? Department { get; set; }

    [FirestoreProperty]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [FirestoreProperty]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}