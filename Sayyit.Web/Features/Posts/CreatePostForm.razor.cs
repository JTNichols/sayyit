using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Sayyit.Contracts.Features.Posts;
using Sayyit.Web.Features.Posts.Services;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Posts;

public partial class CreatePostForm
{
    [Inject] private CreatePostService CreatePostService { get; set; } = default!;

    [Parameter] public bool IsOpen { get; set; }

    [Parameter] public EventCallback OnClose { get; set; }

    [Parameter] public EventCallback<PostContract> OnPosted { get; set; }

    private bool IsSubmitting { get; set; }

    private string? ErrorMessage { get; set; }

    private CreatePostRequest Draft { get; set; } = new();

    private async Task HandleSubmitAsync()
    {
        ErrorMessage = null;
        var shouldClose = false;

        var trimmedBody = Draft.Body?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedBody))
        {
            ErrorMessage = "Post body is required.";
            return;
        }

        Draft.Body = trimmedBody;

        IsSubmitting = true;

        try
        {
            var createdPost = await CreatePostService.SendPost(Draft);
            if (createdPost is null)
            {
                ErrorMessage = "Unable to create post right now.";
                return;
            }

            await OnPosted.InvokeAsync(createdPost);
            shouldClose = true;
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "Unable to create post right now.";
        }
        finally
        {
            IsSubmitting = false;
        }

        if (shouldClose)
        {
            await CloseAsync();
        }
    }

    private Task HandleOverlayClickAsync() => CloseAsync();

    private async Task CloseAsync()
    {
        if (IsSubmitting)
        {
            return;
        }

        Draft = new CreatePostRequest();
        ErrorMessage = null;
        await OnClose.InvokeAsync();
    }
}
