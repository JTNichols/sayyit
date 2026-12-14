using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Sayyit.API.Features.Posts.Votes;

public sealed class VoteConfiguration : IEntityTypeConfiguration<PostVote>
{
    public void Configure(EntityTypeBuilder<PostVote> entity)
    {
        entity.ToTable("PostVotes", "content");
        entity.HasKey(x => new { x.PostId, x.UserId });
        entity.Property(x => x.Evidence).HasPrecision(5, 4);
        entity.Property(x => x.Response).HasPrecision(9, 8);
    }
}

public sealed class VoteAuditConfiguration : IEntityTypeConfiguration<PostVoteAudit>
{
    public void Configure(EntityTypeBuilder<PostVoteAudit> entity)
    {
        entity.ToTable("PostVoteAudit", "content");
        entity.HasKey(x => x.PostVoteAuditId);
        entity.Property(x => x.OldEvidence).HasPrecision(5, 4);
        entity.Property(x => x.NewEvidence).HasPrecision(5, 4);
        entity.Property(x => x.OldResponse).HasPrecision(9, 8);
        entity.Property(x => x.NewResponse).HasPrecision(9, 8);
        entity.Property(x => x.PostScoreBefore).HasPrecision(5, 4);
        entity.Property(x => x.VoterScoreBefore).HasPrecision(5, 4);
        entity.Property(x => x.PostScoreAfter).HasPrecision(5, 4);
        entity.Property(x => x.VoterScoreAfter).HasPrecision(5, 4);
        entity.Property(x => x.AuthorScoreAfter).HasPrecision(5, 4);
    }
}
