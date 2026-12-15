namespace Sayyit.API.Features.Posts.Votes;

public sealed class VoteRateLimitOptions
{
    public int PermitLimit { get; set; } = 30;
    public int WindowSeconds { get; set; } = 60;
}
