using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Reports;

// DTO novo status
public record UpdateReportStatusRequest(string NewStatus);

public static class UpdateReportStatusEndpoint
{
    public static void MapUpdateReportStatusEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota PATCH /admin/reports/{id}/status
        app.MapPatch("/api/v1/admin/reports/{id}/status", async (
            string id,
            UpdateReportStatusRequest request,
            IReportRepository repository,
            CancellationToken cancellationToken) =>
        {
            // Status válidos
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
                return Results.NotFound(new { Message = "Denúncia não encontrada." });
            }
        })
        .RequireAuthorization()
        .WithTags("Admin");
    }
}