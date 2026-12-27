using System.Data;
using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Users.Persistence;
using Sayyit.API.Services;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Features.Posts.Votes;

public enum VoteResultStatus { Success, UserNotFound, PostNotFound, OwnPost }
public sealed record VoteResult(VoteResultStatus Status, VoteState? State = null);

public sealed class VoteService(SayyitDbContext db, ScoringService scoring)
{
    public async Task<VoteResult> GetAsync(Guid tenantId, Guid objectId, long postId, CancellationToken cancellationToken)
    {
         var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(x => x.TenantId == tenantId && x.EntraObjectId == objectId, cancellationToken);
        if (user is null) return new(VoteResultStatus.UserNotFound);
        var post = await db.Posts.AsNoTracking().SingleOrDefaultAsync(x => x.PostId == postId && !x.IsDeleted, cancellationToken);
        if (post is null) return new(VoteResultStatus.PostNotFound);
        return new(VoteResultStatus.Success, await GetStateAsync(post, user.UserId, cancellationToken));
    }

/// <summary>
/// Adds, updates, or removes the user's vote on a post, rejecting missing users/posts and votes on one's own post.
/// Recalculates affected scores, records an audit entry, and returns the updated vote state within a transaction.
/// </summary>
    public async Task<VoteResult> SetVoteAsync(Guid tenantId, Guid objectId, long postId, VoteDirection? direction, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);
        await db.AcquireScoringLockAsync(cancellationToken);
        var voter = await db.Users.SingleOrDefaultAsync(x => x.TenantId == tenantId && x.EntraObjectId == objectId, cancellationToken);
        if (voter is null) return new(VoteResultStatus.UserNotFound);
        var post = await db.Posts.SingleOrDefaultAsync(x => x.PostId == postId && !x.IsDeleted, cancellationToken);
        if (post is null) return new(VoteResultStatus.PostNotFound);
        if (post.UserId == voter.UserId) return new(VoteResultStatus.OwnPost);
        var author = await db.Users.SingleAsync(x => x.UserId == post.UserId, cancellationToken);
        var vote = await db.Votes.SingleOrDefaultAsync(x => x.PostId == postId && x.UserId == voter.UserId, cancellationToken);
        if ((short?)direction == vote?.Direction)
        {
            var unchanged = await GetStateAsync(post, voter.UserId, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(VoteResultStatus.Success, unchanged);
        }

        var now = DateTime.UtcNow;
        var options = scoring.Options;
        var audit = new PostVoteAudit
        {
            PostId = postId, UserId = voter.UserId, AuthorUserId = author.UserId,
            OldDirection = vote?.Direction, OldEvidence = vote?.Evidence, OldResponse = vote?.Response,
            NewDirection = (short?)direction, PostSideBefore = (short)post.Side, PostScoreBefore = post.LeftRightScore,
            VoterScoreBefore = voter.LeftRightScore, OccurredUtc = now,
            PostSensitivityK = options.PostSensitivityK, ConfidenceLambda = options.ConfidenceLambda,
            VoteInfluenceOnUser = options.VoteInfluenceOnUser, VoteConfidenceWeight = options.VoteConfidenceWeight,
            InitialPostLean = options.InitialPostLean, NeutralVoterConfidence = options.NeutralVoterConfidence
        };
        if (vote is not null)
        {
            voter.VoteEvidenceSum -= vote.Evidence;
            voter.VoteCount--;
        }
        if (direction is null)
        {
            db.Votes.Remove(vote!);
        }
        else
        {
            if (vote is null)
            {
                vote = new PostVote { PostId = postId, UserId = voter.UserId, CreatedUtc = now };
                db.Votes.Add(vote);
            }
            vote.Direction = (short)direction.Value;
            vote.Evidence = vote.Direction * post.LeftRightScore;
            vote.Response = scoring.Response(post.Side, voter.LeftRightScore, vote.Direction);
            vote.UpdatedUtc = now;
            voter.VoteEvidenceSum += vote.Evidence;
            voter.VoteCount++;
            audit.NewEvidence = vote.Evidence;
            audit.NewResponse = vote.Response;
        }
        voter.UpdatedUtc = now;
        await db.SaveChangesAsync(cancellationToken);
        
        // Recalculate the post's score based on the new vote and any existing replies
        var voteAggregate = await db.Votes.Where(x => x.PostId == postId)
            .GroupBy(x => x.PostId)
            .Select(g => new { Count = g.Count(), Sum = g.Sum(x => x.Response) })
            .SingleOrDefaultAsync(cancellationToken);
        var replyAggregate = await db.Posts.Where(x => x.ParentPostId == postId && !x.IsDeleted && x.ReplyResponse.HasValue)
            .GroupBy(x => x.ParentPostId)
            .Select(g => new { Count = g.Count(), Sum = g.Sum(x => x.ReplyResponse!.Value) })
            .SingleOrDefaultAsync(cancellationToken);
        var responseCount = (voteAggregate?.Count ?? 0) + (replyAggregate?.Count ?? 0);
        var responseSum = (voteAggregate?.Sum ?? 0m) + (replyAggregate?.Sum ?? 0m);
        post.LeftRightScore = scoring.PostScore(post.Side, responseSum, responseCount);
        post.UpdatedUtc = now;
        await db.SaveChangesAsync(cancellationToken);
        await RecalculateUserAsync(voter, cancellationToken);
        if (post.LeftRightScore != audit.PostScoreBefore)
            await RecalculateUserAsync(author, cancellationToken);
        audit.PostScoreAfter = post.LeftRightScore;
        audit.VoterScoreAfter = voter.LeftRightScore;
        audit.AuthorScoreAfter = author.LeftRightScore;
        db.Audit.Add(audit);
        await db.SaveChangesAsync(cancellationToken);
        var state = await GetStateAsync(post, voter.UserId, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(VoteResultStatus.Success, state);
    }
    
    /// <summary>
    /// Recalculates the user's score based on their posts and votes.
    /// </summary>
    public async Task RecalculateUserAsync(SayyitUser user, CancellationToken cancellationToken)
    {
        var posts = db.Posts.Where(x => x.UserId == user.UserId && !x.IsDeleted);
        var count = await posts.CountAsync(cancellationToken);
        var sum = await posts.SumAsync(x => (decimal?)x.LeftRightScore, cancellationToken) ?? 0m;
        user.LeftRightScore = scoring.UserScore(sum, count, user.VoteEvidenceSum, user.VoteCount);
        user.UpdatedUtc = DateTime.UtcNow;
    }
    
    /// <summary>
    /// Retrieves the current vote state for a post and user.
    /// </summary>
    private async Task<VoteState> GetStateAsync(Post post, Guid userId, CancellationToken cancellationToken)
    {
        var votes = db.Votes.AsNoTracking().Where(x => x.PostId == post.PostId);
        var counts = await votes.GroupBy(x => x.PostId).Select(g => new
        {
            Likes = g.Count(x => x.Direction == 1), Dislikes = g.Count(x => x.Direction == -1)
        }).SingleOrDefaultAsync(cancellationToken);
        var direction = await votes.Where(x => x.UserId == userId).Select(x => (short?)x.Direction).SingleOrDefaultAsync(cancellationToken);
        return new VoteState { Direction = (VoteDirection?)direction, IsOwnPost = post.UserId == userId,
            LikeCount = counts?.Likes ?? 0, DislikeCount = counts?.Dislikes ?? 0, LeftRightScore = post.LeftRightScore };
    }
}
  