using Microsoft.EntityFrameworkCore;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Posts.Persistence;

public sealed class PostDbContext(DbContextOptions<PostDbContext> options) : DbContext(options)
{
    public DbSet<Post> Posts => Set<Post>();

    public DbSet<PostUserLookup> Users => Set<PostUserLookup>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new PostConfiguration());

        modelBuilder.Entity<PostUserLookup>(entity =>
        {
            entity.ToTable("Users", "auth");
            entity.HasKey(user => user.UserId);

            entity.Property(user => user.UserId)
                .IsRequired();

            entity.Property(user => user.EntraObjectId)
                .IsRequired();

            entity.Property(user => user.TenantId)
                .IsRequired();

            entity.Property(user => user.DisplayName)
                .HasMaxLength(100)
                .IsRequired();

            entity.HasIndex(user => new { user.TenantId, user.EntraObjectId })
                .IsUnique();
        });
    }
}

public sealed class PostUserLookup
{
    public Guid UserId { get; set; }

    public Guid EntraObjectId { get; set; }

    public Guid TenantId { get; set; }

    public string DisplayName { get; set; } = string.Empty;
}
