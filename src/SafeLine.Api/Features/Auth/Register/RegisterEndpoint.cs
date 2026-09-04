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
            IConfiguration configuration,
            CancellationToken cancellationToken) =>
        {
            try
            {
                var result = await authService.RegisterAsync(request, cancellationToken);
                var authorizedEmails = configuration.GetSection("AdminSettings:AuthorizedEmails").Get<string[]>() ?? Array.Empty<string>();
                var user = new User
                {
                    Id = result.LocalId,
                    Email = result.Email,
                    Name = request.Name,
                    Role = authorizedEmails.Contains(result.Email, StringComparer.OrdinalIgnoreCase) ? "Admin" : "User"
                };

                await userRepository.UpsertAsync(user, cancellationToken);
                var token = tokenService.GenerateToken(user);

                return Results.Ok(new
                {
                    Token = token,
                    Role = user.Role,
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
