namespace Sayyit.API.Features.Confidence;

public sealed class ConfidenceActivityService(IConfidenceRepository repository)
{
    public Task RecordLoginAsync(Guid entraObjectId, Guid tenantId, DateTime utcNow, CancellationToken cancellationToken = default) =>
        repository.RecordActivityAsync(entraObjectId, tenantId, login: true, readContent: false, utcNow, cancellationToken);

    public Task RecordContentReadAsync(Guid entraObjectId, Guid tenantId, DateTime utcNow, CancellationToken cancellationToken = default) =>
        repository.RecordActivityAsync(entraObjectId, tenantId, login: false, readContent: true, utcNow, cancellationToken);
}

public sealed class ConfidenceResetService(IConfidenceRepository repository)
{
    public Task ResetAsync(Guid userId, CancellationToken cancellationToken = default) =>
        repository.ResetUserConfidenceAsync(userId, DateTime.UtcNow, cancellationToken);
}
