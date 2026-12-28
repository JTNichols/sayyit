using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Feed.Persistence;
using Sayyit.Contracts.Features.Feed;
using Sayyit.Contracts.Features.Posts;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Feed.Services;

public sealed class DefaultFeedService(FeedDbContext dbContext)
{
    private const FeedSort DefaultSort = FeedSort.Newest;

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

        var projectedPosts = query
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
                });

        var posts = await OrderPosts(projectedPosts, DefaultSort)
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

        if (posts.Count > 0)
        {
            await PopulateRepliesAsync(posts, DefaultSort, cancellationToken);
        }

        page.Posts = posts;
        return page;
    }

    private async Task PopulateRepliesAsync(List<Post> posts, FeedSort sort, CancellationToken cancellationToken)
    {
        var parentIds = posts.Select(post => post.PostId).ToArray();
        var replies = await CreateReplyQuery(parentIds, sort).ToListAsync(cancellationToken);
        AssignReplies(posts, replies);
    }

    private IQueryable<PostSummary> CreateReplyQuery(long[] parentIds, FeedSort sort)
    {
        var candidates = dbContext.Posts.AsNoTracking()
            .Where(reply => reply.ParentPostId.HasValue &&
                parentIds.Contains(reply.ParentPostId.Value) && !reply.IsDeleted)
            .Join(dbContext.Users.AsNoTracking(), reply => reply.UserId, user => user.UserId,
                (reply, user) => new PostSummary
                {
                    PostId = reply.PostId,
                    ParentPostId = reply.ParentPostId!.Value,
                    AuthorDisplayName = user.DisplayName,
                    Body = reply.Body.Substring(0, FeedReplyPreview.BodyLimit + 1),
                    Side = reply.Side,
                    CreatedUtc = reply.CreatedUtc
                });

        return SelectReplies(candidates, sort);
    }

    private static void AssignReplies(List<Post> posts, List<PostSummary> replies)
    {
        var repliesByParent = replies.ToLookup(reply => reply.ParentPostId);
        foreach (var post in posts)
        {
            var children = repliesByParent[post.PostId];
            post.LeftReply = children.FirstOrDefault(reply => reply.Side == PostSide.Left);
            post.RightReply = children.FirstOrDefault(reply => reply.Side == PostSide.Right);
            post.MiddleReply = post.LeftReply is null && post.RightReply is null
                ? children.FirstOrDefault(reply => reply.Side == PostSide.Middle)
                : null;

            if (post.LeftReply is not null) post.LeftReply.Body = FeedReplyPreview.TruncateBody(post.LeftReply.Body);
            if (post.RightReply is not null) post.RightReply.Body = FeedReplyPreview.TruncateBody(post.RightReply.Body);
            if (post.MiddleReply is not null) post.MiddleReply.Body = FeedReplyPreview.TruncateBody(post.MiddleReply.Body);
        }
    }

    private static IOrderedQueryable<Post> OrderPosts(IQueryable<Post> posts, FeedSort sort) => sort switch
    {
        FeedSort.Newest => posts.OrderByDescending(post => post.CreatedUtc).ThenByDescending(post => post.PostId),
        _ => throw new ArgumentOutOfRangeException(nameof(sort))
    };

    private static IQueryable<PostSummary> SelectReplies(IQueryable<PostSummary> replies, FeedSort sort) => sort switch
    {
        FeedSort.Newest => replies.GroupBy(reply => new { reply.ParentPostId, reply.Side })
            .Select(group => group.OrderByDescending(reply => reply.CreatedUtc)
                .ThenByDescending(reply => reply.PostId).First()),
        _ => throw new ArgumentOutOfRangeException(nameof(sort))
    };

    private enum FeedSort
    {
        Newest
    }
}
