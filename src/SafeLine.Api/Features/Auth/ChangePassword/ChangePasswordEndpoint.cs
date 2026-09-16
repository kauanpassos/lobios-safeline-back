using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Auth.ChangePassword;

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public static class ChangePasswordEndpoint
{
    private static readonly Regex StrongPasswordPattern = new(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[^A-Za-z\d]).{8,}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static void MapChangePasswordEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/change-password", [Authorize] async (
            ChangePasswordRequest request,
            HttpContext httpContext,
            IUserRepository userRepository,
            FirebaseAuthService authService,
            ILoggerFactory loggerFactory,
            CancellationToken cancellationToken) =>
        {
            var logger = loggerFactory.CreateLogger("ChangePasswordEndpoint");

            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
            {
                return Results.Unauthorized();
            }

            if (string.IsNullOrWhiteSpace(request.CurrentPassword))
            {
                return Results.BadRequest(new { error = "A senha atual é obrigatória." });
            }

            if (string.IsNullOrWhiteSpace(request.NewPassword) || !StrongPasswordPattern.IsMatch(request.NewPassword))
            {
                return Results.BadRequest(new { error = "A nova senha deve possuir 8+ caracteres, incluindo maiúscula, minúscula, número e caractere especial." });
            }

            if (string.Equals(request.CurrentPassword, request.NewPassword, StringComparison.Ordinal))
            {
                return Results.BadRequest(new { error = "A nova senha não pode ser igual à senha atual. Escolha outra senha." });
            }

            var user = await userRepository.GetByIdAsync(userId, cancellationToken);
            if (user == null)
            {
                return Results.NotFound(new { error = "Usuário não encontrado." });
            }

            try
            {
                await authService.ChangePasswordAsync(user.Email, request.CurrentPassword, request.NewPassword, cancellationToken);
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("incorretos", StringComparison.OrdinalIgnoreCase))
            {
                return Results.BadRequest(new { error = "A senha atual informada está incorreta." });
            }
            catch (InvalidOperationException)
            {
                return Results.BadRequest(new { error = "Não foi possível validar a alteração da senha." });
            }

            logger.LogInformation("Password changed for user {UserId}", userId);

            return Results.Ok(new { message = "Senha alterada com sucesso." });
        })
        .WithName("ChangePassword")
        .WithTags("Auth");
    }
}
