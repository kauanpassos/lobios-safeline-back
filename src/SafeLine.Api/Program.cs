using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Google.Cloud.Firestore;
using FluentValidation;
using Serilog;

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

builder.Services.AddHttpClient<ITurnstileService, TurnstileService>();
builder.Services.AddHttpClient<FirebaseAuthService>();

// Config Autenticação JWT (Firebase)
var firebaseProjectId = builder.Configuration["Firebase:ProjectId"] ?? "safeline-lobios";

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