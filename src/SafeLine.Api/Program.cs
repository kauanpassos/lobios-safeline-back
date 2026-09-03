using System.Text;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Google.Cloud.Firestore;
using FluentValidation;
using Serilog;
using Microsoft.AspNetCore.HttpOverrides;

// ADICIONADO: Namespace dos Middlewares (Resolve A4)
using SafeLine.Api.Middlewares; 

using SafeLine.Api.Infrastructure.Firestore;
using SafeLine.Api.Infrastructure.Firestore.Repositories;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Features.Authentication.Login;
using SafeLine.Api.Features.Authentication.Register;
using SafeLine.Api.Features.Cases.CreateCase;
using SafeLine.Api.Features.Cases.GetCase;
using SafeLine.Api.Features.Cases.ListCases;
using SafeLine.Api.Features.Cases.ChangeStatus;

var builder = WebApplication.CreateBuilder(args);

// Config do Serilog
builder.Host.UseSerilog((context, configuration) =>
    configuration.WriteTo.Console().Enrich.FromLogContext());

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddValidatorsFromAssemblyContaining<CreateCaseValidator>();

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

// Infraestrutura do Firestore
builder.Services.AddSingleton<FirestoreProvider>();
builder.Services.AddSingleton<FirestoreDb>(sp => sp.GetRequiredService<FirestoreProvider>().GetDb());
builder.Services.AddScoped<ICaseRepository, CaseRepository>();

// Injeção de Serviços Externos e Segurança
builder.Services.AddHttpClient<ITurnstileService, TurnstileService>();
builder.Services.AddHttpClient<FirebaseAuthService>();
builder.Services.AddScoped<ITokenService, TokenService>(); 

// Config Autenticação JWT
var jwtSecret = builder.Configuration["JwtSettings:Secret"];

// Correção A2: Proteção Crítica! Impede a API de rodar se não houver um segredo forte.
if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
{
    throw new InvalidOperationException("CRÍTICO: O segredo JWT não está configurado ou é muito fraco (mínimo 32 caracteres exigido).");
}
var key = Encoding.ASCII.GetBytes(jwtSecret);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = false; 
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["JwtSettings:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["JwtSettings:Audience"],
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero 
        };
    });

// Criação da Política que exige a Role "Admin"
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => 
        policy.RequireClaim(ClaimTypes.Role, "Admin"));
});

// Configuração para ler o IP Real atrás de Proxies/Cloudflare
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    
    // Correção A1: Removemos os .Clear() perigosos e configuramos um limite seguro de saltos
    options.ForwardLimit = 1;
});

// Config do Rate Limit
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("StrictPublicPolicy", httpContext =>
    {
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetSlidingWindowLimiter(clientIp, _ =>
            new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 5,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 3,
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });
});

var app = builder.Build();

// Correção A4: TRATAMENTO GLOBAL DE EXCEÇÕES SEMPRE PRIMEIRO NO PIPELINE!
app.UseMiddleware<ExceptionHandlingMiddleware>();

// LER IP REAL NO PIPELINE!
app.UseForwardedHeaders();

// Pipeline de Requisições
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Health Check
app.MapGet("/health", () => Results.Ok(new { status = "SafeLine API is running securely." }));

// Rotas de Autenticação
app.MapRegisterEndpoint();
app.MapLoginEndpoint();

// Rotas de Casos
app.MapCreateCaseEndpoint();
app.MapGetCaseEndpoint();
app.MapListCasesEndpoint();
app.MapChangeStatusEndpoint();

app.Run();
