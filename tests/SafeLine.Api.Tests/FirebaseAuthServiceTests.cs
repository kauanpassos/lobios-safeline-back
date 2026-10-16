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

    private sealed class StubHttpMessageHandler(IEnumerable<string> responseBodies) : HttpMessageHandler
    {
        private readonly Queue<string> _responseBodies = new(responseBodies);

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
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_responseBodies.Dequeue(), Encoding.UTF8, "application/json")
            };
        }
    }
}
