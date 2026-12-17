using IncidentAgent.Catalog.Api.Domain;
using IncidentAgent.Catalog.Api.Persistence;
using Microsoft.EntityFrameworkCore;

namespace IncidentAgent.Catalog.Api.Endpoints;

public record CategoryDto(Guid Id, string Name, string? Description);

public record ServiceDto(Guid Id, string Name, string? Description, string? OwnerTeam);

public record SlaPolicyDto(Guid Id, string Name, Priority Priority, int ResponseTimeMinutes, int ResolutionTimeMinutes, bool IsActive);

public static class CatalogEndpoints
{
    public static IEndpointRouteBuilder MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        var categories = app.MapGroup("/api/categories").WithTags("Categories");

        categories.MapGet("/", async (CatalogDbContext db, CancellationToken ct) =>
                await db.IncidentCategories.AsNoTracking()
                    .OrderBy(c => c.Name)
                    .Select(c => new CategoryDto(c.Id, c.Name, c.Description))
                    .ToListAsync(ct))
            .WithName("GetCategories");

        categories.MapGet("/{id:guid}", async (Guid id, CatalogDbContext db, CancellationToken ct) =>
                await db.IncidentCategories.AsNoTracking()
                    .Where(c => c.Id == id)
                    .Select(c => new CategoryDto(c.Id, c.Name, c.Description))
                    .FirstOrDefaultAsync(ct) is { } dto
                    ? Results.Ok(dto)
                    : NotFound("Category", id))
            .WithName("GetCategory");

        var services = app.MapGroup("/api/services").WithTags("Application Services");

        services.MapGet("/", async (CatalogDbContext db, CancellationToken ct) =>
                await db.ApplicationServices.AsNoTracking()
                    .OrderBy(s => s.Name)
                    .Select(s => new ServiceDto(s.Id, s.Name, s.Description, s.OwnerTeam))
                    .ToListAsync(ct))
            .WithName("GetServices");

        services.MapGet("/{id:guid}", async (Guid id, CatalogDbContext db, CancellationToken ct) =>
                await db.ApplicationServices.AsNoTracking()
                    .Where(s => s.Id == id)
                    .Select(s => new ServiceDto(s.Id, s.Name, s.Description, s.OwnerTeam))
                    .FirstOrDefaultAsync(ct) is { } dto
                    ? Results.Ok(dto)
                    : NotFound("Service", id))
            .WithName("GetService");

        app.MapGet("/api/sla-policies", async (CatalogDbContext db, CancellationToken ct) =>
                await db.SlaPolicies.AsNoTracking()
                    .OrderBy(p => p.Priority)
                    .Select(p => new SlaPolicyDto(p.Id, p.Name, p.Priority, p.ResponseTimeMinutes, p.ResolutionTimeMinutes, p.IsActive))
                    .ToListAsync(ct))
            .WithTags("SLA Policies").WithName("GetSlaPolicies");

        return app;
    }

    private static IResult NotFound(string what, Guid id) =>
        Results.Problem(statusCode: StatusCodes.Status404NotFound, title: "Not Found", detail: $"{what} {id} was not found.");
}
