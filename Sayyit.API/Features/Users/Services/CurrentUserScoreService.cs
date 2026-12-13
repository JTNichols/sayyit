using Microsoft.EntityFrameworkCore;
using Sayyit.API.Services;

namespace Sayyit.API.Features.Users.Services;

public sealed class CurrentUserScoreService(SayyitDbContext dbContext)
{
    public Task<decimal?> GetScoreAsync(Guid entraObjectId, Guid tenantId, CancellationToken cancellationToken) =>
        dbContext.Users
            .AsNoTracking()
            .Where(user => user.TenantId == tenantId && user.EntraObjectId == entraObjectId)
            .Select(user => (decimal?)user.LeftRightScore)
            .SingleOrDefaultAsync(cancellationToken);
}
