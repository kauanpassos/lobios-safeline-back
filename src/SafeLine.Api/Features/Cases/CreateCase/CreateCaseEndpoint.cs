using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.CreateCase;

public record CreateCaseRequest(
    string CategoryId, 
    string Title,
    string Description, 
    string TurnstileToken,
    string? Category = null
);

public class CreateCaseValidator : AbstractValidator<CreateCaseRequest>
{
    public CreateCaseValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty().WithMessage("A categoria é obrigatória.");
        RuleFor(x => x.Title).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Description).NotEmpty().MinimumLength(10).MaximumLength(5000);
        RuleFor(x => x.TurnstileToken).NotEmpty().WithMessage("Validação de segurança obrigatória.");
    }
}

public record CreateCaseResponse(string Protocol, string Message);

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
            var validationResult = await validator.ValidateAsync(request, cancellationToken);
            if (!validationResult.IsValid) return Results.ValidationProblem(validationResult.ToDictionary());

            var isHuman = await turnstileService.VerifyTokenAsync(request.TurnstileToken, cancellationToken);
            if (!isHuman) return Results.BadRequest(new { Message = "Falha na validação de segurança anti-bot." });

            var sanitizedTitle = SanitizeInput(request.Title);
            var sanitizedDescription = SanitizeInput(request.Description);
            var rawCategory = !string.IsNullOrWhiteSpace(request.Category) ? request.Category : request.CategoryId;
            var sanitizedCategory = SanitizeInput(rawCategory);

            var userId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                      ?? httpContext.User.FindFirst("sub")?.Value 
                      ?? httpContext.User.FindFirst("userId")?.Value;

            var rawProtocol = ProtocolGenerator.Generate();
            var protocolHash = HashHelper.ComputeSha256(rawProtocol);
            var createdAtWindow = $"{DateTimeOffset.UtcNow:dd/MM/yyyy} - {GetTimeWindow(DateTimeOffset.UtcNow)}";
            var newCase = Case.Create(
                sanitizedTitle, 
                sanitizedDescription, 
                SanitizeInput(request.CategoryId), 
                sanitizedCategory, 
                userId, 
                protocolHash,
                createdAtWindow
            );

            await repository.AddAsync(newCase, cancellationToken);

            return Results.Ok(new CreateCaseResponse(
                rawProtocol,
                "Denúncia registrada. Guarde este protocolo com segurança, não há como recuperá-lo em caso de perda."
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy")
        .WithTags("Cases");
    }

    private static string SanitizeInput(string input)
    {
        if (string.IsNullOrWhiteSpace(input)) return string.Empty;
        var noHtml = Regex.Replace(input, @"<[^>]*>", string.Empty);
        return WebUtility.HtmlEncode(noHtml.Trim());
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
