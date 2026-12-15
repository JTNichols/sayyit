using System.Net.Http.Json;
using Sayyit.Contracts.User;

namespace Sayyit.Web.Features.User.Services;

public sealed class CurrentUserScoreClient(IHttpClientFactory httpClientFactory)
{
    public async Task<decimal> GetScoreAsync(CancellationToken cancellationToken = default)
    {
        var apiClient = httpClientFactory.CreateClient("ApiClient");
        var result = await apiClient.GetFromJsonAsync<CurrentUserScore>("api/me/score", cancellationToken);

        if (result is null || result.LeftRightScore is < -1m or > 1m)
        {
            throw new InvalidDataException("The current user score response is invalid.");
        }

        return result.LeftRightScore;
    }
}
