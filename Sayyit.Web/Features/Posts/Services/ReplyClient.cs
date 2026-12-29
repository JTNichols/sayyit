using System.Net.Http.Json;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.Web.Features.Posts.Services;

public sealed class ReplyClient(IHttpClientFactory factory)
{
    public async Task<ReplyPage> GetRepliesAsync(long postId, int limit = 20, long? beforeTicks = null, long? beforePostId = null, CancellationToken cancellationToken = default)
    {
        var cursor = beforeTicks.HasValue && beforePostId.HasValue
            ? $"&beforeTicks={beforeTicks.Value}&beforePostId={beforePostId.Value}"
            : string.Empty;
        using var request = new HttpRequestMessage(HttpMethod.Get, $"api/posts/{postId}/replies?limit={limit}{cursor}");
        using var response = await factory.CreateClient("ApiAnonymousClient").SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ReplyPage>(cancellationToken)
            ?? throw new InvalidDataException("The reply response was empty.");
    }

    public async Task<ReplyResponse> CreateAsync(long postId, ReplyRequest request, CancellationToken cancellationToken = default)
    {
        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, $"api/posts/{postId}/replies")
        {
            Content = JsonContent.Create(request)
        };
        using var response = await factory.CreateClient("ApiClient").SendAsync(httpRequest, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ReplyResponse>(cancellationToken)
            ?? throw new InvalidDataException("The reply response was empty.");
    }
}
