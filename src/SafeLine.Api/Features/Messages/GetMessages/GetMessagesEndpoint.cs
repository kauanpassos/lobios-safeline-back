using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Messages.GetMessages;

public static class GetMessagesEndpoint
{
    public static void MapGetMessagesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/{caseId}/messages", async (
            string caseId,
            [FromServices] ICaseRepository caseRepository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier) 
                      ?? httpContext.User.FindFirstValue("sub") 
                      ?? httpContext.User.FindFirstValue("userId");
                      
            var userRole = httpContext.User.FindFirstValue(ClaimTypes.Role);

            var caseItem = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (caseItem == null) 
                return Results.NotFound();

            if (userRole != "Admin" && caseItem.UserId != userId)
            {
                return Results.Json(new { error = "Acesso negado a este histórico de mensagens." }, statusCode: 403);
            }

            return Results.Ok(new { message = "Acesso liberado. Nenhuma mensagem encontrada ainda." });
        })
        .WithName("GetMessages")
        .WithTags("Messages")
        .RequireAuthorization();
    }
}
