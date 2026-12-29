using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Sayyit.Contracts.Features.Posts;
using Sayyit.Web.Features.User.Services;

namespace Sayyit.Web.Features.Posts;

public partial class CreatePostButton
{
    [Inject] private CurrentUserScoreClient CurrentUserScoreClient { get; set; } = default!;

    [Parameter] public string ButtonText { get; set; } = "New Post";

    [Parameter] public string? ButtonClass { get; set; }

    private bool IsCreatePostFormOpen { get; set; }
    private bool IsLoadingScore { get; set; }
    private PostSide InitialPostSide { get; set; } = PostSide.Middle;
    private string? InitialSideWarning { get; set; }

    private async Task OpenCreatePostFormAsync()
    {
        if (IsLoadingScore) return;
        IsLoadingScore = true;
        InitialSideWarning = null;
        try
        {
            var score = await CurrentUserScoreClient.GetScoreAsync();
            InitialPostSide = score switch
            {
                < -0.1m => PostSide.Left,
                > 0.1m => PostSide.Right,
                _ => PostSide.Middle
            };
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
            return;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or TaskCanceledException)
        {
            InitialPostSide = PostSide.Middle;
            InitialSideWarning = "Unable to determine default post side.";
        }
        finally
        {
            IsLoadingScore = false;
        }
        IsCreatePostFormOpen = true;
    }

    private void CloseCreatePostForm() => IsCreatePostFormOpen = false;
}
