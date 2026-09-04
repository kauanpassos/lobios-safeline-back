using System.Security.Claims;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.CreateCase;

// DTO de Entrada
public record CreateCaseRequest(
    string CategoryId, 
    string Content, 
    string TurnstileToken,
    string? Category = null,
    string? Description = null
);

// Validador de Segurança e Regras de Negócio
public class CreateCaseValidator : AbstractValidator<CreateCaseRequest>
{
    public CreateCaseValidator()
    {
        RuleFor(x => x.CategoryId)
            .NotEmpty().WithMessage("A categoria é obrigatória.");

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("O relato não pode estar vazio.")
            .MinimumLength(10).WithMessage("O relato deve ter pelo menos 10 caracteres para ser compreensível.")
            .MaximumLength(5000).WithMessage("O relato excedeu o limite máximo de 5000 caracteres.");

        RuleFor(x => x.TurnstileToken)
            .NotEmpty().WithMessage("Validação de segurança obrigatória.");
    }
}

// DTO de Saída (O que vamos devolver ao frontend)
public record CreateCaseResponse(string Protocol, string Message);

// O Endpoint e a Lógica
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
            // Valida a requisição antes de tudo (Tamanho, campos vazios, etc)
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid)
            {
                return Results.ValidationProblem(validationResult.ToDictionary());
            }

            // Valida se o usuário é humano na Cloudflare
            var isHuman = await turnstileService.VerifyTokenAsync(request.TurnstileToken, cancellationToken);
            if (!isHuman)
            {
                return Results.BadRequest(new { Message = "Falha na validação de segurança anti-bot." });
            }

            // Captura o UserId se o usuário estiver logado no momento do envio
            var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                      ?? httpContext.User.FindFirst("sub")?.Value 
                      ?? httpContext.User.FindFirst("userId")?.Value;

            // Gera o Protocolo Público e o Hash Criptografado
            var rawProtocol = ProtocolGenerator.Generate();
            var protocolHash = HashHelper.ComputeSha256(rawProtocol);

            // Oculta o horário exato para proteger anonimato/janela temporal
            var timeWindow = GetTimeWindow(DateTimeOffset.UtcNow);
            var createdAtWindow = $"{DateTimeOffset.UtcNow:dd/MM/yyyy} - {timeWindow}";

            var newCase = new Case
            {
                Id = Guid.NewGuid().ToString(),
                CategoryId = request.CategoryId,
                Category = !string.IsNullOrWhiteSpace(request.Category) ? request.Category : request.CategoryId,
                Content = request.Content,
                Description = !string.IsNullOrWhiteSpace(request.Description) ? request.Description : request.Content,
                PublicProtocolHash = protocolHash,
                CreatedAtWindow = createdAtWindow,
                Status = "Nova",
                Priority = "Média",
                UserId = userId, // Atribui ID do usuário se logado, ou permanece nulo se anônimo
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            // Efetua a persistência no Firestore
            await repository.AddAsync(newCase, cancellationToken);

            // Retorna o protocolo em texto limpo para o usuário
            return Results.Ok(new CreateCaseResponse(
                rawProtocol,
                "Denúncia registrada. Guarde este protocolo com segurança, não há como recuperá-lo em caso de perda."
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy") // IP em memória/proteção contra abuso
        .WithTags("Cases");
    }

    // Método auxiliar para não gravar a hora exata na interface do RH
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
