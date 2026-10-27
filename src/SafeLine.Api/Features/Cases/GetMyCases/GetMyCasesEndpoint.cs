using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.GetMyCases;

public record MyCasesResponse(
    string Id,
    string Protocol,
    string CategoryId,
    string Category,
    string Title,
    string Description,
    string Status,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Priority,
    DateTime CreatedAt
);

public static class GetMyCasesEndpoint
{
    public static void MapGetMyCasesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/my", async (
            [FromServices] ICaseRepository repository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.GetUserId();

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            var canViewPriority = CaseAuthorizationHelper.CanViewCasePriority(httpContext.User);
            var cases = await repository.GetByUserIdAsync(userId, cancellationToken);

            var response = cases.Select(c => new MyCasesResponse(
                c.Id,
                ProtocolGenerator.FormatProtocol(c.Protocol, c.Id),
                c.CategoryId ?? "outro",
                string.IsNullOrWhiteSpace(c.Category) ? (c.CategoryId ?? "outro") : c.Category,
                c.Title ?? c.Content ?? string.Empty,
                string.IsNullOrWhiteSpace(c.Description) ? (c.Content ?? string.Empty) : c.Description,
                string.IsNullOrWhiteSpace(c.Status) ? "Recebido" : c.Status,
                canViewPriority ? (string.IsNullOrWhiteSpace(c.Priority) ? "Média" : c.Priority) : null,
                c.CreatedAt
            ));

            return Results.Ok(response);
        })
        .WithName("GetMyCases")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}
