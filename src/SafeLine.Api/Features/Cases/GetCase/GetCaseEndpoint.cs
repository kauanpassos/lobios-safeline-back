using SafeLine.Api.Shared;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.GetCase;

// DTO de Saída censurado: Removemos a propriedade 'Content' (Falha A5 corrigida)
public record GetCaseResponse(string Status, string CategoryId, string CreatedAtWindow);

public static class GetCaseEndpoint
{
    public static void MapGetCaseEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota GET ( ex: /api/v1/cases/K9X-2BW )
        app.MapGet("/api/v1/cases/{protocol}", async (
            string protocol,
            ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            // Aplica o Hash no texto que o usuário digitou
            var protocolHash = HashHelper.ComputeSha256(protocol);

            // Busca no banco usando o Hash
            var caseItem = await repository.GetByProtocolHashAsync(protocolHash, cancellationToken);

            // Se não encontrar, retorna erro 404
            if (caseItem is null)
            {
                return Results.NotFound(new { Message = "Protocolo inválido ou não encontrado." });
            }

            // Retorna os dados mapeados e seguros para o usuário 
            return Results.Ok(new GetCaseResponse(
                caseItem.Status,
                caseItem.CategoryId,
                caseItem.CreatedAtWindow
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy") // Proteção contra bots chutando protocolos aleatórios
        .WithTags("Cases");
    }
}
