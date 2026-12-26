using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Sayyit.API.Services;

namespace Sayyit.API.Features.Confidence;

public interface IConfidenceRepository
{
    Task<IReadOnlyList<ConfidenceAggregate>> GetAggregatesAsync(DateTime snapshotDate, DateTime asOfUtc, Guid? afterUserId, int batchSize, CancellationToken cancellationToken);
    Task RecordActivityAsync(Guid entraObjectId, Guid tenantId, bool login, bool readContent, DateTime utcNow, CancellationToken cancellationToken);
    Task ResetUserConfidenceAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken);
    Task<IReadOnlyList<Guid>> GetMissingUserIdsAsync(DateTime snapshotDate, Guid? afterUserId, int batchSize, CancellationToken cancellationToken);
    Task SaveSnapshotAsync(DateTime snapshotDate, DateTime utcNow, ConfidenceSnapshot snapshot, CancellationToken cancellationToken);
}

public sealed class ConfidenceRepository(IConfiguration configuration, SayyitDbContext dbContext) : IConfidenceRepository
{
    public async Task<IReadOnlyList<ConfidenceAggregate>> GetAggregatesAsync(
        DateTime snapshotDate, DateTime asOfUtc, Guid? afterUserId, int batchSize, CancellationToken cancellationToken)
    {
        var connectionString = configuration.GetConnectionString("SayyitDb")
            ?? throw new InvalidOperationException("Connection string 'ConnectionStrings:SayyitDb' is not configured.");

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(cancellationToken);

        const string sql = @"
DECLARE @WindowStart datetime2(7) = DATEADD(day, -@RollingWindowDays, @AsOfUtc);

WITH BatchUsers AS (
    SELECT TOP (@BatchSize) u.UserId, u.BanResetUtc
    FROM auth.Users u
    WHERE u.IsDeleted = 0
      AND (@AfterUserId IS NULL OR u.UserId > @AfterUserId)
      AND NOT EXISTS (
          SELECT 1 FROM auth.ConfidenceSnapshots s
          WHERE s.SnapshotDateUtc = @SnapshotDate AND s.UserId = u.UserId)
    ORDER BY u.UserId
),
Activity AS (
    SELECT u.UserId, COUNT(*) AS ActivityDays
    FROM BatchUsers u
    JOIN auth.UserActivityDays a ON a.UserId = u.UserId
    WHERE a.LoggedIn = 1 AND a.ReadContent = 1
      AND a.ActivityDateUtc <= @SnapshotDate
      AND (u.BanResetUtc IS NULL OR
           a.ActivityDateUtc >= DATEADD(day, 1, CAST(u.BanResetUtc AS date)))
    GROUP BY u.UserId
),
QualifyingPosts AS (
    SELECT p.UserId, CAST(p.CreatedUtc AS date) AS PostDate
    FROM content.Posts p
    JOIN BatchUsers u ON u.UserId = p.UserId
    WHERE p.IsDeleted = 0
      AND LEN(LTRIM(RTRIM(p.Body))) >= @MinPostLength
      AND p.CreatedUtc < @AsOfUtc
      AND (u.BanResetUtc IS NULL OR p.CreatedUtc >= u.BanResetUtc)
      AND NOT EXISTS (
          SELECT 1
          FROM content.Posts earlier
          WHERE earlier.UserId = p.UserId
            AND (earlier.CreatedUtc < p.CreatedUtc OR
                 (earlier.CreatedUtc = p.CreatedUtc AND earlier.PostId < p.PostId))
            AND LOWER(LTRIM(RTRIM(earlier.Body))) = LOWER(LTRIM(RTRIM(p.Body))))
),
PostDays AS (
    SELECT UserId, COUNT(*) AS PostDays
    FROM (SELECT DISTINCT UserId, PostDate FROM QualifyingPosts) d
    GROUP BY UserId
),
DistinctResponders AS (
    SELECT DISTINCT
        target.UserId,
        responder.UserId AS ResponderId,
        responderSnapshot.Confidence AS ResponderConfidence
    FROM BatchUsers target
    JOIN content.Posts targetPost ON targetPost.UserId = target.UserId AND targetPost.IsDeleted = 0
    JOIN content.Posts responsePost ON responsePost.ParentPostId = targetPost.PostId
                                   AND responsePost.IsDeleted = 0
                                   AND responsePost.UserId <> target.UserId
                                   AND responsePost.CreatedUtc >= @WindowStart
                                   AND responsePost.CreatedUtc < @AsOfUtc
                                   AND (target.BanResetUtc IS NULL OR responsePost.CreatedUtc >= target.BanResetUtc)
    JOIN auth.Users responder ON responder.UserId = responsePost.UserId
    LEFT JOIN auth.ConfidenceSnapshots responderSnapshot
      ON responderSnapshot.UserId = responder.UserId
     AND responderSnapshot.SnapshotDateUtc = @PreviousDate
),
ResponderWeights AS (
    SELECT dr.UserId,
           SUM(CASE WHEN EXISTS (
               SELECT 1
               FROM content.Posts targetResponse
               JOIN content.Posts responderPost ON responderPost.UserId = dr.ResponderId
                                                AND responderPost.PostId = targetResponse.ParentPostId
                                                AND responderPost.IsDeleted = 0
               JOIN BatchUsers reciprocalTarget ON reciprocalTarget.UserId = dr.UserId
               WHERE targetResponse.UserId = dr.UserId
                 AND targetResponse.IsDeleted = 0
                 AND targetResponse.CreatedUtc >= @WindowStart
                 AND targetResponse.CreatedUtc < @AsOfUtc
                 AND (reciprocalTarget.BanResetUtc IS NULL OR targetResponse.CreatedUtc >= reciprocalTarget.BanResetUtc)
           ) THEN ISNULL(dr.ResponderConfidence, 0) * @PairDiscount
             ELSE ISNULL(dr.ResponderConfidence, 0) END) AS ResponderWeight
    FROM DistinctResponders dr
    GROUP BY dr.UserId
)
SELECT u.UserId,
       ISNULL(a.ActivityDays, 0) AS ActivityDays,
       ISNULL(p.PostDays, 0) AS PostDays,
       ISNULL(r.ResponderWeight, 0) AS ResponderWeight
FROM BatchUsers u
LEFT JOIN Activity a ON a.UserId = u.UserId
LEFT JOIN PostDays p ON p.UserId = u.UserId
LEFT JOIN ResponderWeights r ON r.UserId = u.UserId
ORDER BY u.UserId;";

        await using var command = new SqlCommand(sql, connection);
        command.Parameters.Add("@SnapshotDate", System.Data.SqlDbType.Date).Value = snapshotDate.Date;
        command.Parameters.Add("@AsOfUtc", System.Data.SqlDbType.DateTime2).Value = asOfUtc;
        command.Parameters.AddWithValue("@RollingWindowDays", (configuration.GetSection("Confidence").GetValue<int>("RollingWindowDays", 30)));
        command.Parameters.Add("@PreviousDate", System.Data.SqlDbType.Date).Value = snapshotDate.Date.AddDays(-1);
        command.Parameters.AddWithValue("@MinPostLength", (configuration.GetSection("Confidence").GetValue<int>("MinPostLength", 20)));
        command.Parameters.AddWithValue("@PairDiscount", (configuration.GetSection("Confidence").GetValue<double>("PairDiscount", 0.5)));
        command.Parameters.AddWithValue("@BatchSize", batchSize);
        command.Parameters.Add("@AfterUserId", System.Data.SqlDbType.UniqueIdentifier).Value = afterUserId.HasValue ? afterUserId.Value : DBNull.Value;

        var results = new List<ConfidenceAggregate>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            results.Add(new ConfidenceAggregate
            {
                UserId = reader.GetGuid(0),
                ActivityDays = reader.GetInt32(1),
                PostDays = reader.GetInt32(2),
                ResponderWeight = reader.GetDecimal(3)
            });
        }

        return results;
    }

    public async Task<IReadOnlyList<Guid>> GetMissingUserIdsAsync(DateTime snapshotDate, Guid? afterUserId, int batchSize, CancellationToken cancellationToken)
    {
        var ids = await dbContext.Users
            .AsNoTracking()
            .Where(user => !user.IsDeleted && (!afterUserId.HasValue || user.UserId > afterUserId.Value))
            .Where(user => !dbContext.ConfidenceSnapshots.Any(snapshot => snapshot.SnapshotDateUtc == snapshotDate.Date && snapshot.UserId == user.UserId))
            .OrderBy(user => user.UserId)
            .Take(batchSize)
            .Select(user => user.UserId)
            .ToListAsync(cancellationToken);
        return ids;
    }

    public async Task RecordActivityAsync(Guid entraObjectId, Guid tenantId, bool login, bool readContent, DateTime utcNow, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users
            .SingleOrDefaultAsync(item => item.TenantId == tenantId && item.EntraObjectId == entraObjectId, cancellationToken);
        if (user is null)
        {
            return;
        }

        var date = utcNow.Date;
        var activity = await dbContext.UserActivityDays
            .SingleOrDefaultAsync(item => item.UserId == user.UserId && item.ActivityDateUtc == date, cancellationToken);

        if (activity is null)
        {
            dbContext.UserActivityDays.Add(new UserActivityDay
            {
                UserId = user.UserId,
                ActivityDateUtc = date,
                LoggedIn = login,
                ReadContent = readContent
            });
        }
        else
        {
            activity.LoggedIn |= login;
            activity.ReadContent |= readContent;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task ResetUserConfidenceAsync(Guid userId, DateTime utcNow, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleAsync(item => item.UserId == userId, cancellationToken);
        user.Confidence = 0m;
        user.BanResetUtc = utcNow;
        user.ConfidenceUpdatedUtc = utcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task SaveSnapshotAsync(DateTime snapshotDate, DateTime utcNow, ConfidenceSnapshot snapshot, CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.AsNoTracking().SingleAsync(item => item.UserId == snapshot.UserId, cancellationToken);
        if (user.BanResetUtc.HasValue && snapshotDate.Date <= user.BanResetUtc.Value.Date)
        {
            return;
        }

        await dbContext.Database.ExecuteSqlInterpolatedAsync($@"
IF NOT EXISTS (SELECT 1 FROM auth.ConfidenceSnapshots WHERE SnapshotDateUtc = {snapshotDate.Date} AND UserId = {snapshot.UserId})
BEGIN
    INSERT auth.ConfidenceSnapshots (SnapshotDateUtc, UserId, Confidence, EMail, Phone, A, P, R)
    VALUES ({snapshotDate.Date}, {snapshot.UserId}, {snapshot.Confidence}, {snapshot.EMail}, {snapshot.Phone}, {snapshot.A}, {snapshot.P}, {snapshot.R});

    UPDATE auth.Users
    SET Confidence = {snapshot.Confidence}, ConfidenceUpdatedUtc = {utcNow}
    WHERE UserId = {snapshot.UserId}
      AND (BanResetUtc IS NULL OR BanResetUtc < {utcNow});
END",
            cancellationToken);
    }
}
