using System.Net.Http.Json;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.Web.Features.Posts.Services;

public sealed class VoteClient(IHttpClientFactory factory)
{
    public Task<VoteState> GetVoteAsync(long postId, CancellationToken cancellationToken = default) =>
        SendVoteAsync(new HttpRequestMessage(HttpMethod.Get, $"api/posts/{postId}/vote"), cancellationToken);

    public Task<VoteState> SetVoteAsync(long postId, VoteDirection? direction, CancellationToken cancellationToken = default)
    {
        var request = new HttpRequestMessage(direction is null ? HttpMethod.Delete : HttpMethod.Put, $"api/posts/{postId}/vote");
        if (direction is not null) request.Content = JsonContent.Create(new VoteRequest { Direction = direction.Value });
        return SendVoteAsync(request, cancellationToken);
    }

    private async Task<VoteState> SendVoteAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using (request)
        using (var response = await factory.CreateClient("ApiClient").SendAsync(request, cancellationToken))
        {
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<VoteState>(cancellationToken)
                ?? throw new InvalidDataException("The vote response was empty.");
        }
    }
}
