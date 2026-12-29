namespace Sayyit.Contracts.Features.Posts;

public sealed class ReplyResponse
{
    public Post Reply { get; set; } = new();

    public decimal UpdatedParentScore { get; set; }
}
