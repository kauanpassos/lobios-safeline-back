using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.CreateCase;

// DTO de entrada
public record CreateCaseRequest(
    string CategoryId, 
    string Title,
    string Description, 
    string TurnstileToken,
    string Priority = "Média",
    string? Category = null
);

// Validador de segurança e regras de negócio
public class CreateCaseValidator : AbstractValidator<CreateCaseRequest>
{
    public CreateCaseValidator()
    {
        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("A categoria é obrigatória.");

        RuleFor(x => x.Title)
            .NotEmpty().WithMessage("O assunto não pode estar vazio.")
            .MaximumLength(150).WithMessage("O assunto excedeu o limite máximo de 150 caracteres.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("O relato não pode estar vazio.")
            .MinimumLength(10).WithMessage("O relato deve ter pelo menos 10 caracteres para ser compreensível.")
            .MaximumLength(5000).WithMessage("O relato excedeu o limite máximo de 5000 caracteres.");

        RuleFor(x => x.TurnstileToken)
            .NotEmpty().WithMessage("Validação de segurança obrigatória.");
    }
}

// DTO de saída retornado ao frontend
public record CreateCaseResponse(string Protocol, string Message);

// Endpoint e lógica de orquestração
public static class CreateCaseEndpoint
{
    public static void MapCreateCaseEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota POST
        app.MapPost("/api/v1/cases", async (
            [FromBody] CreateCaseRequest request,
            [FromServices] IValidator<CreateCaseRequest> validator,
            [FromServices] ITurnstileService turnstileService,
            [FromServices] ICaseRepository repository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            // Valida a requisição antes de processá-la.
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                return Results.ValidationProblem(validationResult.ToDictionary());
            }

            // Verifica o desafio humano com a Cloudflare.
            var isHuman = await turnstileService.VerifyTokenAsync(request.TurnstileToken, cancellationToken);
            if (!isHuman)
            {
                return Results.BadRequest(new { Message = "Falha na validação de segurança anti-bot." });
            }

            // Lê o identificador do usuário quando a requisição está autenticada.
            var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                      ?? httpContext.User.FindFirst("sub")?.Value 
                      ?? httpContext.User.FindFirst("userId")?.Value;

            // Gera o protocolo público e seu hash criptográfico.
            var rawProtocol = ProtocolGenerator.Generate();
            var protocolHash = HashHelper.ComputeSha256(rawProtocol);

            // Oculta o horário exato para proteger o anonimato.
            var timeWindow = GetTimeWindow(DateTimeOffset.UtcNow);
            var createdAtWindow = $"{DateTimeOffset.UtcNow:dd/MM/yyyy} - {timeWindow}";

            var newCase = new Case
            {
                Id = Guid.NewGuid().ToString(),
                CategoryId = request.CategoryId,
                Category = !string.IsNullOrWhiteSpace(request.Category) ? request.Category : request.CategoryId,
                Title = request.Title,
                Content = request.Title, // Keep for backwards compatibility
                Description = request.Description,
                PublicProtocolHash = protocolHash,
                Protocol = rawProtocol,
                CreatedAtWindow = createdAtWindow,
                Status = "Recebido",
                Priority = string.IsNullOrWhiteSpace(request.Priority) ? "Média" : request.Priority,
                UserId = userId, // Mantém nulo para denúncias anônimas.
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            // Persiste a denúncia no Firestore.
            await repository.AddAsync(newCase, cancellationToken);

            // Retorna o protocolo em texto simples ao usuário.
            return Results.Ok(new CreateCaseResponse(
                rawProtocol,
                "Denúncia registrada. Guarde este protocolo com segurança, não há como recuperá-lo em caso de perda."
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy") // Proteção em memória contra abuso por IP.
        .WithTags("Cases");
    }

    // Evita expor o horário exato nas visões administrativas.
    private static string GetTimeWindow(DateTimeOffset time)
    {
        var hour = time.ToOffset(TimeSpan.FromHours(-3)).Hour;
        return hour switch
        {
            >= 6 and < 12 => "Manhã",
            >= 12 and < 18 => "Tarde",
            >= 18 and < 24 => "Noite",
            _ => "Madrugada"
        };
    }
}
