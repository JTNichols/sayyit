using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sayyit.API.Features.Posts.Services;
using Sayyit.Contracts.Features.Posts;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Controllers;

[ApiController]
[Route("api/posts")]
[Authorize]
public sealed class PostController(
    CreatePostService createPostService,
    ILogger<PostController> logger) : ControllerBase
{
    private readonly CreatePostService _createPostService = createPostService;
    private readonly ILogger<PostController> _logger = logger;

    /// <summary>
    /// Creates a new post for the authenticated user.
    /// </summary>
    [HttpPost("create")]
    [ProducesResponseType(typeof(Post), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<Post>> CreateAsync(
        [FromBody] CreatePostRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.Body))
        {
            ModelState.AddModelError(nameof(request.Body), "Body is required.");
            return ValidationProblem(ModelState);
        }

        var trimmedBody = request.Body.Trim();
        if (trimmedBody.Length is < 1 or > 1000)
        {
            ModelState.AddModelError(nameof(request.Body), "Body must be between 1 and 1000 characters after trimming.");
            return ValidationProblem(ModelState);
        }

        if (!Enum.IsDefined(request.Side))
        {
            ModelState.AddModelError(nameof(request.Side), "Side must be -1 (Left), 0 (Middle), or 1 (Right).");
            return ValidationProblem(ModelState);
        }

        var entraObjectIdClaim = GetClaimValue(User, "oid", "sub");
        var tenantIdClaim = GetClaimValue(User, "tid");

        if (!Guid.TryParse(entraObjectIdClaim, out var entraObjectId) || !Guid.TryParse(tenantIdClaim, out var tenantId))
        {
            _logger.LogWarning("Authenticated token is missing valid oid/tid claims for post creation.");
            return Forbid();
        }

        var createdPost = await _createPostService.CreateForCurrentUserAsync(
            entraObjectId,
            tenantId,
            trimmedBody,
            request.Side,
            cancellationToken);

        if (createdPost is null)
        {
            return NotFound("Authenticated user profile not found.");
        }

        return Created($"/api/posts/{createdPost.PostId}", createdPost);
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
