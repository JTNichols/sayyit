using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Sayyit.API.Services;

namespace Sayyit.API.Features.Confidence;

public sealed class ConfidenceRecalculationService(
    IServiceScopeFactory scopeFactory,
    IOptions<ConfidenceOptions> options,
    ILogger<ConfidenceRecalculationService> logger) : BackgroundService
{
    private readonly ConfidenceOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var utcNow = DateTime.UtcNow;
            var scheduledToday = utcNow.Date.Add(_options.RunTimeUtc);
            var nextRun = utcNow < scheduledToday ? scheduledToday : scheduledToday.AddDays(1);

            if (utcNow >= scheduledToday)
            {
                try
                {
                    await RecalculateAsync(scheduledToday, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    // Keep the host alive; the next scheduled cycle will retry.
                    logger.LogError(ex, "Confidence recalculation failed for scheduled time {ScheduledUtc}.", scheduledToday);
                }
            }

            var delay = nextRun - DateTime.UtcNow;
            if (delay > TimeSpan.Zero)
            {
                try
                {
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
            }
        }
    }

    public async Task RecalculateAsync(DateTime scheduledUtc, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SayyitDbContext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        await dbContext.Database.ExecuteSqlRawAsync(
            "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource = N'Sayyit.ConfidenceRecalculation', @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000; IF @result < 0 THROW 51000, 'Unable to acquire confidence recalculation lock.', 1;",
            cancellationToken);

        var repository = scope.ServiceProvider.GetRequiredService<IConfidenceRepository>();
        var calculator = scope.ServiceProvider.GetRequiredService<IConfidenceCalculator>();
        var verification = scope.ServiceProvider.GetRequiredService<IVerificationStatusProvider>();

        var snapshotDate = scheduledUtc.Date;
        var afterUserId = (Guid?)null;
        var processed = 0;
        var failed = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            var aggregates = await repository.GetAggregatesAsync(snapshotDate, scheduledUtc, afterUserId, _options.BatchSize, cancellationToken);
            if (aggregates.Count == 0)
            {
                break;
            }

            foreach (var aggregate in aggregates)
            {
                afterUserId = aggregate.UserId;
                try
                {
                    var emailVerified = await verification.IsEmailVerifiedAsync(aggregate.UserId, cancellationToken);
                    var phoneVerified = await verification.IsPhoneVerifiedAsync(aggregate.UserId, cancellationToken);
                    var components = calculator.Calculate(
                        emailVerified,
                        phoneVerified,
                        aggregate.ActivityDays,
                        aggregate.PostDays,
                        aggregate.ResponderWeight);

                    await repository.SaveSnapshotAsync(snapshotDate, scheduledUtc, new ConfidenceSnapshot
                    {
                        SnapshotDateUtc = snapshotDate,
                        UserId = aggregate.UserId,
                        Confidence = components.C,
                        EMail = components.EMail,
                        Phone = components.Phone,
                        A = components.A,
                        P = components.P,
                        R = components.R
                    }, cancellationToken);
                    processed++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    failed++;
                    logger.LogError(ex, "Confidence recalculation failed for user {UserId}.", aggregate.UserId);
                }
            }
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Confidence recalculation completed for snapshot date {SnapshotDateUtc}: {Processed} processed, {Failed} failed.", snapshotDate, processed, failed);
    }
}
