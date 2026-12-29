namespace Sayyit.Contracts.Features.Posts;

public sealed class ReplyPage
{
    public IReadOnlyList<PostSummary> Replies { get; set; } = [];

    public string? NextCreatedUtcTicks { get; set; }

    public string? NextPostId { get; set; }
}
