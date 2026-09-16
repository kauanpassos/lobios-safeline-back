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

using SafeLine.Api.Middlewares; 

using SafeLine.Api.Infrastructure.Firestore;
using SafeLine.Api.Infrastructure.Firestore.Repositories;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;

using SafeLine.Api.Features.Auth.Login;
using SafeLine.Api.Features.Auth.ChangePassword;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Features.Authentication.Register;
using SafeLine.Api.Features.Cases.CreateCase;
using SafeLine.Api.Features.Cases.GetCase;
using SafeLine.Api.Features.Cases.GetMyCases;
using SafeLine.Api.Features.Cases.ListCases;
using SafeLine.Api.Features.Cases.ChangeStatus;
using SafeLine.Api.Features.Messages.GetMessages;
using SafeLine.Api.Features.Messages.CreateMessage;
using SafeLine.Api.Features.Users.GetMe;

var builder = WebApplication.CreateBuilder(args);

// Configuração do Serilog
builder.Host.UseSerilog((context, configuration) =>
    configuration.WriteTo.Console().Enrich.FromLogContext());

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddValidatorsFromAssemblyContaining<CreateCaseValidator>();

// Configuração do CORS
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins("http://localhost:5173", "https://safeline-lobios.web.app")
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Infraestrutura do Firestore
builder.Services.AddSingleton<FirestoreProvider>();
builder.Services.AddSingleton<FirestoreDb>(sp => sp.GetRequiredService<FirestoreProvider>().GetDb());
builder.Services.AddScoped<ICaseRepository, CaseRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IMessageRepository, MessageRepository>();

// Serviços externos e dependências de segurança
builder.Services.AddHttpClient<ITurnstileService, TurnstileService>();
builder.Services.AddHttpClient<FirebaseAuthService>();
builder.Services.AddScoped<ITokenService, TokenService>(); 

// Configuração da autenticação JWT
var jwtSecret = builder.Configuration["JwtSettings:Secret"];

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

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy => 
        policy.RequireClaim(ClaimTypes.Role, "Admin"));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
});

// Configuração do limite de requisições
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

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("AllowFrontend");
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Verificação de saúde
app.MapGet("/health", () => Results.Ok(new { status = "SafeLine API is running securely." }));

// Rotas de autenticação
app.MapRegisterEndpoint();
app.MapLoginEndpoint();
app.MapChangePasswordEndpoint();

// Rotas de casos e mensagens
app.MapCreateCaseEndpoint();
app.MapGetMyCasesEndpoint();
app.MapGetCaseEndpoint();
app.MapListCasesEndpoint();
app.MapChangeStatusEndpoint();
app.MapGetMessagesEndpoint();
app.MapCreateMessageEndpoint();
app.MapGetMeEndpoint();

app.Run();
