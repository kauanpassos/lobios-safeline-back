using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Users.GetMe;

public static class GetMeEndpoint
{
    public static void MapGetMeEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/users/me", [Authorize] async (
            HttpContext httpContext,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier)
                      ?? httpContext.User.FindFirstValue("sub")
                      ?? httpContext.User.FindFirstValue("userId");

            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            var user = await userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return Results.NotFound(new { error = "Usuário não encontrado." });
            }

            var roleClaim = httpContext.User.FindFirstValue(ClaimTypes.Role) ?? user.Role;

            return Results.Ok(new
            {
                id = user.Id,
                name = !string.IsNullOrWhiteSpace(user.Name) ? user.Name : user.Email,
                email = user.Email,
                role = MapRole(roleClaim),
                department = user.Department,
                joinedAt = user.CreatedAt.ToString("o")
            });
        })
        .WithName("GetMe")
        .WithTags("Users");
    }

    private static string MapRole(string? role)
    {
        return role switch
        {
            "Admin" or "Administrator" or "Administrador" => "Administrador",
            "Analista" or "Compliance" => "Analista de Compliance",
            "Investigador" => "Investigador",
            _ => "Colaborador"
        };
    }
}
