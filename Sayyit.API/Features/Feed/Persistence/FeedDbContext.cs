using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Posts.Persistence;
using Sayyit.API.Features.Users.Persistence;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Feed.Persistence;

public sealed class FeedDbContext(DbContextOptions<FeedDbContext> options) : DbContext(options)
{
    public DbSet<Post> Posts => Set<Post>();

    public DbSet<SayyitUser> Users => Set<SayyitUser>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new PostConfiguration());

        modelBuilder.Entity<SayyitUser>(entity =>
        {
            entity.ToTable("Users", "auth");
            entity.HasKey(user => user.UserId);
            entity.Property(user => user.DisplayName)
                .HasMaxLength(100)
                .IsRequired();
        });
    }
}
