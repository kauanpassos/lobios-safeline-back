using FluentValidation;
using SafeLine.Api.Infrastructure.Firestore;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Shared;

namespace SafeLine.Api.Features.Reports;

// DTO de Entrada
public record CreateReportRequest(string CategoryId, string Content, string TurnstileToken);

// Validador de Segurança e Regras de Negócio
public class CreateReportValidator : AbstractValidator<CreateReportRequest>
{
    public CreateReportValidator()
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
public record CreateReportResponse(string Protocol, string Message);

// O Endpoint e a Lógica
public static class CreateReportEndpoint
{
    public static void MapCreateReportEndpoint(this IEndpointRouteBuilder app)
    {
        // Rota POST
        app.MapPost("/api/v1/reports", async (
            CreateReportRequest request,
            IValidator<CreateReportRequest> validator,
            ITurnstileService turnstileService,
            IReportRepository repository,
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

            var report = new Report
            {
                CategoryId = request.CategoryId,
                Content = request.Content,
                PublicProtocolHash = protocolHash,
                CreatedAtWindow = createdAtWindow
            };

            // Efetua a persistência real no Firestore
            await repository.AddAsync(report, cancellationToken);

            // Retorna o protocolo em texto limpo para o usuário, mas armazena apenas o hash no banco
            return Results.Ok(new CreateReportResponse(
                rawProtocol,
                "Denúncia registrada. Guarde este protocolo com segurança, não há como recuperá-lo em caso de perda."
            ));
        })
        .RequireRateLimiting("StrictPublicPolicy") //IP em memória/proteção contra abuso
        .WithTags("Reports");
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