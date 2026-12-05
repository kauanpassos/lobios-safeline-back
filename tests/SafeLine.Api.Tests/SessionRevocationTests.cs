using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using SafeLine.Api.Domain.Entities;
using SafeLine.Api.Features.Auth.Login;
using SafeLine.Api.Features.Authentication;
using SafeLine.Api.Features.Users.Claims;
using SafeLine.Api.Features.Users.GetMe;
using SafeLine.Api.Infrastructure.Interfaces;
using SafeLine.Api.Infrastructure.Security;
using SafeLine.Api.Middlewares;

namespace SafeLine.Api.Tests;

public sealed class SessionRevocationTests
{
    private const string JwtSecret = "SafeLineTestJwtSecretWithMoreThan32Characters!";
    private const string JwtIssuer = "SafeLineTests";
    private const string JwtAudience = "SafeLineTests";

    [Fact]
    public async Task CurrentTokenIsAcceptedAndCanRefresh()
    {
        var user = CreateUser("user-1", "user@example.test", authorizationVersion: 4);
        var repository = new InMemoryUserRepository(user);
        await using var app = await CreateApp(repository);
        using var client = app.GetTestClient();
        var token = GenerateToken(user);

        using var protectedResponse = await SendAuthorizedAsync(client, HttpMethod.Get, "/protected", token);
        using var refreshResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Post,
            "/api/v1/users/me/refresh",
            token);

        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, refreshResponse.StatusCode);
        using var refreshBody = JsonDocument.Parse(await refreshResponse.Content.ReadAsStringAsync());
        var refreshedToken = refreshBody.RootElement.GetProperty("token").GetString();
        Assert.NotNull(refreshedToken);
        Assert.Equal("4", ReadClaim(refreshedToken, ApplicationAuthorization.AuthorizationVersionClaimType));
    }

    [Fact]
    public async Task OldTokenIsRejectedFromProtectedAndRefreshRoutes()
    {
        var repository = new InMemoryUserRepository(
            CreateUser("user-1", "user@example.test", authorizationVersion: 5));
        await using var app = await CreateApp(repository);
        using var client = app.GetTestClient();
        var oldToken = GenerateToken(CreateUser("user-1", "user@example.test", authorizationVersion: 4));

        using var protectedResponse = await SendAuthorizedAsync(client, HttpMethod.Get, "/protected", oldToken);
        using var refreshResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Post,
            "/api/v1/users/me/refresh",
            oldToken);

        Assert.Equal(HttpStatusCode.Unauthorized, protectedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, refreshResponse.StatusCode);
    }

    [Fact]
    public async Task FirestoreFailureDoesNotAuthorizeProtectedOrRefreshRequest()
    {
        var repository = new InMemoryUserRepository(
            CreateUser("user-1", "user@example.test", authorizationVersion: 1))
        {
            ThrowOnRead = true
        };
        await using var app = await CreateApp(repository);
        using var client = app.GetTestClient();
        var token = GenerateToken(CreateUser("user-1", "user@example.test", authorizationVersion: 1));

        using var response = await SendAuthorizedAsync(client, HttpMethod.Get, "/protected", token);
        using var refreshResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Post,
            "/api/v1/users/me/refresh",
            token);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(HttpStatusCode.OK, refreshResponse.StatusCode);
        Assert.Equal(0, repository.ProtectedEndpointExecutions);
    }

    [Fact]
    public async Task AdminRevocationChangesOnlyTargetVersionAndAuditsActor()
    {
        var administrator = CreateUser(
            "admin-1",
            ApplicationAuthorization.DesignatedAdminEmail,
            [ApplicationAuthorization.Admin],
            authorizationVersion: 1,
            emailVerified: true);
        var target = CreateUser("target-1", "target@example.test", authorizationVersion: 2);
        var otherUser = CreateUser("other-1", "other@example.test", authorizationVersion: 8);
        var repository = new InMemoryUserRepository(administrator, target, otherUser);
        await using var app = await CreateApp(repository);
        using var client = app.GetTestClient();
        var manager = app.Services.GetRequiredService<SignalRConnectionManager>();
        var oldTargetToken = GenerateToken(target);
        var otherUserToken = GenerateToken(otherUser);
        manager.AddConnection(target.Id, "target-connection");
        manager.AddToGroup("target-connection", "case-1");

        using var revokeResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/claims/users/{target.Id}/sessions/revoke",
            GenerateToken(administrator));

        Assert.Equal(HttpStatusCode.NoContent, revokeResponse.StatusCode);
        Assert.Equal(3, repository.Users[target.Id].AuthorizationVersion);
        Assert.Equal([ApplicationAuthorization.Collaborator], repository.Users[target.Id].Roles);
        Assert.Empty(repository.Users[target.Id].Permissions);
        Assert.Equal(8, repository.Users[otherUser.Id].AuthorizationVersion);
        Assert.Empty(manager.GetConnections(target.Id));
        Assert.Empty(manager.GetUserGroupMemberships(target.Id));

        var audit = Assert.Single(repository.AuditEntries);
        Assert.Equal(administrator.Id, audit.ActorUserId);
        Assert.Equal(target.Id, audit.AffectedUserId);
        Assert.Equal("REVOKE_SESSIONS", audit.Operation);
        Assert.Equal("SESSION", audit.AssignmentType);
        Assert.Equal("ALL", audit.AssignmentValue);

        using var oldTargetResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Get,
            "/protected",
            oldTargetToken);
        using var otherUserResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Get,
            "/protected",
            otherUserToken);

        Assert.Equal(HttpStatusCode.Unauthorized, oldTargetResponse.StatusCode);
        Assert.Equal(HttpStatusCode.OK, otherUserResponse.StatusCode);
    }

    [Fact]
    public async Task UserCanReauthenticateAfterAdminRevokesSessions()
    {
        var administrator = CreateUser(
            "admin-1",
            ApplicationAuthorization.DesignatedAdminEmail,
            [ApplicationAuthorization.Admin],
            authorizationVersion: 1,
            emailVerified: true);
        var target = CreateUser("target-1", "target@example.test", authorizationVersion: 5);
        var repository = new InMemoryUserRepository(administrator, target);
        await using var app = await CreateApp(repository);
        using var client = app.GetTestClient();

        using var revokeResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/claims/users/{target.Id}/sessions/revoke",
            GenerateToken(administrator));
        Assert.Equal(HttpStatusCode.NoContent, revokeResponse.StatusCode);
        Assert.Equal(6, repository.Users[target.Id].AuthorizationVersion);

        using var loginResponse = await client.PostAsJsonAsync(
            "/api/auth/login",
            new LoginRequest("target@example.test", "valid-password"));
        Assert.Equal(HttpStatusCode.OK, loginResponse.StatusCode);

        using var loginBody = JsonDocument.Parse(await loginResponse.Content.ReadAsStringAsync());
        var newToken = loginBody.RootElement.GetProperty("token").GetString();
        Assert.NotNull(newToken);
        Assert.Equal("6", ReadClaim(newToken, ApplicationAuthorization.AuthorizationVersionClaimType));

        using var protectedResponse = await SendAuthorizedAsync(
            client,
            HttpMethod.Get,
            "/protected",
            newToken);
        Assert.Equal(HttpStatusCode.OK, protectedResponse.StatusCode);
    }

    [Fact]
    public async Task AdministratorCannotRevokeTheirOwnSessions()
    {
        var administrator = CreateUser(
            "admin-1",
            ApplicationAuthorization.DesignatedAdminEmail,
            [ApplicationAuthorization.Admin],
            authorizationVersion: 1,
            emailVerified: true);
        var repository = new InMemoryUserRepository(administrator);
        await using var app = await CreateApp(repository);
        using var client = app.GetTestClient();

        using var response = await SendAuthorizedAsync(
            client,
            HttpMethod.Post,
            $"/api/v1/admin/claims/users/{administrator.Id}/sessions/revoke",
            GenerateToken(administrator));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(1, repository.Users[administrator.Id].AuthorizationVersion);
        Assert.Empty(repository.AuditEntries);
    }

    private static async Task<WebApplication> CreateApp(InMemoryUserRepository repository)
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["JwtSettings:Secret"] = JwtSecret,
            ["JwtSettings:Issuer"] = JwtIssuer,
            ["JwtSettings:Audience"] = JwtAudience,
            ["JwtSettings:ExpirationInMinutes"] = "30",
            ["Firebase:ApiKey"] = "test-api-key"
        });

        builder.Services.AddSingleton(repository);
        builder.Services.AddSingleton<IUserRepository>(
            serviceProvider => serviceProvider.GetRequiredService<InMemoryUserRepository>());
        builder.Services.AddScoped<AuthorizationVersionValidator>();
        builder.Services.AddScoped<ITokenService, TokenService>();
        builder.Services.AddSingleton<FirebaseAuthService>(sp => new FirebaseAuthService(
            new HttpClient(new StubFirebaseHandler()),
            sp.GetRequiredService<IConfiguration>()));
        builder.Services.AddSingleton<SignalRConnectionManager>();
        builder.Services.AddSignalR();
        builder.Services.AddRateLimiter(options =>
            options.AddPolicy("StrictPublicPolicy", _ =>
                RateLimitPartition.GetFixedWindowLimiter(
                    "session-revocation-tests",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = 100,
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    })));
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(JwtSecret)),
                    ValidateIssuer = true,
                    ValidIssuer = JwtIssuer,
                    ValidateAudience = true,
                    ValidAudience = JwtAudience,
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
                        var validator = context.HttpContext.RequestServices
                            .GetRequiredService<AuthorizationVersionValidator>();
                        var user = await validator.GetCurrentUserAsync(
                            principal?.FindFirstValue(ClaimTypes.NameIdentifier) ??
                            principal?.FindFirstValue("sub"),
                            principal?.FindFirstValue(ApplicationAuthorization.AuthorizationVersionClaimType),
                            context.HttpContext.RequestAborted);
                        if (user is null)
                        {
                            context.Fail("A sessão foi revogada.");
                        }
                    }
                };
            });
        builder.Services.AddAuthorization(options =>
        {
            options.AddPolicy("AdminOnly", policy =>
                policy.RequireRole(ApplicationAuthorization.Admin));
            options.AddPolicy("ClaimsAdministration", policy =>
                policy.RequireRole(ApplicationAuthorization.Admin, ApplicationAuthorization.HrAdmin));
        });

        var app = builder.Build();
        app.UseMiddleware<ExceptionHandlingMiddleware>();
        app.UseRateLimiter();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapGet("/protected", (InMemoryUserRepository repo) =>
        {
            repo.ProtectedEndpointExecutions++;
            return Results.Ok();
        }).RequireAuthorization();
        app.MapGetMeEndpoint();
        app.MapLoginEndpoint();
        app.MapUserClaimsAdminEndpoints();
        await app.StartAsync();
        return app;
    }

    private static User CreateUser(
        string id,
        string email,
        IEnumerable<string>? roles = null,
        long authorizationVersion = 1,
        bool emailVerified = false) =>
        new()
        {
            Id = id,
            Email = email,
            EmailVerified = emailVerified,
            Roles = (roles ?? [ApplicationAuthorization.Collaborator]).ToList(),
            Permissions = [],
            AuthorizationVersion = authorizationVersion
        };

    private static string GenerateToken(User user) =>
        new TokenService(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JwtSettings:Secret"] = JwtSecret,
                ["JwtSettings:Issuer"] = JwtIssuer,
                ["JwtSettings:Audience"] = JwtAudience,
                ["JwtSettings:ExpirationInMinutes"] = "30"
            })
            .Build()).GenerateToken(user);

    private static async Task<HttpResponseMessage> SendAuthorizedAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string token)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await client.SendAsync(request);
    }

    private static string? ReadClaim(string token, string claimType) =>
        new JwtSecurityTokenHandler()
            .ReadJwtToken(token)
            .Claims
            .FirstOrDefault(claim => claim.Type == claimType)
            ?.Value;

    private sealed class StubFirebaseHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var responseBody = request.RequestUri?.AbsolutePath.EndsWith(
                "accounts:lookup",
                StringComparison.Ordinal) == true
                ? """
                  {
                    "users": [
                      {
                        "localId": "target-1",
                        "email": "target@example.test",
                        "emailVerified": false
                      }
                    ]
                  }
                  """
                : """
                  {
                    "idToken": "firebase-token",
                    "email": "target@example.test",
                    "refreshToken": "firebase-refresh-token",
                    "expiresIn": "3600",
                    "localId": "target-1"
                  }
                  """;

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(responseBody, Encoding.UTF8, "application/json")
            });
        }
    }

    private sealed class InMemoryUserRepository(params User[] users) : IUserRepository
    {
        public Dictionary<string, User> Users { get; } =
            users.ToDictionary(user => user.Id, StringComparer.Ordinal);
        public List<UserAuthorizationAuditEntry> AuditEntries { get; } = [];
        public int ProtectedEndpointExecutions { get; set; }
        public bool ThrowOnRead { get; set; }

        public Task<User?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
        {
            if (ThrowOnRead)
            {
                throw new IOException("Test Firestore read failure.");
            }

            Users.TryGetValue(id, out var user);
            return Task.FromResult(user);
        }

        public Task<IReadOnlyList<User>> SearchHrUsersAsync(
            string search,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<User>>([]);

        public Task<IReadOnlyList<User>> GetByIdsAsync(
            IEnumerable<string> ids,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<User>>(
                ids.Where(Users.ContainsKey).Select(id => Users[id]).ToArray());

        public Task<(IReadOnlyList<User> Users, int TotalCount)> GetUsersPageAsync(
            string? search,
            int page,
            int pageSize,
            bool includeAdministrativeTargets,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<(IReadOnlyList<User>, int)>(([], 0));

        public Task<IReadOnlyList<UserAuthorizationAuditEntry>> GetAuthorizationAuditPageAsync(
            string? affectedUserId,
            int page,
            int pageSize,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<UserAuthorizationAuditEntry>>(
                AuditEntries.Where(entry =>
                        string.IsNullOrEmpty(affectedUserId) ||
                        entry.AffectedUserId == affectedUserId)
                    .OrderByDescending(entry => entry.OccurredAt)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .ToArray());

        public Task<User?> ChangeAuthorizationAsync(
            string userId,
            long expectedVersion,
            string assignmentType,
            string assignmentValue,
            bool grant,
            string actorUserId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<User?>(null);

        public Task<bool> RevokeSessionsAsync(
            string userId,
            string actorUserId,
            CancellationToken cancellationToken = default)
        {
            if (!Users.TryGetValue(userId, out var user))
            {
                return Task.FromResult(false);
            }

            user.AuthorizationVersion = checked(user.AuthorizationVersion + 1);
            AuditEntries.Add(new UserAuthorizationAuditEntry
            {
                ActorUserId = actorUserId,
                AffectedUserId = userId,
                Operation = "REVOKE_SESSIONS",
                AssignmentType = "SESSION",
                AssignmentValue = "ALL",
                OccurredAt = DateTime.UtcNow
            });
            return Task.FromResult(true);
        }

        public Task UpdateEmailAsync(
            string userId,
            string email,
            CancellationToken cancellationToken = default)
        {
            Users[userId].Email = email;
            return Task.CompletedTask;
        }

        public Task UpsertAsync(User user, CancellationToken cancellationToken = default)
        {
            Users[user.Id] = user;
            return Task.CompletedTask;
        }
    }
}
