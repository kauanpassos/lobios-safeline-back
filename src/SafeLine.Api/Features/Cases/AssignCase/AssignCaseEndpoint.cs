using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.AssignCase;

public static class AssignCaseEndpoint
{
    public static void MapAssignCaseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/cases/{id}/assign", [Authorize(Roles = "Admin,HR")] async (
            string id,
            [FromBody] AssignCaseRequest request,
            HttpContext httpContext,
            ICaseRepository caseRepository,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            var assignedByUserId = httpContext.User.GetUserId();
            if (string.IsNullOrEmpty(assignedByUserId))
            {
                return Results.Unauthorized();
            }

            var existingCase = await caseRepository.GetByIdAsync(id, cancellationToken);
            if (existingCase == null)
            {
                return Results.NotFound(new { message = "O caso não foi encontrado." });
            }

            if (string.IsNullOrWhiteSpace(request.UserId))
            {
                return Results.BadRequest(new { message = "O identificador do responsável é obrigatório." });
            }

            var targetUser = await userRepository.GetByIdAsync(request.UserId, cancellationToken);
            if (targetUser == null)
            {
                return Results.NotFound(new { message = "O usuário de destino não foi encontrado." });
            }

            await caseRepository.AssignUserAsync(id, request.UserId, assignedByUserId, cancellationToken);
            return Results.Ok(new { message = "Caso atribuído com sucesso." });
        })
        .WithName("AssignCase")
        .WithTags("Cases");
    }
}
