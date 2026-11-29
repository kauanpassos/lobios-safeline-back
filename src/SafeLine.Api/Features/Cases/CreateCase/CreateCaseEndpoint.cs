using System.Net;
using System.Text.RegularExpressions;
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
    string? TurnstileToken = null,
    string Priority = "Média",
    string? Category = null
);

// Validador de segurança e regras de negócio

public class CreateCaseValidator : AbstractValidator<CreateCaseRequest>
{
    private static readonly HashSet<string> ValidCategoryIds = new(StringComparer.Ordinal)
    {
        "assédio", "fraude", "conduta", "sugestao", "outro"
    };

    public CreateCaseValidator()
    {
        RuleFor(x => x.CategoryId)
            .Must(x => !string.IsNullOrWhiteSpace(x) && ValidCategoryIds.Contains(x))
            .WithMessage("Selecione uma categoria válida.");

        RuleFor(x => x.Title)
            .Must(x => !string.IsNullOrWhiteSpace(x))
            .WithMessage("O assunto não pode estar vazio ou conter apenas espaços.")
            .Must(x => x == null || x.Trim().Length <= 150)
            .WithMessage("O assunto excedeu o limite máximo de 150 caracteres.");

        RuleFor(x => x.Description)
            .Must(x => !string.IsNullOrWhiteSpace(x))
            .WithMessage("O relato não pode estar vazio ou conter apenas espaços.")
            .Must(x => x != null && x.Trim().Length >= 10)
            .WithMessage("O relato deve ter pelo menos 10 caracteres válidos para ser compreensível.")
            .Must(x => x == null || x.Trim().Length <= 5000)
            .WithMessage("O relato excedeu o limite máximo de 5000 caracteres.");
    }
}
// DTO de saída retornado ao frontend
public record CreateCaseResponse(string CaseId, string Protocol, string Message);

// Endpoint e lógica de orquestração
public static class CreateCaseEndpoint
{
    public static void MapCreateCaseEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/v1/cases", async (
            [FromBody] CreateCaseRequest request,
            [FromServices] IValidator<CreateCaseRequest> validator,
            [FromServices] ITurnstileService turnstileService,
            [FromServices] ICaseRepository repository,
            HttpContext httpContext,
            CancellationToken cancellationToken) =>
        {
            var normalizedRequest = request with
            {
                Title = NormalizeTitle(request.Title),
                Description = NormalizeDescription(request.Description)
            };

            var validationResult = await validator.ValidateAsync(normalizedRequest, cancellationToken);
            if (!validationResult.IsValid)
            {
                return Results.ValidationProblem(validationResult.ToDictionary());
            }

            // Validação Anti-Bot (Cloudflare Turnstile)
            var isHuman = await turnstileService.VerifyTokenAsync(request.TurnstileToken ?? string.Empty, cancellationToken);
            if (!isHuman)
            {
                return Results.BadRequest(new { Message = "Falha na validação de segurança anti-bot." });
            }

            // Sanitização contra Stored XSS
            var sanitizedTitle = SanitizeInput(normalizedRequest.Title);
            var sanitizedDescription = SanitizeInput(normalizedRequest.Description);
            var category = request.CategoryId switch
            {
                "assédio" => "Assédio",
                "fraude" => "Fraude",
                "conduta" => "Conduta",
                "sugestao" => "Sugestão",
                "outro" => "Outro",
                _ => throw new InvalidOperationException("Categoria não validada.")
            };

            // Identificação opcional do usuário
            var userId = httpContext.User.GetUserId();

            // Geração de protocolo seguro e mascaramento de timestamp para anonimato
            var rawProtocol = ProtocolGenerator.Generate();
            var protocolHash = HashHelper.ComputeSha256(rawProtocol);

            var timeWindow = GetTimeWindow(DateTimeOffset.UtcNow);
            var createdAtWindow = $"{DateTimeOffset.UtcNow:dd/MM/yyyy} - {timeWindow}";

            var newCase = new Case
            {
                Id = Guid.NewGuid().ToString(),
                CategoryId = request.CategoryId,
                Category = category,
                Title = sanitizedTitle,
                Content = sanitizedDescription,
                Description = sanitizedDescription,
                PublicProtocolHash = protocolHash,
                Protocol = rawProtocol,
                CreatedAtWindow = createdAtWindow,
                Status = "Recebido",
                Priority = "Média",
                UserId = userId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await repository.AddAsync(newCase, cancellationToken);

            return Results.Ok(new CreateCaseResponse(
                newCase.Id,
                rawProtocol,
                "Denúncia registrada. Guarde este protocolo com segurança, não há como recuperá-lo em caso de perda."
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy")
        .WithTags("Cases");
    }

    // Método de sanitização contra XSS
    private static string SanitizeInput(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;

        var noHtml = Regex.Replace(input, @"<[^>]*>", string.Empty);

        return WebUtility.HtmlEncode(noHtml.Trim());
    }

    private static string NormalizeTitle(string? title) =>
        string.Join(' ', (title ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string NormalizeDescription(string? description)
    {
        if (string.IsNullOrWhiteSpace(description))
        {
            return string.Empty;
        }

        var normalizedLines = description
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace('\r', '\n')
            .Split('\n')
            .Select(line => Regex.Replace(line, @"[ \t]+", " ").Trim());

        return Regex.Replace(string.Join('\n', normalizedLines), @"\n{3,}", "\n\n").Trim();
    }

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
