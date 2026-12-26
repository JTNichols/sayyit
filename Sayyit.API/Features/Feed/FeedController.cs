using Microsoft.AspNetCore.Mvc;
using Sayyit.API.Features.Feed.Services;
using Sayyit.Contracts.Features.Feed;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Features.Feed;

[ApiController]
[Route("api/feed")]
public sealed class FeedController : ControllerBase
{
    private readonly DetailService _detailService;
    private readonly DefaultFeedService _defaultFeedService;

    public FeedController(DetailService detailService, DefaultFeedService defaultFeedService)
    {
        _detailService = detailService;
        _defaultFeedService = defaultFeedService;
    }

    /// <summary>Returns a page of public top-level posts, newest first.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(FeedPage), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<FeedPage>> GetDefaultFeedAsync(
        [FromQuery] int limit = 20,
        [FromQuery] long? beforeTicks = null,
        [FromQuery] long? beforePostId = null,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 100)
        {
            return BadRequest("limit must be between 1 and 100.");
        }

        if (beforeTicks.HasValue != beforePostId.HasValue ||
            beforeTicks < 0 || beforeTicks > DateTime.MaxValue.Ticks ||
            beforePostId is <= 0)
        {
            return BadRequest("A valid beforeTicks and beforePostId cursor pair is required.");
        }

        return Ok(await _defaultFeedService.GetPageAsync(limit, beforeTicks, beforePostId, cancellationToken));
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
        Guid? entraObjectId = null;
        Guid? tenantId = null;
        if (User.Identity?.IsAuthenticated == true)
        {
            var entraClaim = User.FindFirst("oid")?.Value ?? User.FindFirst("sub")?.Value;
            var tenantClaim = User.FindFirst("tid")?.Value;
            if (Guid.TryParse(entraClaim, out var parsedEntra) && Guid.TryParse(tenantClaim, out var parsedTenant))
            {
                entraObjectId = parsedEntra;
                tenantId = parsedTenant;
            }
        }

        var post = await _detailService.GetPostByIdAsync(postId, cancellationToken, entraObjectId, tenantId);
        if (post is null)
        {
            return NotFound();
        }

        return Ok(post);
    }
}
