using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SafeLine.Api.Infrastructure.Interfaces;

namespace SafeLine.Api.Features.Users.SearchHrUsers;

public static class SearchHrUsersEndpoint
{
    public static void MapSearchHrUsersEndpoint(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/admin/users", [Authorize(Roles = "Admin,HR,HR_MANAGER")] async (
            [FromQuery] string search,
            IUserRepository userRepository,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(search) || search.Trim().Length < 2)
            {
                return Results.BadRequest(new { message = "Digite ao menos 2 caracteres para pesquisar." });
            }

            var users = await userRepository.SearchHrUsersAsync(search, cancellationToken);
            return Results.Ok(users.Select(user => new
            {
                id = user.Id,
                name = string.IsNullOrWhiteSpace(user.Name) ? user.Email : user.Name
            }));
        })
        .WithName("SearchHrUsers")
        .WithTags("Users");
    }
}
