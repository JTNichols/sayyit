using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Sayyit.Contracts.Features.Posts;
using Sayyit.Web.Features.Posts.Services;
using Sayyit.Web.Features.User.Services;

namespace Sayyit.Web.Features.Posts;

public partial class ReplyForm
{
    [Inject] private ReplyClient ReplyClient { get; set; } = default!;
    [Inject] private CurrentUserScoreClient CurrentUserScoreClient { get; set; } = default!;

    [Parameter, EditorRequired] public bool IsOpen { get; set; }
    [Parameter, EditorRequired] public long ParentPostId { get; set; }
    [Parameter, EditorRequired] public decimal ParentScore { get; set; }
    [Parameter] public EventCallback OnClose { get; set; }
    [Parameter] public EventCallback<ReplyResponse> OnReplied { get; set; }

    private ReplyRequest Draft { get; set; } = new();
    private PostSide UserSide { get; set; } = PostSide.Middle;
    private bool IsLoadingScore { get; set; }
    private bool IsSubmitting { get; set; }
    private bool WasOpen { get; set; }
    private string? ErrorMessage { get; set; }

    private PostSide OppositeSide => UserSide == PostSide.Left ? PostSide.Right : PostSide.Left;
    private short SelectedSideValue => (short)Draft.Side;
    private bool IsValid => !string.IsNullOrWhiteSpace(Draft.Body) && Draft.Body.Trim().Length <= 1000;

    private string SideNote => Draft.Side switch
    {
        PostSide.Middle => "Just a comment, won't affect the score.",
        _ when UserSide == PostSide.Middle => $"This reply will nudge the parent's score toward {SideName(Draft.Side)}.",
        _ when Draft.Side == UserSide => $"This reply will nudge the parent's score further {SideName(Draft.Side)}.",
        _ => $"This reply will nudge the parent's score toward {SideName(Draft.Side)}.",
    };

    protected override async Task OnParametersSetAsync()
    {
        if (!IsOpen)
        {
            WasOpen = false;
            return;
        }
        if (WasOpen) return;//handle case where user closes and reopens the form without a full page refresh
        WasOpen = true;
        Draft = new ReplyRequest { Side = PostSide.Middle };
        ErrorMessage = null;
        IsLoadingScore = true;
        try
        {
            var score = await CurrentUserScoreClient.GetScoreAsync();
            UserSide = score switch
            {
                < -0.1m => PostSide.Left,
                > 0.1m => PostSide.Right,
                _ => PostSide.Middle
            };
            Draft.Side = UserSide;
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
            return;
        }
        catch (Exception ex) when (ex is HttpRequestException or System.Text.Json.JsonException or InvalidDataException or TaskCanceledException)
        {
            UserSide = PostSide.Middle;
            Draft.Side = PostSide.Middle;
            ErrorMessage = "Unable to determine your side. Center was selected.";
        }
        finally
        {
            IsLoadingScore = false;
        }
    }

    private void HandleSideChanged(ChangeEventArgs args)
    {
        if (short.TryParse(args.Value?.ToString(), out var value) && Enum.IsDefined(typeof(PostSide), value))
        {
            Draft.Side = (PostSide)value;
        }
    }

    private static string SideName(PostSide side) => side switch
    {
        PostSide.Left => "Left",
        PostSide.Right => "Right",
        _ => "Center"
    };

    private async Task HandleSubmitAsync()
    {
        ErrorMessage = null;
        var trimmed = Draft.Body?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            ErrorMessage = "Reply text is required.";
            return;
        }
        if (trimmed.Length > 1000)
        {
            ErrorMessage = "Reply text must be 1000 characters or fewer.";
            return;
        }

        IsSubmitting = true;
        try
        {
            Draft.Body = trimmed;
            var response = await ReplyClient.CreateAsync(ParentPostId, Draft);
            await OnReplied.InvokeAsync(response);
            await CloseAsync();
        }
        catch (AccessTokenNotAvailableException ex)
        {
            ex.Redirect();
        }
        catch (HttpRequestException)
        {
            ErrorMessage = "Unable to create the reply right now.";
        }
        finally
        {
            IsSubmitting = false;
        }
    }

    private async Task CloseAsync()
    {
        if (IsSubmitting) return;
        Draft = new ReplyRequest();
        ErrorMessage = null;
        await OnClose.InvokeAsync();
    }

    private Task HandleOverlayClickAsync() => CloseAsync();
}
