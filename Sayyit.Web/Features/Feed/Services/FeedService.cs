using System.Net.Http.Json;
using System.Net;
using System.Globalization;
using Sayyit.Contracts.Features.Feed;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Feed.Services;

public class FeedService(IHttpClientFactory httpClientFactory)
{
    private const int DefaultRecentPostLimit = 10;

    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;

    public async Task<FeedPage> GetDefaultFeedAsync(
        long? beforeTicks, long? beforePostId, CancellationToken cancellationToken = default)
    {
        if (beforeTicks.HasValue != beforePostId.HasValue)
        {
            throw new ArgumentException("Both feed cursor values must be provided together.");
        }

        var uri = "api/feed?limit=20";
        if (beforeTicks.HasValue && beforePostId.HasValue)
        {
            uri += FormattableString.Invariant($"&beforeTicks={beforeTicks.Value}&beforePostId={beforePostId.Value}");
        }

        var client = _httpClientFactory.CreateClient("ApiAnonymousClient");
        var page = await client.GetFromJsonAsync<FeedPage>(uri, cancellationToken)
            ?? throw new InvalidDataException("The feed response was empty.");
        if (page.Posts is null ||
            (page.NextCreatedUtcTicks is null) != (page.NextPostId is null) ||
            (page.NextPostId is not null &&
                (!long.TryParse(page.NextPostId, NumberStyles.None, CultureInfo.InvariantCulture, out var nextId) ||
                 nextId <= 0 ||
                 !long.TryParse(page.NextCreatedUtcTicks, NumberStyles.None, CultureInfo.InvariantCulture, out var nextTicks) ||
                 nextTicks > DateTime.MaxValue.Ticks || page.Posts.Count == 0)))
        {
            throw new InvalidDataException("The feed response contains an invalid cursor.");
        }

        return page;
    }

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
