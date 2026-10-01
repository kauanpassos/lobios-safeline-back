using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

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

            var response = new
            {
                caseItem.Id,
                caseItem.CategoryId,
                caseItem.Category,
                caseItem.Title,
                caseItem.Content,
                caseItem.Description,
                caseItem.Status,
                caseItem.Priority,
                caseItem.CreatedAtWindow,
                caseItem.CreatedAt
            };

            return Results.Ok(response);
        })
        .WithName("GetCase")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}
