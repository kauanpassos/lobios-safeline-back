using SafeLine.Api.Features.Authentication;

namespace SafeLine.Api.Features.Authentication.Register;

public static class RegisterEndpoint
{
    public static void MapRegisterEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/register", async (RegisterRequest request, FirebaseAuthService authService) =>
        {
            try
            {
                var result = await authService.RegisterAsync(request);
                return Results.Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return Results.BadRequest(new { message = ex.Message });
            }
        });
    }
}
