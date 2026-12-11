using System.Net.Http.Json;
using System.Net;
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

    /// <summary>
    /// Gets a single post by post identifier.
    /// </summary>
    public async Task<PostContract?> GetPostByIdAsync(long postId, CancellationToken cancellationToken = default)
    {
        if (postId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(postId), "Post id must be greater than zero.");
        }

        var apiClient = _httpClientFactory.CreateClient("ApiAnonymousClient");
        using var response = await apiClient.GetAsync($"api/feed/detail/{postId}", cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PostContract>(cancellationToken);
    }
}
