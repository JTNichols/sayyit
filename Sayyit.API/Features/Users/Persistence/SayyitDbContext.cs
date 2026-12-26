using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Posts.Persistence;
using Sayyit.API.Features.Posts.Votes;
using Sayyit.API.Features.Users.Persistence;
using Sayyit.Contracts.Features.Posts;
using Sayyit.API.Features.Confidence;

namespace Sayyit.API.Services;

public sealed class SayyitDbContext(DbContextOptions<SayyitDbContext> options) : DbContext(options)
{
    public DbSet<SayyitUser> Users => Set<SayyitUser>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostVote> Votes => Set<PostVote>();
    public DbSet<PostVoteAudit> Audit => Set<PostVoteAudit>();
    public DbSet<UserActivityDay> UserActivityDays => Set<UserActivityDay>();
    public DbSet<ConfidenceSnapshot> ConfidenceSnapshots => Set<ConfidenceSnapshot>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfiguration(new PostConfiguration());
        modelBuilder.ApplyConfiguration(new VoteConfiguration());
        modelBuilder.ApplyConfiguration(new VoteAuditConfiguration());
        modelBuilder.Entity<SayyitUser>(entity =>
        {
            entity.ToTable("Users", "auth");
            entity.HasKey(user => user.UserId);

            entity.Property(user => user.UserId)
                .ValueGeneratedOnAdd();

            entity.Property(user => user.EntraObjectId)
                .IsRequired();

            entity.Property(user => user.TenantId)
                .IsRequired();

            entity.Property(user => user.UserName)
                .HasMaxLength(50);

            entity.Property(user => user.DisplayName)
                .HasMaxLength(100)
                .IsRequired();

            entity.Property(user => user.Email)
                .HasMaxLength(320);

            entity.Property(user => user.LeftRightScore)
                .HasPrecision(5, 4)
                .HasDefaultValue(0m);

            entity.Property(user => user.VoteEvidenceSum).HasPrecision(19, 8).HasDefaultValue(0m);
            entity.Property(user => user.VoteCount).HasDefaultValue(0);

            entity.Property(user => user.UpdatedUtc)
                .HasPrecision(3)
                .IsRequired();

            entity.Property(user => user.LastSeenUtc)
                .HasPrecision(3);

            entity.Property(user => user.Confidence)
                .HasPrecision(5, 4)
                .HasDefaultValue(0m);

            entity.Property(user => user.BanResetUtc).HasPrecision(7);
            entity.Property(user => user.ConfidenceUpdatedUtc).HasPrecision(7);

            entity.Property(user => user.IsActive).HasDefaultValue(true);
            entity.Property(user => user.IsDeleted).HasDefaultValue(false);

            entity.HasIndex(user => new { user.TenantId, user.EntraObjectId })
                .IsUnique();

            entity.HasIndex(user => user.UserName)
                .IsUnique();
        });

        modelBuilder.Entity<UserActivityDay>(entity =>
        {
            entity.ToTable("UserActivityDays", "auth");
            entity.HasKey(day => new { day.UserId, day.ActivityDateUtc });
            entity.Property(day => day.ActivityDateUtc).HasColumnType("date");
        });

        modelBuilder.Entity<ConfidenceSnapshot>(entity =>
        {
            entity.ToTable("ConfidenceSnapshots", "auth");
            entity.HasKey(snapshot => new { snapshot.SnapshotDateUtc, snapshot.UserId });
            entity.Property(snapshot => snapshot.SnapshotDateUtc).HasColumnType("date");
            entity.Property(snapshot => snapshot.Confidence).HasPrecision(5, 4);
            entity.Property(snapshot => snapshot.EMail).HasPrecision(5, 4);
            entity.Property(snapshot => snapshot.Phone).HasPrecision(5, 4);
            entity.Property(snapshot => snapshot.A).HasPrecision(5, 4);
            entity.Property(snapshot => snapshot.P).HasPrecision(5, 4);
            entity.Property(snapshot => snapshot.R).HasPrecision(5, 4);
        });
    }
}
