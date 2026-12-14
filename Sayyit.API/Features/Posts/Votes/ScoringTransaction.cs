using Microsoft.EntityFrameworkCore;
using Sayyit.API.Services;

namespace Sayyit.API.Features.Posts.Votes;

public static class ScoringTransaction
{
    public static async Task AcquireScoringLockAsync(this SayyitDbContext db, CancellationToken cancellationToken)
    {
        // Serialize score writers, including post creation, across API instances.
        await db.Database.ExecuteSqlRawAsync(
            "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = N'Sayyit.PostScoring', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000; IF @result < 0 THROW 51000, 'Unable to acquire scoring lock.', 1;",
            cancellationToken);
    }
}
