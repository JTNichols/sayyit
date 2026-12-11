using System.Net.Http.Json;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Feed.Services;

public class FeedService(IHttpClientFactory httpClientFactory)
{
    private const int DefaultRecentPostLimit = 10;

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;

    public async Task<IReadOnlyList<PostContract>> GetRecentPostsForCurrentUserAsync(
        int limit = DefaultRecentPostLimit,
        CancellationToken cancellationToken = default)
    {  
        var apiClient = _httpClientFactory.CreateClient("ApiClient");
        var posts = await apiClient.GetFromJsonAsync<List<PostContract>>(
            $"api/me/posts/recent?limit={limit}",
            cancellationToken);

        return posts ?? [];
    }
}
