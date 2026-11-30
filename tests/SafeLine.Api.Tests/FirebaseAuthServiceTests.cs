using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using SafeLine.Api.Features.Authentication;

namespace SafeLine.Api.Tests;

public class FirebaseAuthServiceTests
{
    [Fact]
    public async Task LoginReadsEmailVerificationFromFirebaseAccountLookup()
    {
        var handler = new StubHttpMessageHandler(
        [
            """
            {
              "idToken": "firebase-token",
              "email": "admin@lobios.com.br",
              "refreshToken": "refresh-token",
              "expiresIn": "3600",
              "localId": "firebase-user-id"
            }
            """,
            """
            {
              "users": [
                {
                  "localId": "firebase-user-id",
                  "email": "admin@lobios.com.br",
                  "emailVerified": true
                }
              ]
            }
            """
        ]);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Firebase:ApiKey"] = "test-api-key"
            })
            .Build();
        var service = new FirebaseAuthService(new HttpClient(handler), configuration);

        var result = await service.LoginAsync(new LoginRequest("admin@lobios.com.br", "password"));

        Assert.True(result.EmailVerified);
        Assert.Equal("firebase-user-id", result.LocalId);
        Assert.Equal(2, handler.RequestUris.Count);
        Assert.EndsWith("/accounts:signInWithPassword?key=test-api-key", handler.RequestUris[0]);
        Assert.EndsWith("/accounts:lookup?key=test-api-key", handler.RequestUris[1]);
        Assert.Contains("\"idToken\":\"firebase-token\"", handler.RequestBodies[1]);
    }

    [Theory]
    [InlineData("INVALID_LOGIN_CREDENTIALS", "E-mail ou senha incorretos.")]
    [InlineData("INVALID_PASSWORD", "E-mail ou senha incorretos.")]
    [InlineData("EMAIL_NOT_FOUND", "E-mail ou senha incorretos.")]
    [InlineData("USER_DISABLED", "Esta conta está desabilitada.")]
    [InlineData("INVALID_API_KEY", "O serviço de autenticação está temporariamente indisponível.")]
    [InlineData("OPERATION_NOT_ALLOWED", "O serviço de autenticação está temporariamente indisponível.")]
    public async Task LoginMapsFirebaseErrorCodesWithoutExposingResponseDetails(
        string firebaseErrorCode,
        string expectedUserMessage)
    {
        var responseBody = $$"""
            {
              "error": {
                "code": 400,
                "message": "{{firebaseErrorCode}}",
                "errors": []
              }
            }
            """;
        var handler = new StubHttpMessageHandler(
            [responseBody],
            HttpStatusCode.BadRequest);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Firebase:ApiKey"] = "test-api-key"
            })
            .Build();
        var service = new FirebaseAuthService(new HttpClient(handler), configuration);

        var exception = await Assert.ThrowsAsync<FirebaseAuthenticationException>(
            () => service.LoginAsync(new LoginRequest("user@example.com", "password")));

        Assert.Equal(400, exception.FirebaseHttpStatus);
        Assert.Equal(firebaseErrorCode, exception.ErrorCode);
        Assert.Equal(expectedUserMessage, exception.Message);
    }

    [Fact]
    public async Task LoginFailsSafelyWhenFirebaseApiKeyIsMissing()
    {
        var handler = new StubHttpMessageHandler([]);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Firebase:ApiKey"] = ""
            })
            .Build();
        var service = new FirebaseAuthService(new HttpClient(handler), configuration);

        var exception = await Assert.ThrowsAsync<FirebaseAuthenticationException>(
            () => service.LoginAsync(new LoginRequest("user@example.com", "password")));

        Assert.Equal("FIREBASE_API_KEY_NOT_CONFIGURED", exception.ErrorCode);
        Assert.Equal(0, exception.FirebaseHttpStatus);
        Assert.Empty(handler.RequestUris);
    }

    private sealed class StubHttpMessageHandler(
        IEnumerable<string> responseBodies,
        HttpStatusCode statusCode = HttpStatusCode.OK) : HttpMessageHandler
    {
        private readonly Queue<string> _responseBodies = new(responseBodies);
        private readonly HttpStatusCode _statusCode = statusCode;

        public List<string> RequestUris { get; } = [];
        public List<string> RequestBodies { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            RequestUris.Add(request.RequestUri?.ToString() ?? string.Empty);
            RequestBodies.Add(request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken));
            return new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_responseBodies.Dequeue(), Encoding.UTF8, "application/json")
            };
        }
    }
}
