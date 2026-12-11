using Microsoft.AspNetCore.Mvc;
using Sayyit.API.Features.Feed.Services;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Features.Feed;

[ApiController]
[Route("api/feed")]
public sealed class FeedController : ControllerBase
{
    private readonly DetailService _detailService;

    public FeedController(DetailService detailService)
    {
        _detailService = detailService;
    }

    /// <summary>
    /// Returns the latest 10 posts for a given user feed.
    /// </summary>
    [HttpGet("{userId:guid}")]
    [ProducesResponseType(typeof(IReadOnlyList<Post>), StatusCodes.Status200OK)]
    public ActionResult<IReadOnlyList<Post>> GetFeed(Guid userId)
    {
        _ = userId;

        // TODO: Replace with Sayyit.API.Services.PostService call when implemented.
        // Example: var posts = await _postService.GetFeedPostsAsync(userId, 10, cancellationToken);
        var posts = new List<Post>(capacity: 10);

        return Ok(posts);
    }

    /// <summary>
    /// Returns one post by post identifier.
    /// </summary>
    [HttpGet("detail/{postId:long}")]
    [ProducesResponseType(typeof(Post), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<Post>> GetDetailAsync(long postId, CancellationToken cancellationToken)
    {
        var post = await _detailService.GetPostByIdAsync(postId, cancellationToken);
        if (post is null)
        {
            return NotFound();
        }

        return Ok(post);
    }
}
