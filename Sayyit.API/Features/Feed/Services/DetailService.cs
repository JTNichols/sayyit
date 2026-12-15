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

        var result = await _feedDbContext.Posts
            .AsNoTracking()
            .Where(post => post.PostId == postId && !post.IsDeleted)
            .Join(
                _feedDbContext.Users.AsNoTracking(),
                post => post.UserId,
                user => user.UserId,
                (post, user) => new
                {
                    Post = post,
                    user.DisplayName,
                    LikeCount = _feedDbContext.Votes.Count(v => v.PostId == post.PostId && v.Direction == 1),
                    DislikeCount = _feedDbContext.Votes.Count(v => v.PostId == post.PostId && v.Direction == -1)
                })
            .SingleOrDefaultAsync(cancellationToken);

        if (result is null)
        {
            return null;
        }

        result.Post.AuthorDisplayName = result.DisplayName;
        result.Post.LikeCount = result.LikeCount;
        result.Post.DislikeCount = result.DislikeCount;
        return result.Post;
    }
}
