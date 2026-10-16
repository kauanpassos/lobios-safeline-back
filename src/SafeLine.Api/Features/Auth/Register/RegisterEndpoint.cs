using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

namespace SafeLine.Api.Features.Authentication.Register;

public static class RegisterEndpoint
{
    public static void MapRegisterEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/register", async (
            RegisterRequest request, 
            FirebaseAuthService authService,
            IUserRepository userRepository,
            ITokenService tokenService,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var name = request.Name?.Trim();
                if (string.IsNullOrWhiteSpace(name))
                {
                    return Results.BadRequest(new { message = "O nome é obrigatório." });
                }

                var result = await authService.RegisterAsync(request, cancellationToken);
                var user = new User
                {
                    Id = result.LocalId,
                    Email = result.Email,
                    EmailVerified = result.EmailVerified,
                    Name = name,
                    Roles = [ApplicationAuthorization.Collaborator],
                    AuthorizationVersion = 1
                };

                await userRepository.UpsertAsync(user, cancellationToken);
                var token = tokenService.GenerateToken(user);

                return Results.Ok(new
                {
                    Token = token,
                    Role = ApplicationAuthorization.GetPrimaryRole(user.Roles),
                    Roles = user.Roles,
                    Permissions = ApplicationAuthorization.GetEffectivePermissions(user.Roles, user.Permissions),
                    UserId = user.Id,
                    Email = user.Email
                });
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
        })
        .AllowAnonymous()
        .RequireRateLimiting("StrictPublicPolicy");
    }
}
