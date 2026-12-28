using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Posts.Persistence;

public sealed class PostConfiguration : IEntityTypeConfiguration<Post>
{
    public void Configure(EntityTypeBuilder<Post> entity)
    {
        entity.ToTable("Posts", "content");
        entity.HasKey(post => post.PostId);

        entity.Property(post => post.PostId)
            .ValueGeneratedOnAdd();

        entity.Property(post => post.UserId)
            .IsRequired();

        entity.HasOne<Post>()
            .WithMany()
            .HasForeignKey(post => post.ParentPostId)
            .OnDelete(DeleteBehavior.NoAction);

        entity.Ignore(post => post.AuthorDisplayName);
        entity.Ignore(post => post.LikeCount);
        entity.Ignore(post => post.DislikeCount);
        entity.Ignore(post => post.LeftReply);
        entity.Ignore(post => post.RightReply);
        entity.Ignore(post => post.MiddleReply);

        entity.Property(post => post.Body)
            .IsRequired();

        entity.Property(post => post.LeftRightScore)
            .HasPrecision(5, 4);

        entity.Property(post => post.Side)
            .HasConversion<short>()
            .IsRequired();

        entity.Property(post => post.ReplierSide)
            .HasConversion<short?>();

        entity.Property(post => post.ReplyResponse)
            .HasPrecision(9, 8);

        entity.Property(post => post.CreatedUtc)
            .HasPrecision(7)
            .IsRequired()
            .HasDefaultValueSql("sysutcdatetime()");

        entity.Property(post => post.UpdatedUtc)
            .HasPrecision(7);

        entity.Property(post => post.IsDeleted)
            .IsRequired()
            .HasDefaultValue(false);
    }
}
