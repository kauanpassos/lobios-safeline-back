using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.GetCase;

public static class GetCaseEndpoint
{
    public static void MapGetCaseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/{id}", [Authorize] async (
            string id,
            [FromServices] ICaseRepository repository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            // Identifica quem está fazendo a requisição
            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? httpContext.User.FindFirstValue("sub")
                      ?? httpContext.User.FindFirstValue("userId");

            var userRole = httpContext.User.FindFirstValue(ClaimTypes.Role);

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            // Busca o caso no banco
            var caseItem = await repository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null)
            {
                return Results.NotFound(new { error = "Denúncia não encontrada." });
            }
            if (userRole != "Admin" && caseItem.UserId != userId)
            {
                return Results.Json(new { error = "Acesso negado a esta denúncia." }, statusCode: 403);
            }

            var response = new
            {
                caseItem.Id,
                caseItem.CategoryId,
                caseItem.Category,
                caseItem.Content,
                caseItem.Description,
                caseItem.Status,
                caseItem.CreatedAt
            };

            return Results.Ok(response);
        })
        .WithName("GetCase")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}