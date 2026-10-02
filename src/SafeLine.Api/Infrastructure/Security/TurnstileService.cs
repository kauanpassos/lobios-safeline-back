using System.Text.Json.Serialization;

namespace SafeLine.Api.Infrastructure.Security;

public interface ITurnstileService
{
    Task<bool> VerifyTokenAsync(string token, CancellationToken cancellationToken);
}

public class TurnstileService : ITurnstileService
{
    private readonly HttpClient _httpClient;
    private readonly IConfiguration _configuration;
    private readonly IHostEnvironment _environment;

    public TurnstileService(HttpClient httpClient, IConfiguration configuration, IHostEnvironment environment)
    {
        _httpClient = httpClient;
        _configuration = configuration;
        _environment = environment;
    }

    public async Task<bool> VerifyTokenAsync(string token, CancellationToken cancellationToken)
    {
        if (_environment.IsDevelopment()
            && _configuration.GetValue<bool>("Turnstile:BypassVerificationInDevelopment"))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        var secretKey = _configuration["Turnstile:SecretKey"];
        if (string.IsNullOrEmpty(secretKey))
        {
            return false;
        }

        var content = new FormUrlEncodedContent(new[]
        {
            new KeyValuePair<string, string>("secret", secretKey),
            new KeyValuePair<string, string>("response", token)
        });

        var response = await _httpClient.PostAsync("https://challenges.cloudflare.com/turnstile/v0/siteverify", content, cancellationToken);

        if (!response.IsSuccessStatusCode) return false;

        var result = await response.Content.ReadFromJsonAsync<TurnstileResponse>(cancellationToken: cancellationToken);
        return result?.Success ?? false;
    }

    private class TurnstileResponse
    {
        [JsonPropertyName("success")]
        public bool Success { get; set; }
    }
}