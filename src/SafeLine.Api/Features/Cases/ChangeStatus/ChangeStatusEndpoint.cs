using SafeLine.Api.Infrastructure.Interfaces;
using System.Security.Claims;

namespace SafeLine.Api.Features.Cases.ChangeStatus;

public record ChangeStatusRequest(string NewStatus);

public static class ChangeStatusEndpoint
{
    public static void MapChangeStatusEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPatch("/api/v1/admin/cases/{id}/status", async (
            string id,
            ChangeStatusRequest request,
            HttpContext httpContext,
            ICaseRepository repository,
            CancellationToken cancellationToken) =>
        {
            var validStatuses = new[] { 
                "Recebido", 
                "Em análise", 
                "Em investigação", 
                "Aguardando informações", 
                "Resolvido", 
                "Encerrado" 
            };
            
            if (!validStatuses.Contains(request.NewStatus))
            {
                return Results.BadRequest(new { Message = "Status inválido." });
            }

            try
            {
                var existingCase = await repository.GetByIdAsync(id, cancellationToken);
                if (existingCase == null)
                {
                    return Results.NotFound(new { Message = "Caso não encontrado." });
                }

                if (!SafeLine.Api.Infrastructure.Security.ResourceAuthorization.CanChangeStatus(httpContext.User, existingCase))
                {
                    return Results.Forbid();
                }

                var changedByUserId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                await repository.UpdateStatusAsync(
                    id,
                    existingCase.Status,
                    request.NewStatus,
                    changedByUserId,
                    cancellationToken);
                return Results.NoContent();
            }
            catch (Grpc.Core.RpcException ex) when (ex.StatusCode == Grpc.Core.StatusCode.NotFound)
            {
                return Results.NotFound(new { Message = "Caso não encontrado." });
            }
        })
        .RequireAuthorization()
        .WithTags("Cases");
    }
}
