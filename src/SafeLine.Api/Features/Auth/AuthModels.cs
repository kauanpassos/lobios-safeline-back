namespace SafeLine.Api.Features.Authentication;

public record RegisterRequest(string Email, string Password, string? Name);
public record LoginRequest(string Email, string Password);

public record AuthResponse(
    string Token,
    string RefreshToken,
    string ExpiresIn,
    string LocalId,
    string Email,
    bool EmailVerified
);

internal record FirebaseAuthResponse(
    string idToken,
    string email,
    string refreshToken,
    string expiresIn,
    string localId
);

internal record FirebaseErrorDetail(int code, string message);
internal record FirebaseErrorResponse(FirebaseErrorDetail error);
internal record FirebaseAccountLookupResponse(List<FirebaseAccountLookupUser>? users);
internal record FirebaseAccountLookupUser(string localId, bool emailVerified);
