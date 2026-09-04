using SafeLine.Api.Shared;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.GetCase;

// DTO de saída
public record GetCaseResponse(string Status, string CategoryId, string CreatedAtWindow);

public static class GetCaseEndpoint
{
    public static void MapGetCaseEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota GET (por exemplo: /api/v1/cases/K9X-2BW).
        app.MapGet("/api/v1/cases/{protocol}", async (
            string protocol,
            ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            // Calcula o hash do protocolo informado pelo usuário.
            var protocolHash = HashHelper.ComputeSha256(protocol);

            // Consulta o banco de dados usando o hash.
            var caseItem = await repository.GetByProtocolHashAsync(protocolHash, cancellationToken);

            // Retorna 404 quando o caso não é encontrado.
            if (caseItem is null)
            {
                return Results.NotFound(new { Message = "Protocolo inválido ou não encontrado." });
            }

            // Retorna a resposta mapeada e segura.
            return Results.Ok(new GetCaseResponse(
                caseItem.Status,
                caseItem.CategoryId,
                caseItem.CreatedAtWindow
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy") // Protege contra bots que tentam adivinhar protocolos.
        .WithTags("Cases");
    }
}
