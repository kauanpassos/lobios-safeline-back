using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.GetStatusHistory;

public record CaseStatusHistoryResponse(
    string Id,
    string PreviousStatus,
    string NewStatus,
    DateTime CreatedAt);

public static class GetStatusHistoryEndpoint
{
    public static void MapGetStatusHistoryEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/admin/cases/{id}/status-history", [Authorize(Roles = "Admin,HR,HR_MANAGER")] async (
            string id,
            [FromServices] ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                return Results.BadRequest(new { message = "O identificador do caso é obrigatório." });
            }

            if (await repository.GetByIdAsync(id, cancellationToken) is null)
            {
                return Results.NotFound(new { message = "Caso não encontrado." });
            }

            var entries = await repository.GetStatusHistoryAsync(id, 50, cancellationToken);
            return Results.Ok(entries.Select(entry => new CaseStatusHistoryResponse(
                entry.Id,
                entry.PreviousStatus,
                entry.NewStatus,
                entry.CreatedAt)));
        })
        .WithTags("Cases");
    }
}
