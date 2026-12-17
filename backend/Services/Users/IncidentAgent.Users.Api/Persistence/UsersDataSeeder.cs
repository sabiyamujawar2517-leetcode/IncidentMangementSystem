using IncidentAgent.Users.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IncidentAgent.Users.Api.Persistence;

/// <summary>Development-only, idempotent users.</summary>
public static class UsersDataSeeder
{
    // Fixed id so it can be reused in .http files and matches the id the monolith seeded.
    public static readonly Guid AdminUserId = Guid.Parse("a9c4e8b3-1d7f-4a2c-b5e9-3c4d5e6f7a03");

    public static async Task SeedAsync(UsersDbContext db, CancellationToken ct)
    {
        var now = DateTime.UtcNow;

        if (!await db.Users.AnyAsync(ct))
        {
            db.Users.AddRange(
                new User { Email = "alex.reporter@example.com", DisplayName = "Alex Reporter", CreatedAtUtc = now },
                new User { Email = "sam.engineer@example.com", DisplayName = "Sam Engineer", CreatedAtUtc = now },
                new User { Email = "jordan.lead@example.com", DisplayName = "Jordan Lead", CreatedAtUtc = now });
        }

        if (!await db.Users.AnyAsync(u => u.Id == AdminUserId, ct))
            db.Users.Add(new User { Id = AdminUserId, Email = "admin@example.com", DisplayName = "Admin User", CreatedAtUtc = now });

        await db.SaveChangesAsync(ct);
    }
}
