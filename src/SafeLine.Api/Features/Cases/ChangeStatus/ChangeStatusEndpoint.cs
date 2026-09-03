using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.ChangeStatus;

public record ChangeStatusRequest(string NewStatus);

public static class ChangeStatusEndpoint
{
    public static void MapChangeStatusEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPatch("/api/v1/admin/cases/{id}/status", async (
            string id,
            ChangeStatusRequest request,
            ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            var validStatuses = new[] { "Nova", "Em Análise", "Concluída", "Deletar" };
            if (!validStatuses.Contains(request.NewStatus))
            {
                return Results.BadRequest(new { Message = "Status inválido." });
            }

            try
            {
                await repository.UpdateStatusAsync(id, request.NewStatus, cancellationToken);
                return Results.NoContent();
            }
            catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
            {
                return Results.NotFound(new { Message = "Caso não encontrado." });
            }
        })
        .RequireAuthorization("AdminOnly") // <- Blindagem de Admin ativada! (Falha A3/A4)
        .WithTags("Cases");
    }
}
