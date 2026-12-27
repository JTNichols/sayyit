using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Features.Posts.Replies;

[ApiController]
[Route("api/posts/{postId:long}/replies")]
public sealed class ReplyController(ReplyService service, ILogger<ReplyController> logger) : ControllerBase
{
    [HttpGet]
    [AllowAnonymous]
    [ProducesResponseType(typeof(ReplyPage), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReplyPage>> Get(long postId, [FromQuery] int limit = 20,
        [FromQuery] long? beforeTicks = null, [FromQuery] long? beforePostId = null,
        CancellationToken cancellationToken = default)
    {
        if (postId <= 0) return BadRequest("Post id must be greater than zero.");
        if (limit is < 1 or > 100) return BadRequest("limit must be between 1 and 100.");
        if (beforeTicks.HasValue != beforePostId.HasValue || beforeTicks < 0 || beforeTicks > DateTime.MaxValue.Ticks || beforePostId is <= 0)
            return BadRequest("A valid beforeTicks and beforePostId cursor pair is required.");

        try
        {
            var page = await service.GetAsync(postId, limit, beforeTicks, beforePostId, cancellationToken);
            return page is null ? NotFound("Post not found.") : Ok(page);
        }
        catch (ArgumentOutOfRangeException ex)
        {
            return BadRequest(ex.Message);
        }
    }

    [HttpPost]
    [Authorize]
    [ProducesResponseType(typeof(ReplyResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ReplyResponse>> Post(long postId, ReplyRequest request, CancellationToken cancellationToken)
    {
        if (request is null) return BadRequest("A reply request is required.");
        if (string.IsNullOrWhiteSpace(request.Body))
        {
            ModelState.AddModelError(nameof(request.Body), "Body is required.");
            return ValidationProblem(ModelState);
        }
        var body = request.Body.Trim();
        if (body.Length is < 1 or > 1000)
        {
            ModelState.AddModelError(nameof(request.Body), "Body must be between 1 and 1000 characters after trimming.");
            return ValidationProblem(ModelState);
        }
        if (!Enum.IsDefined(request.Side))
        {
            ModelState.AddModelError(nameof(request.Side), "Side must be -1 (Left), 0 (Middle), or 1 (Right).");
            return ValidationProblem(ModelState);
        }
        if (!TryIdentity(out var tenantId, out var objectId)) return Forbid();

        request.Body = body;
        var result = await service.CreateAsync(tenantId, objectId, postId, request, cancellationToken);
        return result.Status switch
        {
            ReplyResultStatus.Success => Created($"/api/posts/{result.Response!.Reply.PostId}", result.Response),
            ReplyResultStatus.UserNotFound => NotFound("Authenticated user profile not found."),
            ReplyResultStatus.PostNotFound => NotFound("Post not found."),
            _ => throw new InvalidOperationException("Unknown reply result.")
        };
    }

    private bool TryIdentity(out Guid tenantId, out Guid objectId)
    {
        var validTenant = Guid.TryParse(User.FindFirst("tid")?.Value, out tenantId) && tenantId != Guid.Empty;
        var validUser = Guid.TryParse(User.FindFirst("oid")?.Value ?? User.FindFirst("sub")?.Value, out objectId) && objectId != Guid.Empty;
        if (!validTenant || !validUser) logger.LogWarning("Authenticated token is missing valid oid/tid claims for replying.");
        return validTenant && validUser;
    }
}
