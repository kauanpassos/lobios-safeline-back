using Google.Cloud.Firestore;
using SafeLine.Api.Features.Reports;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Infrastructure.Firestore;

public class ReportRepository : IReportRepository
{
    private readonly FirestoreDb _firestoreDb;
    private const string CollectionName = "reports";

    public ReportRepository(FirestoreDb firestoreDb)
    {
        _firestoreDb = firestoreDb;
    }

    public async Task AddAsync(Report report, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        var document = collection.Document(report.Id);
        
        await document.SetAsync(report, cancellationToken: cancellationToken);
    }

    // Implementação da busca por hash (Colaborador)
    public async Task<Report?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        
        var query = collection.WhereEqualTo("PublicProtocolHash", protocolHash).Limit(1);
        var snapshot = await query.GetSnapshotAsync(cancellationToken);

        if (snapshot.Documents.Count == 0) return null;

        return snapshot.Documents[0].ConvertTo<Report>();
    }

    // Implementação da listagem de todos os relatórios (RH)
    public async Task<List<Report>> GetAllAsync(CancellationToken cancellationToken)
    {
        var collection = _firestoreDb.Collection(CollectionName);
        
        var snapshot = await collection.GetSnapshotAsync(cancellationToken);

        return snapshot.Documents
            .Select(doc => doc.ConvertTo<Report>())
            .ToList();
    }

    // Atualização de status (RH)
    public async Task UpdateStatusAsync(string id, string newStatus, CancellationToken cancellationToken)
    {
        var document = _firestoreDb.Collection(CollectionName).Document(id);
        
        var updates = new Dictionary<string, object>
        {
            { "Status", newStatus }
        };

        await document.UpdateAsync(updates, cancellationToken: cancellationToken);
    }
}