using SafeLine.Api.Infrastructure.Firestore;
using SafeLine.Api.Shared;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Reports;

// DTO de Saída
public record GetReportResponse(string Status, string CategoryId, string Content, string CreatedAtWindow);

public static class GetReportByProtocolEndpoint
{
    public static void MapGetReportByProtocolEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota GET ( ex: /api/v1/reports/K9X-2BW )
        app.MapGet("/api/v1/reports/{protocol}", async (
            string protocol,
            IReportRepository repository,
            CancellationToken cancellationToken) =>
        {
            //  Aplica o Hash no texto que o usuário digitou
            var protocolHash = HashHelper.ComputeSha256(protocol);

            // Busca no banco usando o Hash
            var report = await repository.GetByProtocolHashAsync(protocolHash, cancellationToken);

            // Se não encontrar, retorna erro 404 (Not Found)
            if (report is null)
            {
                return Results.NotFound(new { Message = "Protocolo inválido ou não encontrado." });
            }

            // Retorna os dados mapeados para o usuário
            return Results.Ok(new GetReportResponse(
                report.Status,
                report.CategoryId,
                report.Content,
                report.CreatedAtWindow
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy") // Proteção contra bots chutando protocolos aleatórios
        .WithTags("Reports");
    }
}