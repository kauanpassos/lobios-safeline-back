using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Logging;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Auth.ChangePassword;

public record ChangePasswordRequest(string CurrentPassword, string NewPassword);

public static class ChangePasswordEndpoint
{
    public static void MapChangePasswordEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/auth/change-password", [Authorize] async (
            ChangePasswordRequest request,
            HttpContext httpContext,
            IUserRepository userRepository,
            FirebaseAuthService authService,
            ILoggerFactory loggerFactory, // CORREÇÃO: Usando ILoggerFactory para evitar falha de injeção
            CancellationToken cancellationToken) =>
        {
            // CORREÇÃO: Criando a instância do logger manualmente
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

            if (string.IsNullOrWhiteSpace(request.NewPassword) || request.NewPassword.Length < 6)
            {
                return Results.BadRequest(new { error = "A nova senha deve possuir no mínimo 6 caracteres." });
            }

            var user = await userRepository.GetByIdAsync(userId);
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

            logger.LogInformation("Password changed for user {UserId}", userId);

            return Results.Ok(new { message = "Senha alterada com sucesso." });
        })
        .WithName("ChangePassword")
        .WithTags("Auth");
    }
}
