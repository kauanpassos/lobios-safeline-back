using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Cases.AssignCase;

public static class AssignCaseEndpoint
{
    public static void MapAssignCaseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/cases/{id}/assign", async (
            string id,
            [FromBody] AssignCaseRequest request,
            HttpContext httpContext,
            ICaseRepository caseRepository,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            var assignedByUserId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(assignedByUserId))
            {
                return Results.Unauthorized();
            }

            var targetUser = await userRepository.GetByIdAsync(request.UserId, cancellationToken);
            if (targetUser == null)
            {
                return Results.NotFound(new { message = "O usuário de destino não foi encontrado." });
            }

            var existingCase = await caseRepository.GetByIdAsync(id, cancellationToken);
            if (existingCase == null)
            {
                return Results.NotFound(new { message = "O caso não foi encontrado." });
            }

            if (!SafeLine.Api.Infrastructure.Security.ResourceAuthorization.CanAssignCase(httpContext.User, existingCase))
            {
                return Results.Forbid();
            }

            try
            {
                await caseRepository.AssignUserAsync(id, request.UserId, assignedByUserId, cancellationToken);
            }
            catch (Exception)
            {
                return Results.Problem("Ocorreu um erro ao atribuir o caso. Tente novamente.");
            }

            return Results.Ok(new { message = "Caso atribuído com sucesso." });
        })
        .WithName("AssignCase")
        .WithTags("Cases")
        .RequireAuthorization();
    }
}
