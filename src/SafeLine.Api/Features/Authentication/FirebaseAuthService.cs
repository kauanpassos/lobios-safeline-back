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
                  ?? throw new InvalidOperationException("Firebase ApiKey não configurada.");
    }

    public async Task<AuthResponse> RegisterAsync(RegisterRequest request)
    {
        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signUp?key={_apiKey}";
        var payload = new
        {
            email = request.Email,
            password = request.Password,
            returnSecureToken = true
        };

        return await SendAuthRequestAsync(url, payload);
    }

    public async Task<AuthResponse> LoginAsync(LoginRequest request)
    {
        var url = $"https://identitytoolkit.googleapis.com/v1/accounts:signInWithPassword?key={_apiKey}";
        var payload = new
        {
            email = request.Email,
            password = request.Password,
            returnSecureToken = true
        };

        return await SendAuthRequestAsync(url, payload);
    }

    private async Task<AuthResponse> SendAuthRequestAsync(string url, object payload)
    {
        var jsonContent = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        var response = await _httpClient.PostAsync(url, jsonContent);
        var responseBody = await response.Content.ReadAsStringAsync();

        if (!response.IsSuccessStatusCode)
        {
            try
            {
                var errorObj = JsonSerializer.Deserialize<FirebaseErrorResponse>(responseBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                var rawMessage = errorObj?.error?.message ?? string.Empty;

                var translatedMessage = rawMessage switch
                {
                    "EMAIL_EXISTS" => "Este e-mail já está cadastrado.",
                    "INVALID_PASSWORD" or "EMAIL_NOT_FOUND" or "INVALID_LOGIN_CREDENTIALS" => "E-mail ou senha incorretos.",
                    "WEAK_PASSWORD : Password should be at least 6 characters" => "A senha deve ter pelo menos 6 caracteres.",
                    _ => "Falha na autenticação. Verifique os dados inseridos."
                };

                throw new InvalidOperationException(translatedMessage);
            }
            catch (JsonException)
            {
                throw new InvalidOperationException("Erro de comunicação com o provedor de identidade.");
            }
        }

        var fbResult = JsonSerializer.Deserialize<FirebaseAuthResponse>(responseBody, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

        if (fbResult is null)
        {
            throw new InvalidOperationException("Resposta inválida do serviço de autenticação.");
        }

        return new AuthResponse(
            Token: fbResult.idToken,
            RefreshToken: fbResult.refreshToken,
            ExpiresIn: fbResult.expiresIn,
            LocalId: fbResult.localId,
            Email: fbResult.email
        );
    }
}
