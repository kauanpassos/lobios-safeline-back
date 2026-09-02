using FluentValidation;
using SafeLine.Api.Domain;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Cases.CreateCase;

// DTO de Entrada
public record CreateCaseRequest(string CategoryId, string Content, string TurnstileToken);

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
            CreateCaseRequest request,
            IValidator<CreateCaseRequest> validator,
            ITurnstileService turnstileService,
            ICaseRepository repository,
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

            // Gera o Protocolo Público e o Hash Criptografado
            var rawProtocol = ProtocolGenerator.Generate();
            var protocolHash = HashHelper.ComputeSha256(rawProtocol);

            // Oculta o horário para evitar a identificação de tempo
            var timeWindow = GetTimeWindow(DateTimeOffset.UtcNow);
            var createdAtWindow = $"{DateTimeOffset.UtcNow:dd/MM/yyyy} - {timeWindow}";

            var newCase = new Case
            {
                CategoryId = request.CategoryId,
                Content = request.Content,
                PublicProtocolHash = protocolHash,
                CreatedAtWindow = createdAtWindow
            };

            // Efetua a persistência real no Firestore
            await repository.AddAsync(newCase, cancellationToken);

            // Retorna o protocolo em texto limpo para o usuário, mas armazena apenas o hash no banco
            return Results.Ok(new CreateCaseResponse(
                rawProtocol,
                "Denúncia registrada. Guarde este protocolo com segurança, não há como recuperá-lo em caso de perda."
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy") //IP em memória/proteção contra abuso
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
