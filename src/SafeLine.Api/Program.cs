using System.IO;
using System.Threading.RateLimiting;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Microsoft.AspNetCore.RateLimiting;
using FluentValidation;
using Google.Cloud.Firestore;
using SafeLine.Api.Features.Reports;
using SafeLine.Api.Features.Auth;
using SafeLine.Api.Infrastructure.Firestore;
using SafeLine.Api.Infrastructure.Security;
using Serilog;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using SafeLine.Api.Infrastructure.Interfaces;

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

// Config de Credenciais
var gcpJson = Environment.GetEnvironmentVariable("GCP_CREDENTIALS");

if (!string.IsNullOrWhiteSpace(gcpJson))
{
    var tempKeyFilePath = Path.Combine(Path.GetTempPath(), "gcp-key.json");
    File.WriteAllText(tempKeyFilePath, gcpJson);
    Environment.SetEnvironmentVariable("GOOGLE_APPLICATION_CREDENTIALS", tempKeyFilePath);
}

var credential = GoogleCredential.GetApplicationDefault();

var projectId = builder.Configuration["Firebase:ProjectId"] ?? "safeline-lobios";
builder.Services.AddSingleton(_ => new FirestoreDbBuilder
{
    ProjectId = projectId,
    Credential = credential
}.Build());

// Injeção de Dependências da Aplicação
builder.Services.AddScoped<IReportRepository, ReportRepository>();
builder.Services.AddHttpClient<ITurnstileService, TurnstileService>();
builder.Services.AddHttpClient<FirebaseAuthService>();

// Lê o ID do projeto do appsettings
var firebaseProjectId = builder.Configuration["Firebase:ProjectId"];

// Config Autenticação JWT validando contra as chaves públicas do Google
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Authority = $"https://securetoken.google.com/{firebaseProjectId}";
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = $"https://securetoken.google.com/{firebaseProjectId}",
            ValidateAudience = true,
            ValidAudience = firebaseProjectId,
            ValidateLifetime = true
        };
    });

builder.Services.AddAuthorization();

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

// Habilita a autenticação e autorização na pipeline
app.UseAuthentication();
app.UseAuthorization();

// Inicializa o FirebaseAdmin para acesso ao banco usando a mesma credencial
FirebaseApp.Create(new AppOptions
{
    Credential = credential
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

// Mapeia os endpoints de Autenticação (Login e Cadastro)
app.MapRegisterEndpoint();
app.MapLoginEndpoint();

// Mapeia o endpoint de criação de denúncias
app.MapCreateReportEndpoint();

// Mapeia o endpoint de consulta de denúncias
app.MapGetReportByProtocolEndpoint();

// Mapeia o endpoint de atualização de status (RH)
app.MapUpdateReportStatusEndpoint();

app.Run();