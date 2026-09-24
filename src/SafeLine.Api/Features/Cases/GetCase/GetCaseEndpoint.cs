using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Features.Cases.GetCase;

public record GetCaseDetailResponse(
    string Id, 
    string CategoryId, 
    string Category, 
    string Content, 
    string Description, 
    string Status, 
    string Priority,
    DateTime CreatedAt
);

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
            var caseItem = await repository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null) return Results.NotFound(new { error = "Denúncia não encontrada." });

            if (!ResourceAuthorization.CanReadCase(httpContext.User, caseItem))
            {
                return Results.Json(new { error = "Acesso negado a esta denúncia." }, statusCode: 403);
            }

            var response = new GetCaseDetailResponse(
                caseItem.Id,
                caseItem.CategoryId,
                caseItem.Category,
                caseItem.Content,
                caseItem.Description,
                caseItem.Status,
                caseItem.Priority,
                caseItem.CreatedAt
            );

            return Results.Ok(response);
        })
        .WithName("GetCase")
        .WithTags("Cases");
    }
}
