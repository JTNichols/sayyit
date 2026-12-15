namespace Sayyit.API.Features.Posts.Votes;

public sealed class PostVote
{
    public long PostId { get; set; }
    public Guid UserId { get; set; }
    public short Direction { get; set; }
    public decimal Evidence { get; set; }
    public decimal Response { get; set; }
    public DateTime CreatedUtc { get; set; }
    public DateTime UpdatedUtc { get; set; }
}

public sealed class PostVoteAudit
{
    public long PostVoteAuditId { get; set; }
    public long PostId { get; set; }
    public Guid UserId { get; set; }
    public Guid AuthorUserId { get; set; }
    public short? OldDirection { get; set; }
    public short? NewDirection { get; set; }
    public decimal? OldEvidence { get; set; }
    public decimal? NewEvidence { get; set; }
    public decimal? OldResponse { get; set; }
    public decimal? NewResponse { get; set; }
    public short PostSideBefore { get; set; }
    public decimal PostScoreBefore { get; set; }
    public decimal VoterScoreBefore { get; set; }
    public decimal PostScoreAfter { get; set; }
    public decimal VoterScoreAfter { get; set; }
    public decimal AuthorScoreAfter { get; set; }
    public double PostSensitivityK { get; set; }
    public double ConfidenceLambda { get; set; }
    public double VoteInfluenceOnUser { get; set; }
    public double VoteConfidenceWeight { get; set; }
    public double InitialPostLean { get; set; }
    public double NeutralVoterConfidence { get; set; }
    public DateTime OccurredUtc { get; set; }
}
