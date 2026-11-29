using Google.Cloud.Firestore;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Firestore.Repositories;

public class AttachmentRepository : IAttachmentRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "attachments";

    public AttachmentRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task AddAsync(Attachment attachment, CancellationToken cancellationToken = default)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(attachment.Id);
        await document.SetAsync(attachment, cancellationToken: cancellationToken);
    }

    public async Task<List<Attachment>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default)
    {
        var query = _firestoreDb.Collection(CollectionName)
            .WhereEqualTo("CaseId", caseId);

        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(doc => doc.ConvertTo<Attachment>())
            .OrderByDescending(a => a.UploadedAt)
            .ToList();
    }

    public async Task<Attachment?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(id);
        var snapshot = await document.GetSnapshotAsync(cancellationToken);

        return snapshot.Exists ? snapshot.ConvertTo<Attachment>() : null;
    }

    public async Task DeleteAsync(string id, CancellationToken cancellationToken = default)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(id);
        await document.DeleteAsync(cancellationToken: cancellationToken);
    }
}
