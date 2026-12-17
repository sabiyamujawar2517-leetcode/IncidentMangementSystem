using IncidentAgent.Users.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace IncidentAgent.Users.Api.Persistence;

/// <summary>The Users service's own database. No other service reads or writes it.</summary>
public class UsersDbContext(DbContextOptions<UsersDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var user = modelBuilder.Entity<User>();
        user.ToTable("Users");
        user.HasKey(x => x.Id);
        user.Property(x => x.Email).IsRequired().HasMaxLength(256);
        user.Property(x => x.DisplayName).IsRequired().HasMaxLength(200);
        user.HasIndex(x => x.Email).IsUnique();
    }
}
