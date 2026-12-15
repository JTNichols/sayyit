using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Features.Posts.Votes;

[ApiController]
[Authorize]
[Route("api/posts/{postId:long}/vote")]
public sealed class VoteController(VoteService service, ILogger<VoteController> logger) : ControllerBase
{
    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<VoteState>> Get(long postId, CancellationToken cancellationToken)
    {
        if (!TryIdentity(out var tenantId, out var objectId)) return Forbid();
        return ToResponse(await service.GetAsync(tenantId, objectId, postId, cancellationToken));
    }

    [HttpPut]
    [EnableRateLimiting("voting")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<VoteState>> Put(long postId, VoteRequest request, CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Direction)) return BadRequest("Direction must be -1 or 1.");
        if (!TryIdentity(out var tenantId, out var objectId)) return Forbid();
        return ToResponse(await service.SetVoteAsync(tenantId, objectId, postId, request.Direction, cancellationToken));
    }

    [HttpDelete]
    [EnableRateLimiting("voting")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<VoteState>> Delete(long postId, CancellationToken cancellationToken)
    {
        if (!TryIdentity(out var tenantId, out var objectId)) return Forbid();
        return ToResponse(await service.SetVoteAsync(tenantId, objectId, postId, null, cancellationToken));
    }

    private bool TryIdentity(out Guid tenantId, out Guid objectId)
    {
        var validTenant = Guid.TryParse(User.FindFirst("tid")?.Value, out tenantId) && tenantId != Guid.Empty;
        var validUser = Guid.TryParse(User.FindFirst("oid")?.Value ?? User.FindFirst("sub")?.Value, out objectId) && objectId != Guid.Empty;
        if (!validTenant || !validUser) logger.LogWarning("Authenticated token is missing valid oid/tid claims for voting.");
        return validTenant && validUser;
    }

    private ActionResult<VoteState> ToResponse(VoteResult result) => result.Status switch
    {
        VoteResultStatus.Success => Ok(result.State),
        VoteResultStatus.UserNotFound => NotFound("Authenticated user profile not found."),
        VoteResultStatus.PostNotFound => NotFound("Post not found."),
        VoteResultStatus.OwnPost => StatusCode(StatusCodes.Status403Forbidden, "You cannot vote on your own post."),
        _ => throw new InvalidOperationException("Unknown voting result.")
    };
}
