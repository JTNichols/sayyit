namespace Sayyit.API.Features.Confidence;

public interface IVerificationStatusProvider
{
    Task<bool> IsEmailVerifiedAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> IsPhoneVerifiedAsync(Guid userId, CancellationToken cancellationToken = default);
}

public sealed class PlaceholderVerificationStatusProvider : IVerificationStatusProvider
{
    public Task<bool> IsEmailVerifiedAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // TODO: Replace with the real email verification provider when verification is implemented.
        return Task.FromResult(false);
    }

    public Task<bool> IsPhoneVerifiedAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        // TODO: Replace with the real phone verification provider when verification is implemented.
        return Task.FromResult(false);
    }
}
