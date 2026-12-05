using System.Text;
using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Google.Cloud.Firestore;
using FluentValidation;
using Serilog;
using Serilog.Events;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.SignalR;

using SafeLine.Api.Middlewares;

using SafeLine.Api.Infrastructure.Firestore;
using SafeLine.Api.Infrastructure.Firestore.Repositories;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Infrastructure.Storage;
using SafeLine.Api.Shared;

using SafeLine.Api.Features.Auth.Login;
using SafeLine.Api.Features.Auth.ChangePassword;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Features.Authentication.Register;
using SafeLine.Api.Features.Cases.CreateCase;
using SafeLine.Api.Features.Cases.GetCase;
using SafeLine.Api.Features.Cases.GetMyCases;
using SafeLine.Api.Features.Cases.ListCases;
using SafeLine.Api.Features.Cases.ChangeStatus;
using SafeLine.Api.Features.Cases.ChangePriority;
using SafeLine.Api.Features.Cases.AssignCase;
using SafeLine.Api.Features.Cases.DeleteCase;
using SafeLine.Api.Features.Cases.GetStatusHistory;
using SafeLine.Api.Features.Cases.Attachments;
using SafeLine.Api.Features.Messages; // Namespace do ChatHub
using SafeLine.Api.Features.Messages.GetMessages;
using SafeLine.Api.Features.Messages.CreateMessage;
using SafeLine.Api.Features.Users.GetMe;
using SafeLine.Api.Features.Users.SearchHrUsers;
using SafeLine.Api.Features.Users.Claims;

var builder = WebApplication.CreateBuilder(args);
var allowedCorsOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? [];
if (allowedCorsOrigins.Any(origin =>
        !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
        !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
        !string.Equals(uri.GetLeftPart(UriPartial.Authority), origin, StringComparison.OrdinalIgnoreCase)))
{
    throw new InvalidOperationException("Cors:AllowedOrigins deve conter origens HTTPS sem caminho.");
}

builder.Host.UseSerilog((context, configuration) =>
    configuration
        .MinimumLevel.Override("Microsoft.AspNetCore.Hosting.Diagnostics", LogEventLevel.Warning)
        .WriteTo.Console()
        .Enrich.FromLogContext());

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddValidatorsFromAssemblyContaining<CreateCaseValidator>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.SetIsOriginAllowed(origin =>
            allowedCorsOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase) ||
            (builder.Environment.IsDevelopment() &&
             Uri.TryCreate(origin, UriKind.Absolute, out var uri) &&
             uri.Scheme == Uri.UriSchemeHttp &&
             uri.IsLoopback))
            .AllowAnyMethod()
            .AllowAnyHeader()
            .AllowCredentials(); 
    });
});

builder.Services.AddSignalR();

// Infraestrutura de Segurança do SignalR
builder.Services.AddSingleton<SignalRConnectionManager>();
builder.Services.AddSingleton<IUserIdProvider, CustomUserIdProvider>();

builder.Services.AddSingleton<FirestoreProvider>();
builder.Services.AddSingleton<FirestoreDb>(sp => sp.GetRequiredService<FirestoreProvider>().GetDb());
builder.Services.AddScoped<ICaseRepository, CaseRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IMessageRepository, MessageRepository>();
builder.Services.AddScoped<IAttachmentRepository, AttachmentRepository>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton<IStorageService, LocalStorageService>();
builder.Services.AddHttpClient<ITurnstileService, TurnstileService>();
builder.Services.AddHttpClient<FirebaseAuthService>();
builder.Services.AddScoped<ITokenService, TokenService>();

var jwtSecret = builder.Configuration["JwtSettings:Secret"];
var jwtIssuer = builder.Configuration["JwtSettings:Issuer"];
var jwtAudience = builder.Configuration["JwtSettings:Audience"];

if (string.IsNullOrWhiteSpace(jwtSecret) || jwtSecret.Length < 32)
{
    throw new InvalidOperationException("CRÍTICO: O segredo JWT não está configurado ou é muito fraco (mínimo 32 caracteres exigido).");
}
if (string.IsNullOrWhiteSpace(jwtIssuer) || string.IsNullOrWhiteSpace(jwtAudience))
{
    throw new InvalidOperationException("JwtSettings:Issuer e JwtSettings:Audience devem estar configurados.");
}
var key = Encoding.UTF8.GetBytes(jwtSecret);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
        options.SaveToken = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(key),
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = true,
            ValidAudience = jwtAudience,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero,
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = ClaimTypes.NameIdentifier
        };

        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = async context =>
            {
                var principal = context.Principal;
                var userId = principal?.GetUserId();
                var versionValue = principal?.FindFirstValue(ApplicationAuthorization.AuthorizationVersionClaimType);
                var userRepository = context.HttpContext.RequestServices.GetRequiredService<IUserRepository>();
                if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(versionValue))
                {
                    context.Fail("Token sem versão de autorização válida.");
                    return;
                }

                var user = await userRepository.GetByIdAsync(userId, context.HttpContext.RequestAborted);
                var isAuthorizationRefresh =
                    HttpMethods.IsPost(context.HttpContext.Request.Method) &&
                    context.HttpContext.Request.Path.Equals(
                        "/api/v1/users/me/refresh",
                        StringComparison.OrdinalIgnoreCase);
                if (user is null ||
                    (!isAuthorizationRefresh &&
                     !ApplicationAuthorization.IsAuthorizationVersionCurrent(
                         user.AuthorizationVersion, versionValue)))
                {
                    context.Fail("A sessão foi revogada. Autentique-se novamente.");
                    return;
                }

                if (principal?.IsInRole(ApplicationAuthorization.Admin) == true &&
                    (!user.EmailVerified ||
                     !string.Equals(
                         principal.FindFirstValue("email_verified"),
                         "true",
                         StringComparison.OrdinalIgnoreCase) ||
                     !ApplicationAuthorization.IsDesignatedAdminAccount(user.Email) ||
                     !ApplicationAuthorization.IsDesignatedAdminAccount(
                         principal.FindFirstValue(ClaimTypes.Email) ??
                         principal.FindFirstValue("email"))))
                {
                    context.Fail("O papel ADMIN está restrito à conta administrativa designada.");
                }
            },
            OnMessageReceived = context =>
            {
                var accessToken = context.Request.Query["access_token"];
                var path = context.HttpContext.Request.Path;
                if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hub/chat"))
                {
                    context.Token = accessToken;
                }
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("AdminOnly", policy =>
        policy.RequireRole(ApplicationAuthorization.Admin));
    options.AddPolicy("ClaimsAdministration", policy =>
        policy.RequireRole(ApplicationAuthorization.Admin, ApplicationAuthorization.HrAdmin));
    options.AddPolicy("CasesReadAll", policy =>
        policy.RequireClaim(ApplicationAuthorization.PermissionClaimType, ApplicationAuthorization.ReadAllCases));
    options.AddPolicy("CasesManageStatus", policy =>
        policy.RequireClaim(ApplicationAuthorization.PermissionClaimType, ApplicationAuthorization.ManageCaseStatus));
    options.AddPolicy("CasesManagePriority", policy =>
        policy.RequireClaim(ApplicationAuthorization.PermissionClaimType, ApplicationAuthorization.ManageCasePriority));
    options.AddPolicy("CasesAssign", policy =>
        policy.RequireClaim(ApplicationAuthorization.PermissionClaimType, ApplicationAuthorization.AssignCases));
    options.AddPolicy("CasesDelete", policy =>
        policy.RequireClaim(ApplicationAuthorization.PermissionClaimType, ApplicationAuthorization.DeleteCases));
    options.AddPolicy("AttachmentsDelete", policy =>
        policy.RequireClaim(ApplicationAuthorization.PermissionClaimType, ApplicationAuthorization.DeleteAttachments));
});

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.ForwardLimit = 1;
});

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

app.UseSerilogRequestLogging();
app.UseMiddleware<ExceptionHandlingMiddleware>();

app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("X-Frame-Options", "DENY");
    context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");
    context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.Append("Content-Security-Policy", "default-src 'self'; frame-ancestors 'none';");
    await next();
});

app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHttpsRedirection();
}

app.UseCors("AllowFrontend");
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "SafeLine API is running securely." }));

app.MapRegisterEndpoint();
app.MapLoginEndpoint();
app.MapChangePasswordEndpoint();

app.MapCreateCaseEndpoint();
app.MapGetMyCasesEndpoint();
app.MapGetCaseEndpoint();
app.MapListCasesEndpoint();
app.MapChangeStatusEndpoint();
app.MapChangePriorityEndpoint();
app.MapAssignCaseEndpoint();
app.MapDeleteCaseEndpoint();
app.MapGetStatusHistoryEndpoint();
app.MapAttachmentEndpoints();
app.MapGetMessagesEndpoint();
app.MapCreateMessageEndpoint();
app.MapGetMeEndpoint();
app.MapSearchHrUsersEndpoint();
app.MapUserClaimsAdminEndpoints();

app.MapHub<ChatHub>("/hub/chat");

app.Run();

// Provedor de Id customizado para o SignalR encontrar usuários via JWT
public class CustomUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        return connection.User?.GetUserId();
    }
}
