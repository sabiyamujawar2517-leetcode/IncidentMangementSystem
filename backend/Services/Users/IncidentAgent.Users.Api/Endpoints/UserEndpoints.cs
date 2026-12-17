using IncidentAgent.Users.Api.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace IncidentAgent.Users.Api.Endpoints;

public record UserDto(Guid Id, string Email, string DisplayName, bool IsActive);

public static class UserEndpoints
{
    private const int MaxIdsPerRequest = 200;

    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/users").WithTags("Users");

        // GET /api/users              -> every user, ordered by email
        // GET /api/users?ids=a&ids=b  -> only those users (unknown ids are left out). Used by the Incidents service.
        group.MapGet("/", async ([FromQuery] Guid[]? ids, UsersDbContext db, CancellationToken ct) =>
            {
                if (ids is { Length: > MaxIdsPerRequest })
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["ids"] = [$"At most {MaxIdsPerRequest} ids can be requested at once."]
                    });

                var query = db.Users.AsNoTracking();
                if (ids is { Length: > 0 }) query = query.Where(u => ids.Contains(u.Id));

                return Results.Ok(await query
                    .OrderBy(u => u.Email)
                    .Select(u => new UserDto(u.Id, u.Email, u.DisplayName, u.IsActive))
                    .ToListAsync(ct));
            })
            .WithName("GetUsers");

        group.MapGet("/{id:guid}", async (Guid id, UsersDbContext db, CancellationToken ct) =>
                await db.Users.AsNoTracking()
                    .Where(u => u.Id == id)
                    .Select(u => new UserDto(u.Id, u.Email, u.DisplayName, u.IsActive))
                    .FirstOrDefaultAsync(ct) is { } dto
                    ? Results.Ok(dto)
                    : Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not Found", detail: $"User {id} was not found."))
            .WithName("GetUser");

        return app;
    }
}
