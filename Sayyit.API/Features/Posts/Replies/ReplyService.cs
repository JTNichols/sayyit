using System.Data;
using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Posts.Votes;
using Sayyit.API.Services;
using Sayyit.Contracts.Features.Posts;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Posts.Replies;

public enum ReplyResultStatus { Success, UserNotFound, PostNotFound }
public sealed record ReplyResult(ReplyResultStatus Status, ReplyResponse? Response = null);


public sealed class ReplyService(SayyitDbContext db, ScoringService scoring, VoteService voteService)
{

    /// <summary>
    /// Retrieves a bounded, newest-first page of non-deleted replies for a post.
    /// Uses a creation-time and post-ID cursor to provide stable pagination.
    /// </summary>
    public async Task<ReplyPage?> GetAsync(long postId, int limit, long? beforeTicks, long? beforePostId, CancellationToken cancellationToken)
    {
        if (postId <= 0) throw new ArgumentOutOfRangeException(nameof(postId));
        if (limit is < 1 or > 100) throw new ArgumentOutOfRangeException(nameof(limit));

        var parentExists = await db.Posts.AsNoTracking()
            .AnyAsync(post => post.PostId == postId && !post.IsDeleted, cancellationToken);
        if (!parentExists) return null;

        var query = db.Posts.AsNoTracking()
            .Where(reply => reply.ParentPostId == postId && !reply.IsDeleted);

        if (beforeTicks.HasValue && beforePostId.HasValue)
        {
            var before = new DateTime(beforeTicks.Value, DateTimeKind.Unspecified);
            query = query.Where(reply => reply.CreatedUtc < before ||
                (reply.CreatedUtc == before && reply.PostId < beforePostId.Value));
        }

        var projected = query.Join(db.Users.AsNoTracking(), reply => reply.UserId, user => user.UserId,
            (reply, user) => new PostSummary
            {
                PostId = reply.PostId,
                ParentPostId = postId,
                AuthorDisplayName = user.DisplayName,
                Body = reply.Body,
                Side = reply.Side,
                CreatedUtc = reply.CreatedUtc
            });

        var replies = await projected
            .OrderByDescending(reply => reply.CreatedUtc)
            .ThenByDescending(reply => reply.PostId)
            .Take(limit + 1)
            .ToListAsync(cancellationToken);

        var page = new ReplyPage { Replies = replies };
        if (replies.Count > limit)
        {
            replies.RemoveAt(replies.Count - 1);
            var last = replies[^1];
            page.NextCreatedUtcTicks = last.CreatedUtc.Ticks.ToString(System.Globalization.CultureInfo.InvariantCulture);
            page.NextPostId = last.PostId.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
        page.Replies = replies;
        return page;
    }

    /// <summary>
    /// Creates a reply for the authenticated user and atomically recalculates the parent post score.
    /// Records the replier's side and the fixed Left/Right reply response for audit and scoring.
    /// </summary>
    public async Task<ReplyResult> CreateAsync(Guid tenantId, Guid objectId, long postId, ReplyRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.AcquireScoringLockAsync(cancellationToken);

        var user = await db.Users.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.EntraObjectId == objectId, cancellationToken);
        if (user is null) return new(ReplyResultStatus.UserNotFound);

        var parent = await db.Posts.SingleOrDefaultAsync(x => x.PostId == postId && !x.IsDeleted, cancellationToken);
        if (parent is null) return new(ReplyResultStatus.PostNotFound);

        var now = DateTime.UtcNow;
        var replierSide = DeriveSide(user.LeftRightScore);
        var reply = new Post
        {
            UserId = user.UserId,
            ParentPostId = postId,
            AuthorDisplayName = user.DisplayName,
            Body = request.Body.Trim(),
            Side = request.Side,
            ReplierSide = replierSide,
            ReplyResponse = request.Side == PostSide.Middle ? null : (decimal)(short)request.Side,
            LeftRightScore = scoring.InitialScore(request.Side),
            CreatedUtc = now,
            UpdatedUtc = null,
            IsDeleted = false
        };
        // Save to get the PostId for the reply
        db.Posts.Add(reply);
        await db.SaveChangesAsync(cancellationToken);
        // Update the parent post's score based on the new reply and any existing votes/replies
        var oldParentScore = parent.LeftRightScore;
        if (request.Side != PostSide.Middle)
        {
            var voteAggregate = await db.Votes.Where(x => x.PostId == postId)
                .GroupBy(x => x.PostId)
                .Select(g => new { Count = g.Count(), Sum = g.Sum(x => x.Response) })
                .SingleOrDefaultAsync(cancellationToken);
            var replyAggregate = await db.Posts.Where(x => x.ParentPostId == postId && !x.IsDeleted && x.ReplyResponse.HasValue)
                .GroupBy(x => x.ParentPostId)
                .Select(g => new { Count = g.Count(), Sum = g.Sum(x => x.ReplyResponse!.Value) })
                .SingleOrDefaultAsync(cancellationToken);
            var count = (voteAggregate?.Count ?? 0) + (replyAggregate?.Count ?? 0);
            var sum = (voteAggregate?.Sum ?? 0m) + (replyAggregate?.Sum ?? 0m);
            parent.LeftRightScore = scoring.PostScore(parent.Side, sum, count);
            parent.UpdatedUtc = now;
            await db.SaveChangesAsync(cancellationToken);
        }

        await voteService.RecalculateUserAsync(user, cancellationToken);
        await db.SaveChangesAsync(cancellationToken);

        // If the parent post's score changed, recalculate the parent's author's score as well
        if (parent.LeftRightScore != oldParentScore)
        {
            var parentAuthor = await db.Users.SingleAsync(x => x.UserId == parent.UserId, cancellationToken);
            await voteService.RecalculateUserAsync(parentAuthor, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        return new(ReplyResultStatus.Success, new ReplyResponse
        {
            Reply = reply,
            UpdatedParentScore = parent.LeftRightScore
        });
    }

    public static PostSide DeriveSide(decimal score) => score switch
    {
        < -0.1m => PostSide.Left,
        > 0.1m => PostSide.Right,
        _ => PostSide.Middle
    };
}
