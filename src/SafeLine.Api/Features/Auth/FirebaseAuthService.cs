using System.Text;
using System.Text.Json;

namespace SafeLine.Api.Features.Authentication;

public class FirebaseAuthService
{
    private readonly HttpClient _httpClient;
    private readonly string _apiKey;

    public FirebaseAuthService(HttpClient httpClient, IConfiguration configuration)
    {
        _httpClient = httpClient;
        _apiKey = configuration["Firebase:ApiKey"]
                  ?? string.Empty;
    }
    public async Task<AuthResponse> RegisterAsync(RegisterRequest request, CancellationToken cancellationToken = default)
    {
        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signUp?key={_apiKey}";
        var payload = new
        {
            email = request.Email,
            password = request.Password,
            returnSecureToken = true
        };

        return await SendAuthRequestAsync(url, payload, cancellationToken);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={_apiKey}";
        var payload = new
        {
            email = request.Email,
            password = request.Password,
            returnSecureToken = true
        };

        return await SendAuthRequestAsync(url, payload, cancellationToken);
    }

    public async Task ChangePasswordAsync(string email, string currentPassword, string newPassword, CancellationToken cancellationToken = default)
    {
        var auth = await LoginAsync(new LoginRequest(email, currentPassword), cancellationToken);
        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:update?key={_apiKey}";
        var payload = new
        {
            idToken = auth.Token,
            password = newPassword,
            returnSecureToken = false
        };

        await SendAuthRequestAsync(url, payload, cancellationToken);
    }

    private async Task<AuthResponse> SendAuthRequestAsync(string url, object payload, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_apiKey))
        {
            throw new FirebaseAuthenticationException(
                "FIREBASE_API_KEY_NOT_CONFIGURED",
                0,
                "O serviço de autenticação está temporariamente indisponível.");
        }

        var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(url, jsonContent, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            try
            {
                var errorObj = JsonSerializer.Deserialize<FirebaseErrorResponse>(responseBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var rawMessage = errorObj?.error?.message ?? string.Empty;

                var userMessage = rawMessage switch
                {
                    "EMAIL_EXISTS" => "Este e-mail já está cadastrado.",
                    "INVALID_PASSWORD" or "EMAIL_NOT_FOUND" or "INVALID_LOGIN_CREDENTIALS" => "E-mail ou senha incorretos.",
                    "USER_DISABLED" => "Esta conta está desabilitada.",
                    "WEAK_PASSWORD : Password should be at least 6 characters" => "A senha deve ter pelo menos 6 caracteres.",
                    "INVALID_API_KEY" or "API_KEY_INVALID" or "MISSING_API_KEY" or "OPERATION_NOT_ALLOWED" =>
                        "O serviço de autenticação está temporariamente indisponível.",
                    _ => "Falha na autenticação. Verifique os dados inseridos."
                };

                throw new FirebaseAuthenticationException(
                    string.IsNullOrWhiteSpace(rawMessage) ? "UNKNOWN_FIREBASE_AUTH_ERROR" : rawMessage,
                    (int)response.StatusCode,
                    userMessage);
            }
            catch (JsonException)
            {
                throw new FirebaseAuthenticationException(
                    "INVALID_FIREBASE_ERROR_RESPONSE",
                    (int)response.StatusCode,
                    "Erro de comunicação com o provedor de identidade.");
            }
        }

        var fbResult = JsonSerializer.Deserialize<FirebaseAuthResponse>(responseBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (fbResult is null)
        {
            throw new InvalidOperationException("Resposta inválida do serviço de autenticação.");
        }

        var emailVerified = await GetEmailVerificationStatusAsync(
            fbResult.idToken,
            fbResult.localId,
            cancellationToken);

        return new AuthResponse(
            Token: fbResult.idToken,
            RefreshToken: fbResult.refreshToken,
            ExpiresIn: fbResult.expiresIn,
            LocalId: fbResult.localId,
            Email: fbResult.email,
            EmailVerified: emailVerified
        );
    }

    private async Task<bool> GetEmailVerificationStatusAsync(
        string idToken,
        string expectedLocalId,
        CancellationToken cancellationToken)
    {
        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:lookup?key={_apiKey}";
        var jsonContent = new StringContent(
            JsonSerializer.Serialize(new { idToken }),
            Encoding.UTF8,
            "application/json");
        using var response = await _httpClient.PostAsync(url, jsonContent, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException("Não foi possível verificar o estado do e-mail no Firebase.");
        }

        var lookup = JsonSerializer.Deserialize<FirebaseAccountLookupResponse>(
            responseBody,
            new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
        var account = lookup?.users?.SingleOrDefault(user =>
            string.Equals(user.localId, expectedLocalId, StringComparison.Ordinal));
        if (account is null)
        {
            throw new InvalidOperationException("O Firebase não retornou a conta autenticada.");
        }

        return account.emailVerified;
    }
}
