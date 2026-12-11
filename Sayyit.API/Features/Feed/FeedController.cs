using Microsoft.AspNetCore.Mvc;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Controllers;

[ApiController]
[Route("api/feed")]
public sealed class FeedController : ControllerBase
{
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
}
