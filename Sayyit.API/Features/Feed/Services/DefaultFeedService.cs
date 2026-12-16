using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Feed.Persistence;
using Sayyit.Contracts.Features.Feed;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Feed.Services;

public sealed class DefaultFeedService(FeedDbContext dbContext)
{
    public async Task<FeedPage> GetPageAsync(
        int limit, long? beforeTicks, long? beforePostId, CancellationToken cancellationToken)
    {
        var query = dbContext.Posts.AsNoTracking()
            .Where(post => post.ParentPostId == null && !post.IsDeleted);

        if (beforeTicks.HasValue && beforePostId.HasValue)
        {
            var before = new DateTime(beforeTicks.Value, DateTimeKind.Unspecified);
            query = query.Where(post => post.CreatedUtc < before ||
                (post.CreatedUtc == before && post.PostId < beforePostId.Value));
        }

        var posts = await query
            .Join(dbContext.Users.AsNoTracking(), post => post.UserId, user => user.UserId,
                (post, user) => new Post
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
                    LikeCount = dbContext.Votes.Count(vote => vote.PostId == post.PostId && vote.Direction == 1),
                    DislikeCount = dbContext.Votes.Count(vote => vote.PostId == post.PostId && vote.Direction == -1)
                })
            .OrderByDescending(post => post.CreatedUtc)
            .ThenByDescending(post => post.PostId)
            .Take(limit + 1)
            .ToListAsync(cancellationToken);

        var page = new FeedPage();
        if (posts.Count > limit)
        {
            posts.RemoveAt(posts.Count - 1);
            var last = posts[^1];
            page.NextCreatedUtcTicks = last.CreatedUtc.Ticks.ToString(CultureInfo.InvariantCulture);
            page.NextPostId = last.PostId.ToString(CultureInfo.InvariantCulture);
        }

        page.Posts = posts;
        return page;
    }
}
