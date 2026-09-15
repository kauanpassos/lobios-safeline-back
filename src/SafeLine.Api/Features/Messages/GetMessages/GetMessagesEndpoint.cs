using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Messages.GetMessages;

public static class GetMessagesEndpoint
{
    public static void MapGetMessagesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/{caseId}/messages", async (
            string caseId,
            [FromServices] IMessageRepository messageRepository,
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
                return Results.NotFound(new { error = "Denúncia não encontrada." });

            if (userRole != "Admin" && caseItem.UserId != userId)
                return Results.Forbid();

            var messages = await messageRepository.GetByCaseIdAsync(caseId, cancellationToken);
            return Results.Ok(messages);
        })
        .WithName("GetMessages")
        .WithTags("Messages")
        .RequireAuthorization();
    }
}
