using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.DeleteCase;

public static class DeleteCaseEndpoint
{
    public static void MapDeleteCaseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/v1/cases/{id}", async (string id, ICaseRepository caseRepository, CancellationToken ct) =>
        {
            var deleted = await caseRepository.DeleteAsync(id, ct);

            if (!deleted)
            {
                return Results.NotFound();
            }

            return Results.Ok();
        })
        .RequireAuthorization()
        .WithTags("Cases");
    }
}
