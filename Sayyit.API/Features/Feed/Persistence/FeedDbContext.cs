using Microsoft.EntityFrameworkCore;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Feed.Persistence;

public sealed class FeedDbContext(DbContextOptions<FeedDbContext> options) : DbContext(options)
{
    public DbSet<Post> Posts => Set<Post>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Post>(entity =>
        {
            entity.ToTable("Posts", "Content");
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
    }
}
