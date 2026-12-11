using System.Net.Http.Json;
using Sayyit.Contracts.Features.Posts;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Posts.Services;

public sealed class CreatePostService(IHttpClientFactory httpClientFactory)
{
    private readonly IHttpClientFactory _httpClientFactory = httpClientFactory;

    public async Task<PostContract?> SendPost(
        CreatePostRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var apiClient = _httpClientFactory.CreateClient("ApiClient");
        using var response = await apiClient.PostAsJsonAsync("api/posts/create", request, cancellationToken);
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<PostContract>(cancellationToken);
    }
}
