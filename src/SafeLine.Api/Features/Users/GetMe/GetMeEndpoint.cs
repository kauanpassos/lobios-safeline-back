using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using SafeLine.Api.Infrastructure.Security;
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

            var user = await userRepository.GetByIdAsync(userId, cancellationToken);
            if (user == null)
            {
                return Results.NotFound(new { error = "Usuário não encontrado." });
            }

            return Results.Ok(new
            {
                id = user.Id,
                name = !string.IsNullOrWhiteSpace(user.Name) ? user.Name : user.Email,
                email = user.Email,
                role = ApplicationAuthorization.GetPrimaryRole(user.Roles),
                roles = user.Roles,
                permissions = ApplicationAuthorization.GetEffectivePermissions(user.Roles, user.Permissions),
                department = user.Department,
                joinedAt = user.CreatedAt.ToString("o")
            });
        })
        .WithName("GetMe")
        .WithTags("Users");
    }

}
