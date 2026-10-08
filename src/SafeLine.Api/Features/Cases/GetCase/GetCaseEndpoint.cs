using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.GetCase;

public record GetCaseResponse(
    string Id,
    string CategoryId,
    string Category,
    string Title,
    string Content,
    string Description,
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Priority,
    string CreatedAtWindow,
    DateTime CreatedAt,
    DateTime? UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<string>? AssignedUserIds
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
            var userId = httpContext.User.GetUserId();

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            var caseItem = await repository.GetByIdAsync(id, cancellationToken);
            if (caseItem == null)
            {
                return Results.NotFound(new { error = "Denúncia não encontrada." });
            }

            if (!CaseAuthorizationHelper.CanReadCaseDetails(httpContext.User, caseItem))
            {
                return Results.Forbid(); 
            }

            var canViewPriority = CaseAuthorizationHelper.CanViewCasePriority(httpContext.User);

            var response = new GetCaseResponse(
                caseItem.Id,
                caseItem.CategoryId,
                caseItem.Category,
                caseItem.Title,
                caseItem.Content,
                caseItem.Description,
                caseItem.Status,
                canViewPriority ? caseItem.Priority : null,
                caseItem.CreatedAtWindow,
                caseItem.CreatedAt,
                caseItem.UpdatedAt,
                canViewPriority ? caseItem.AssignedUserIds?.ToArray() ?? Array.Empty<string>() : null
            );

            return Results.Ok(response);
        })
        .WithName("GetCase")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}
