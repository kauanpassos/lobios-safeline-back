using Google.Cloud.Firestore;
using SafeLine.Api.Domain;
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

    public async Task<Case?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);

        var query = collection.WhereEqualTo("PublicProtocolHash", protocolHash).Limit(1);
        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        if (snapshot.Documents.Count == 0) return null;

        return snapshot.Documents[0].ConvertTo<Case>();
    }

    // Correção A3: Limitando resultados e ordenando para não estourar a memória
    public async Task<List<Case>> GetAllAsync(int limit = 50, CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "O limite deve estar entre 1 e 100.");
        }

        var collection = _firestoreDb.Collection(CollectionName);

        var snapshot = await collection
            .OrderByDescending("CreatedAt") // Nota: Você precisará criar esse índice no painel do Firestore!
            .Limit(limit)
            .GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(doc => doc.ConvertTo<Case>())
            .ToList();
    }

    public async Task UpdateStatusAsync(string id, string newStatus, CancellationToken cancellationToken)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(id);

        // Correção M5: Agora gravamos a data exata em que o status foi alterado para auditoria!
        var updates = new Dictionary<string, object>
        {
            { "Status", newStatus },
            { "UpdatedAt", Timestamp.GetCurrentTimestamp() }
        };

        await document.UpdateAsync(updates, cancellationToken: cancellationToken);
    }
}
