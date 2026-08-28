using SafeLine.Api.Features.Reports;

namespace SafeLine.Api.Infrastructure.Interfaces;

public interface IReportRepository
{
    Task AddAsync(Report report, CancellationToken cancellationToken);
    
    // Método de busca para o colaborador
    Task<Report?> GetByProtocolHashAsync(string protocolHash, CancellationToken cancellationToken);
    
    // Método de listagem para o painel do RH
    Task<List<Report>> GetAllAsync(CancellationToken cancellationToken);

    // Método para o RH atualizar o status da denúncia
    Task UpdateStatusAsync(string id, string newStatus, CancellationToken cancellationToken);
}