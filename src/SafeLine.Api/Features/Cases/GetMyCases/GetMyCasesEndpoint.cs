using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.GetMyCases;

public record MyCasesResponse(
    string Id,
    string CategoryId,
    string Category,
    string Title,
    string Description,
    string Status,
    string Priority,
    DateTime CreatedAt
);

public static class GetMyCasesEndpoint
{
    public static void MapGetMyCasesEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/cases/my", async (
            [FromServices] ICaseRepository repository,
            [FromServices] ILogger<object> logger,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var userId = httpContext.User.GetUserId();

                if (string.IsNullOrEmpty(userId))
                {
                    return Results.Unauthorized();
                }

                var cases = await repository.GetByUserIdAsync(userId, cancellationToken);
                var caseList = cases.ToList();

                var response = caseList.Select(c => new MyCasesResponse(
                    c.Id,
                    c.CategoryId ?? "outro",
                    string.IsNullOrWhiteSpace(c.Category) ? (c.CategoryId ?? "outro") : c.Category,
                    c.Title ?? c.Content ?? string.Empty,
                    string.IsNullOrWhiteSpace(c.Description) ? (c.Content ?? string.Empty) : c.Description,
                    string.IsNullOrWhiteSpace(c.Status) ? "Recebido" : c.Status,
                    string.IsNullOrWhiteSpace(c.Priority) ? "Média" : c.Priority,
                    c.CreatedAt
                ));

                return Results.Ok(response);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Erro ao carregar denúncias do usuário");
                return Results.Ok(Array.Empty<MyCasesResponse>());
            }
        })
        .WithName("GetMyCases")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}

