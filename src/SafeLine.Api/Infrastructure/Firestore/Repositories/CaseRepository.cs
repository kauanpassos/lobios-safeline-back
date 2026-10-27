using Google.Cloud.Firestore;
using System.Net;
using SafeLine.Api.Domain;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Firestore.Repositories;

public class CaseRepository : ICaseRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "cases";

    public CaseRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task AddAsync(Case newCase, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        var document = collection.Document(newCase.Id);

        await document.SetAsync(newCase, cancellationToken: cancellationToken);
    }

    public async Task<Case?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(id);
        var snapshot = await document.GetSnapshotAsync(cancellationToken);

        if (!snapshot.Exists) return null;

        return MapDocumentToCase(snapshot);
    }

    public async Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);

        var query = collection.WhereEqualTo("PublicProtocolHash", protocolHash).Limit(1);
        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        if (snapshot.Documents.Count == 0) return null;

        return MapDocumentToCase(snapshot.Documents[0]);
    }

    public async Task<List<Case>> GetByUserIdAsync(string userId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(userId)) return new List<Case>();

        var collection = _firestoreDb.Collection(CollectionName);

        var queryUpper = collection.WhereEqualTo("UserId", userId);
        var snapshotUpper = await queryUpper.GetSnapshotAsync(cancellationToken);

        var queryLower = collection.WhereEqualTo("userId", userId);
        var snapshotLower = await queryLower.GetSnapshotAsync(cancellationToken);

        var combinedDocs = snapshotUpper.Documents
            .Concat(snapshotLower.Documents)
            .GroupBy(d => d.Id)
            .Select(g => g.First());

        return combinedDocs
            .Select(MapDocumentToCase)
            .OrderByDescending(c => c.CreatedAt)
            .Take(50)
            .ToList();
    }

    public async Task<List<Case>> GetAllAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "O limite deve estar entre 1 e 100.");
        }

        var collection = _firestoreDb.Collection(CollectionName);

        var snapshot = await collection
            .OrderByDescending("CreatedAt")
            .Limit(limit)
            .GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(MapDocumentToCase)
            .ToList();
    }

    public async Task<List<CaseStatusHistory>> GetStatusHistoryAsync(
        string caseId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "O limite deve estar entre 1 e 100.");
        }

        var snapshot = await _firestoreDb
            .Collection(CollectionName)
            .Document(caseId)
            .Collection("statusHistory")
            .OrderByDescending("CreatedAt")
            .Limit(limit)
            .GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(document => document.ConvertTo<CaseStatusHistory>())
            .ToList();
    }

    public async Task UpdateStatusAsync(string id, string previousStatus, string newStatus, string? changedByUserId, CancellationToken cancellationToken)
    {
        var caseRef = _firestoreDb.Collection(CollectionName).Document(id);
        var historyRef = caseRef.Collection("statusHistory").Document();

        var updates = new Dictionary<string, object>
        {
            { "Status", newStatus },
            { "UpdatedAt", Timestamp.GetCurrentTimestamp() }
        };

        var historyEntry = new CaseStatusHistory
        {
            PreviousStatus = previousStatus,
            NewStatus = newStatus,
            ChangedByUserId = changedByUserId ?? string.Empty
        };

        var batch = _firestoreDb.StartBatch();
        batch.Update(caseRef, updates);
        batch.Set(historyRef, historyEntry);

        await batch.CommitAsync(cancellationToken);
    }

    public async Task UpdatePriorityAsync(string id, string priority, CancellationToken cancellationToken)
    {
        var caseRef = _firestoreDb.Collection(CollectionName).Document(id);
        var updates = new Dictionary<string, object>
        {
            { "Priority", priority },
            { "UpdatedAt", Timestamp.GetCurrentTimestamp() }
        };

        await caseRef.UpdateAsync(updates, cancellationToken: cancellationToken);
    }

    public async Task AssignUserAsync(string caseId, string userId, string assignedByUserId, CancellationToken cancellationToken = default)
    {
        var caseRef = _firestoreDb.Collection(CollectionName).Document(caseId);
        var assignmentRef = caseRef.Collection("assignments").Document();

        var assignment = new ReportAssignment
        {
            UserId = userId,
            AssignedByUserId = assignedByUserId,
            AssignedAt = DateTime.UtcNow
        };

        var batch = _firestoreDb.StartBatch();

        batch.Set(assignmentRef, assignment);
        batch.Update(caseRef, "AssignedUserIds", FieldValue.ArrayUnion(userId));
        batch.Update(caseRef, "UpdatedAt", Timestamp.GetCurrentTimestamp());

        await batch.CommitAsync(cancellationToken);
    }

    private static Case MapDocumentToCase(DocumentSnapshot doc)
    {
        var data = doc.ToDictionary();
        var content = GetOptionalString(data, "Content");
        var description = GetOptionalString(data, "Description") ?? content ?? string.Empty;
        if (string.IsNullOrWhiteSpace(content) && string.IsNullOrWhiteSpace(description))
        {
            throw new InvalidDataException($"Case document '{doc.Id}' has no report content.");
        }

        var assignedUserIds = new List<string>();
        if (data.TryGetValue("AssignedUserIds", out var assignedValue) && assignedValue is not null)
        {
            if (assignedValue is not IEnumerable<object> assignedValues)
            {
                throw new InvalidDataException($"Case document '{doc.Id}' has invalid assigned user data.");
            }

            foreach (var assignedUserId in assignedValues)
            {
                if (assignedUserId is not string userId || string.IsNullOrWhiteSpace(userId))
                {
                    throw new InvalidDataException($"Case document '{doc.Id}' has an invalid assigned user.");
                }

                assignedUserIds.Add(userId);
            }
        }

        return new Case
        {
            Id = doc.Id,
            CategoryId = WebUtility.HtmlDecode(GetRequiredString(data, doc.Id, "CategoryId")),
            Category = GetOptionalString(data, "Category") ?? GetRequiredString(data, doc.Id, "CategoryId"),
            Title = WebUtility.HtmlDecode(GetOptionalString(data, "Title") ?? description),
            Content = WebUtility.HtmlDecode(content ?? description),
            Description = WebUtility.HtmlDecode(description),
            PublicProtocolHash = GetOptionalString(data, "PublicProtocolHash") ?? string.Empty,
            Protocol = GetOptionalString(data, "Protocol") ?? string.Empty,
            Status = GetRequiredString(data, doc.Id, "Status"),
            Priority = GetOptionalString(data, "Priority") ?? "Média",
            CreatedAtWindow = GetOptionalString(data, "CreatedAtWindow") ?? string.Empty,
            UserId = GetOptionalString(data, "UserId") ?? GetOptionalString(data, "userId"),
            AssignedUserIds = assignedUserIds,
            CreatedAt = ParseRequiredDateTime(data, doc.Id, "CreatedAt"),
            UpdatedAt = ParseDateTimeOrNull(data, "UpdatedAt")
        };
    }

    private static string GetRequiredString(Dictionary<string, object> data, string documentId, string key)
    {
        if (GetOptionalString(data, key) is { Length: > 0 } value)
        {
            return value;
        }

        throw new InvalidDataException($"Case document '{documentId}' is missing required field '{key}'.");
    }

    private static string? GetOptionalString(Dictionary<string, object> data, string key)
    {
        if (!data.TryGetValue(key, out var value) || value is null) return null;
        if (value is string text) return text;
        throw new InvalidDataException($"Case field '{key}' must be a string.");
    }

    private static DateTime ParseRequiredDateTime(Dictionary<string, object> data, string documentId, string key)
    {
        if (ParseDateTimeOrNull(data, key) is { } value) return value;
        throw new InvalidDataException($"Case document '{documentId}' is missing valid timestamp '{key}'.");
    }

    private static DateTime? ParseDateTimeOrNull(Dictionary<string, object> dict, string key)
    {
        if (!dict.TryGetValue(key, out var value) || value is null)
        {
            return null;
        }

        if (value is Timestamp timestamp) return timestamp.ToDateTime();
        if (value is DateTime dateTime) return dateTime;
        return DateTime.TryParse(Convert.ToString(value), out var parsed) ? parsed : null;
    }

    public async Task<bool> DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var docRef = _firestoreDb.Collection(CollectionName).Document(id);
        var snapshot = await docRef.GetSnapshotAsync(cancellationToken);

        if (!snapshot.Exists)
        {
            return false;
        }

        await docRef.DeleteAsync(cancellationToken: cancellationToken);
        return true;
    }
}
