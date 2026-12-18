namespace Sayyit.Contracts.Features.Posts;

public sealed class PostSummary
{
    public long PostId { get; set; }

    public long ParentPostId { get; set; }

    public string AuthorDisplayName { get; set; } = string.Empty;

    public string Body { get; set; } = string.Empty;

    public PostSide Side { get; set; }

    public DateTime CreatedUtc { get; set; }
}
