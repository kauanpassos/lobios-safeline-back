using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Models;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Messages.CreateMessage;

public record CreateMessageRequest(string Content);

public static class CreateMessageEndpoint
{
    public static void MapCreateMessageEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/cases/{caseId}/messages", [Authorize] async (
            string caseId,
            [FromBody] CreateMessageRequest request,
            [FromServices] IMessageRepository messageRepository,
            [FromServices] ICaseRepository caseRepository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Content))
                return Results.BadRequest(new { error = "O conteúdo da mensagem é obrigatório." });

            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? httpContext.User.FindFirstValue("sub")
                      ?? httpContext.User.FindFirstValue("userId");
            var userRole = httpContext.User.FindFirstValue(ClaimTypes.Role) ?? "User";

            if (string.IsNullOrEmpty(userId))
                return Results.Unauthorized();

            var caseItem = await caseRepository.GetByIdAsync(caseId, cancellationToken);
            if (caseItem == null)
                return Results.NotFound(new { error = "Denúncia não encontrada." });

            if (userRole != "Admin" && caseItem.UserId != userId)
                return Results.Forbid();

            var message = new CaseMessage
            {
                CaseId = caseId,
                UserId = userId,
                SenderRole = userRole,
                Content = request.Content.Trim()
            };

            await messageRepository.CreateAsync(message, cancellationToken);
            return Results.Created($"/api/v1/cases/{caseId}/messages", message);
        })
        .WithName("CreateMessage")
        .WithTags("Messages")
        .RequireAuthorization();
    }
}