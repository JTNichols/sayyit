using Microsoft.EntityFrameworkCore;
using Sayyit.API.Features.Posts.Votes;
using Sayyit.API.Services;
using Sayyit.Contracts.Features.Posts;
using Post = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.API.Features.Posts.Services;

public sealed class CreatePostService(SayyitDbContext postDbContext, ScoringService scoring, VoteService voteService)
{
    private readonly SayyitDbContext _postDbContext = postDbContext;

    /// <summary>
    /// Creates a new post for the authenticated user resolved from tenant and Entra object identifiers.
    /// </summary>
    public async Task<Post?> CreateForCurrentUserAsync(
        Guid entraObjectId,
        Guid tenantId,
        string? body,
        PostSide side,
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

        if (!Enum.IsDefined(side))
        {
            throw new ArgumentOutOfRangeException(nameof(side), "Side must be Left, Middle, or Right.");
        }

        var normalizedBody = NormalizeBody(body);

        await using var transaction = await _postDbContext.Database.BeginTransactionAsync(cancellationToken);
        await _postDbContext.AcquireScoringLockAsync(cancellationToken);
        var user = await _postDbContext.Users
            .Where(user => user.TenantId == tenantId && user.EntraObjectId == entraObjectId)
            .SingleOrDefaultAsync(cancellationToken);

        if (user is null || user.UserId == Guid.Empty)
        {
            return null;
        }

        var utcNow = DateTime.UtcNow;
        var post = new Post
        {
            UserId = user.UserId,
            AuthorDisplayName = user.DisplayName,
            Body = normalizedBody,
            Side = side,
            LeftRightScore = scoring.InitialScore(side),
            CreatedUtc = utcNow,
            UpdatedUtc = null,
            IsDeleted = false
        };

        _postDbContext.Posts.Add(post);
        await _postDbContext.SaveChangesAsync(cancellationToken);
        await voteService.RecalculateUserAsync(user, cancellationToken);
        await _postDbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return post;
    }

    private static string NormalizeBody(string? body)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            throw new ArgumentException("Body is required.", nameof(body));
        }

        var normalizedBody = body.Trim();
        if (normalizedBody.Length is < 1 or > 1000)
        {
            throw new ArgumentOutOfRangeException(nameof(body), "Body must be between 1 and 1000 characters after trimming.");
        }

        return normalizedBody;
    }
}
