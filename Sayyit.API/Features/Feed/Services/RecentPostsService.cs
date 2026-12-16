using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Feed.Persistence;
using Sayyit.API.Services;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Feed.Services;

public sealed class RecentPostsService(
    SayyitDbContext sayyitDbContext,
    FeedDbContext feedDbContext)
{
    private readonly SayyitDbContext _sayyitDbContext = sayyitDbContext;
    private readonly FeedDbContext _feedDbContext = feedDbContext;

    /// <summary>
    /// Gets the most recent posts for the authenticated Sayyit user resolved from tenant and Entra object identifiers.
    /// </summary>
    public async Task<IReadOnlyList<PostContract>> GetRecentPostsForCurrentUserAsync(
        Guid entraObjectId,
        Guid tenantId,
        int limit,
        CancellationToken cancellationToken)
    {
        if (entraObjectId == Guid.Empty)
        {
            throw new ArgumentException("Value cannot be empty.", nameof(entraObjectId));
        }

        if (tenantId == Guid.Empty)
        {
            throw new ArgumentException("Value cannot be empty.", nameof(tenantId));
        }

        if (limit <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(limit), "Limit must be greater than zero.");
        }

        var user = await _sayyitDbContext.Users
            .AsNoTracking()
            .Where(user => user.TenantId == tenantId && user.EntraObjectId == entraObjectId)
            .Select(user => new { user.UserId, user.DisplayName })
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null || user.UserId == Guid.Empty)
        {
            return [];
        }

        var posts = await _feedDbContext.Posts
            .AsNoTracking()
            .Where(post => post.UserId == user.UserId && !post.IsDeleted)
            .OrderByDescending(post => post.CreatedUtc)
            .Take(limit)
            .Select(post => new PostContract
            {
                PostId = post.PostId,
                UserId = post.UserId,
                ParentPostId = post.ParentPostId,
                AuthorDisplayName = user.DisplayName,
                Body = post.Body,
                Side = post.Side,
                CreatedUtc = post.CreatedUtc,
                UpdatedUtc = post.UpdatedUtc,
                IsDeleted = post.IsDeleted,
                LeftRightScore = post.LeftRightScore,
                LikeCount = _feedDbContext.Votes.Count(v => v.PostId == post.PostId && v.Direction == 1),
                DislikeCount = _feedDbContext.Votes.Count(v => v.PostId == post.PostId && v.Direction == -1)
            })
            .ToListAsync(cancellationToken);

        return posts;
    }
}
