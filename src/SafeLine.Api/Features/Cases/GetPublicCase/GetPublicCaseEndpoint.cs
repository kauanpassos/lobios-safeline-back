using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.GetPublicCase;

public record PublicCaseSearchRequest(string Protocol, string TurnstileToken);

public record PublicCaseResponse(
    string Protocol,
    string Category,
    string Title,
    string Description,
    string Status,
    string CreatedAtWindow,
    DateTime CreatedAt,
    DateTime UpdatedAt
);

public static class GetPublicCaseEndpoint
{
    public static void MapGetPublicCaseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/cases/public/search", async (
            [FromBody] PublicCaseSearchRequest request,
            [FromServices] ITurnstileService turnstileService,
            [FromServices] ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Protocol))
            {
                return Results.BadRequest(new { Message = "Protocolo é obrigatório." });
            }

            if (string.IsNullOrWhiteSpace(request.TurnstileToken))
            {
                return Results.BadRequest(new { Message = "Token de segurança é obrigatório." });
            }

            var isHuman = await turnstileService.VerifyTokenAsync(request.TurnstileToken, cancellationToken);
            if (!isHuman)
            {
                return Results.BadRequest(new { Message = "Falha na validação de segurança anti-bot." });
            }

            var protocolHash = HashHelper.ComputeSha256(request.Protocol.Trim());
            var caseItem = await repository.GetByProtocolHashAsync(protocolHash, cancellationToken);

            if (caseItem == null)
            {
                // Para evitar enumeração, apenas retornamos não encontrado
                return Results.NotFound(new { Message = "Ocorrência não encontrada." });
            }

            var response = new PublicCaseResponse(
                Protocol: request.Protocol.Trim(),
                Category: string.IsNullOrWhiteSpace(caseItem.Category) ? (caseItem.CategoryId ?? "Outro") : caseItem.Category,
                Title: caseItem.Title,
                Description: caseItem.Description,
                Status: caseItem.Status,
                CreatedAtWindow: caseItem.CreatedAtWindow,
                CreatedAt: caseItem.CreatedAt,
                UpdatedAt: caseItem.UpdatedAt
            );

            return Results.Ok(response);
        })
        .AllowAnonymous()
        .RequireRateLimiting("StrictPublicPolicy")
        .WithTags("Cases");
    }
}
