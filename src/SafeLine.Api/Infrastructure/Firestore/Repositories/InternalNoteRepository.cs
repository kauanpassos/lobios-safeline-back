using Google.Cloud.Firestore;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Firestore.Repositories;

public class InternalNoteRepository : IInternalNoteRepository
{
    private readonly CollectionReference _collection;

    public InternalNoteRepository(FirestoreDb firestoreDb)
    {
        _collection = firestoreDb.Collection("internal_notes");
    }

    public async Task AddAsync(InternalNote note, CancellationToken cancellationToken = default)
    {
        var docRef = _collection.Document(note.Id);
        await docRef.SetAsync(note, cancellationToken: cancellationToken);
    }

    public async Task<IEnumerable<InternalNote>> GetByCaseIdAsync(string caseId, CancellationToken cancellationToken = default)
    {
        var query = _collection.WhereEqualTo("CaseId", caseId).OrderBy("CreatedAt");
        var snapshot = await query.GetSnapshotAsync(cancellationToken);
        
        return snapshot.Documents
            .Where(d => d.Exists)
            .Select(d => d.ConvertTo<InternalNote>())
            .ToList();
    }
}
