using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.ChangePriority;

public record ChangePriorityRequest(string? Priority);

public static class ChangePriorityEndpoint
{
    private static readonly string[] ValidPriorities = ["Baixa", "Média", "Alta", "Crítica"];

    public static void MapChangePriorityEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPatch("/api/v1/admin/cases/{id}/priority", async (
            string id,
            ChangePriorityRequest request,
            ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Priority) ||
                !ValidPriorities.Contains(request.Priority, StringComparer.Ordinal))
            {
                return Results.BadRequest(new { message = "Prioridade inválida." });
            }

            var existingCase = await repository.GetByIdAsync(id, cancellationToken);
            if (existingCase is null)
            {
                return Results.NotFound(new { message = "Caso não encontrado." });
            }

            await repository.UpdatePriorityAsync(id, request.Priority, cancellationToken);
            return Results.NoContent();
        })
        .RequireAuthorization(policy => policy.RequireRole("Admin", "HR", "HR_MANAGER"))
        .WithTags("Cases");
    }
}
