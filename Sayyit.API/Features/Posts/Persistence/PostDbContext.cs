using Microsoft.EntityFrameworkCore;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Posts.Persistence;

public sealed class PostDbContext(DbContextOptions<PostDbContext> options) : DbContext(options)
{
    public DbSet<Post> Posts => Set<Post>();

    public DbSet<PostUserLookup> Users => Set<PostUserLookup>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Post>(entity =>
        {
            entity.ToTable("Posts", "content");
            entity.HasKey(post => post.PostId);

            entity.Property(post => post.PostId)
                .ValueGeneratedOnAdd();

            entity.Property(post => post.UserId)
                .IsRequired();

            entity.Property(post => post.Body)
                .IsRequired();

            entity.Property(post => post.Side)
                .HasConversion<short>()
                .IsRequired();

            entity.Property(post => post.CreatedUtc)
                .HasPrecision(7)
                .IsRequired()
                .HasDefaultValueSql("sysutcdatetime()");

            entity.Property(post => post.UpdatedUtc)
                .HasPrecision(7);

            entity.Property(post => post.IsDeleted)
                .IsRequired()
                .HasDefaultValue(false);
        });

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
}
