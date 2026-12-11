using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Feed.Persistence;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Feed.Services;

public sealed class DetailService(FeedDbContext feedDbContext)
{
    private readonly FeedDbContext _feedDbContext = feedDbContext;

    /// <summary>
    /// Gets a non-deleted post by post identifier.
    /// </summary>
    public async Task<PostContract?> GetPostByIdAsync(long postId, CancellationToken cancellationToken)
    {
        if (postId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(postId), "Post id must be greater than zero.");
        }

        return await _feedDbContext.Posts
            .AsNoTracking()
            .Where(post => post.PostId == postId && !post.IsDeleted)
            .SingleOrDefaultAsync(cancellationToken);
    }
}
