using System.Threading.RateLimiting;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.RateLimiting;
using FluentValidation;
using Google.Cloud.Firestore;
using SafeLine.Api.Features.Reports;
using SafeLine.Api.Infrastructure.Firestore;
using SafeLine.Api.Infrastructure.Security;
using Serilog; // Adicionado Serilog

var builder = WebApplication.CreateBuilder(args);

// Config do Serilog
builder.Host.UseSerilog((context, configuration) => 
    configuration.WriteTo.Console().Enrich.FromLogContext());

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddValidatorsFromAssemblyContaining<CreateReportValidator>();

// Config do CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173")
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Configura a conexão com o FirestoreDb usando o Project ID
var projectId = builder.Configuration["Firebase:ProjectId"] ?? "safeline-lobios";
builder.Services.AddSingleton(_ => FirestoreDb.Create(projectId));

// Injeção de Dependências da Aplicação
builder.Services.AddScoped<IReportRepository, ReportRepository>();
builder.Services.AddHttpClient<ITurnstileService, TurnstileService>(); // Injeta o Turnstile com HttpClient

// Config do Rate Limit
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("StrictPublicPolicy", httpContext =>
    {
        // Pega o IP original
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetSlidingWindowLimiter(clientIp, _ =>
            new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 5, // Max de 5 requisições
                Window = TimeSpan.FromMinutes(1), // Minuto
                SegmentsPerWindow = 3,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0 // Não enfileirar, rejeitar imediatamente
            });
    });
});

var app = builder.Build();

// Inicializa o FirebaseAdmin para acesso ao banco
FirebaseApp.Create(new AppOptions
{
    Credential = GoogleCredential.GetApplicationDefault()
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Ativa o CORS antes do Rate Limit e Rotas
app.UseCors("AllowFrontend");

// Middleware do Rate Limit
app.UseRateLimiter();

app.MapGet("/health", () => Results.Ok(new { status = "SafeLine API is running securely." }));

// Mapeia o endpoint de criação de denúncias
app.MapCreateReportEndpoint();

// Mapeia o endpoint de consulta de denúncias
app.MapGetReportByProtocolEndpoint();

app.Run();