using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sayyit.API.Features.Feed.Services;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Controllers;

[ApiController]
[Route("api/me/posts")]
[Authorize]
public sealed class CurrentUserPostsController(
    RecentPostsService recentPostsService,
    ILogger<CurrentUserPostsController> logger) : ControllerBase
{
    private readonly RecentPostsService _recentPostsService = recentPostsService;
    private readonly ILogger<CurrentUserPostsController> _logger = logger;

    /// <summary>
    /// Gets the most recent posts for the authenticated user.
    /// </summary>
    [HttpGet("recent")]
    [ProducesResponseType(typeof(IReadOnlyList<PostContract>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<PostContract>>> GetRecentAsync(
        [FromQuery] int limit = 20,
        CancellationToken cancellationToken = default)
    {
        if (limit <= 0)
        {
            return BadRequest("limit must be greater than zero.");
        }

        var entraObjectIdClaim = GetClaimValue(User, "oid", "sub");
        var tenantIdClaim = GetClaimValue(User, "tid");

        if (!Guid.TryParse(entraObjectIdClaim, out var entraObjectId) || !Guid.TryParse(tenantIdClaim, out var tenantId))
        {
            _logger.LogWarning("Authenticated token is missing valid oid/tid claims for recent posts retrieval.");
            return Forbid();
        }

        var posts = await _recentPostsService.GetRecentPostsForCurrentUserAsync(
            entraObjectId,
            tenantId,
            limit,
            cancellationToken);

        return Ok(posts);
    }

    private static string? GetClaimValue(ClaimsPrincipal user, params string[] claimTypes)
    {
        foreach (var claimType in claimTypes)
        {
            var value = user.FindFirst(claimType)?.Value;
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return null;
    }
}
