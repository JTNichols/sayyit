using Sayyit.Contracts.Features.Posts;

namespace Sayyit.Contracts.Features.Feed;

public sealed class FeedPage
{
    public List<Post> Posts { get; set; } = [];

    public string? NextCreatedUtcTicks { get; set; }

    public string? NextPostId { get; set; }
}
