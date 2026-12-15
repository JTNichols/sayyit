namespace Sayyit.Contracts.Features.Posts;

public enum VoteDirection : short
{
    Dislike = -1,
    Like = 1
}

public sealed class VoteRequest
{
    public VoteDirection Direction { get; set; }
}

public sealed class VoteState
{
    public VoteDirection? Direction { get; set; }
    public bool IsOwnPost { get; set; }
    public int LikeCount { get; set; }
    public int DislikeCount { get; set; }
    public decimal LeftRightScore { get; set; }
}
