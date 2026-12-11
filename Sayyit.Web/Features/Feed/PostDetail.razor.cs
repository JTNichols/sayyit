using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Sayyit.Web.Features.Feed.Services;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Feed;

[AllowAnonymous]
public partial class PostDetail
{
    [Inject] private FeedService FeedService { get; set; } = default!;

    [Parameter] public long postID { get; set; }

    private PostContract? PostModel { get; set; }

    private bool IsLoading { get; set; }

    private string? ErrorMessage { get; set; }

    protected override async Task OnParametersSetAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        PostModel = null;

        try
        {
            PostModel = await FeedService.GetPostByIdAsync(postID);
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "Unable to load this post right now.";
        }
        finally
        {
            IsLoading = false;
        }
    }
}
