using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Sayyit.Web.Features.Feed.Services;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Feed;

public partial class Feed
{
    [Inject] private FeedService FeedService { get; set; } = default!;

    private IReadOnlyList<PostContract> Posts { get; set; } = [];

    private bool IsLoading { get; set; } = true;

    private string? ErrorMessage { get; set; }

    protected override async Task OnInitializedAsync()
    {
        IsLoading = true;
        ErrorMessage = null;

        try
        {
            Posts = await FeedService.GetRecentPostsForCurrentUserAsync();
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "Unable to load your feed right now.";
        }
        finally
        {
            IsLoading = false;
        }
    }
}
