using System.Text.Json;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Microsoft.JSInterop;
using Sayyit.Contracts.Features.Posts;
using Sayyit.Web.Features.Feed.Services;
using Sayyit.Web.Features.User.Services;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Feed;

[AllowAnonymous]
public partial class Feed : IAsyncDisposable
{
    [Inject] private FeedService FeedService { get; set; } = default!;
    [Inject] private CurrentUserScoreClient CurrentUserScoreClient { get; set; } = default!;
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Inject] private ILogger<Feed> Logger { get; set; } = default!;

    private readonly CancellationTokenSource _cancellation = new();
    private readonly List<PostContract> Posts = [];
    private DotNetObjectReference<Feed>? _reference;
    private IJSObjectReference? _module;
    private IJSObjectReference? _observer;
    private ElementReference Sentinel;
    private long? _nextTicks;
    private long? _nextPostId;
    private bool _observeAfterRender;
    private bool _scrollError;
    private bool _disposed;
    private bool IsLoading { get; set; }
    private bool HasMore { get; set; } = true;
    private string? ErrorMessage { get; set; }
    private bool IsCreatePostFormOpen { get; set; }
    private bool IsLoadingScore { get; set; }
    private PostSide InitialPostSide { get; set; } = PostSide.Middle;
    private string? InitialSideWarning { get; set; }

    protected override Task OnInitializedAsync() => LoadMoreAsync();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!_observeAfterRender || _disposed || IsLoading || !HasMore || ErrorMessage is not null)
        {
            return;
        }

        _observeAfterRender = false;
        try
        {
            if (_module is null)
            {
                var module = await JS.InvokeAsync<IJSObjectReference>("import", "./js/feed-scroll.js");
                if (_disposed)
                {
                    await module.DisposeAsync();
                    return;
                }
                _module = module;
            }
            _reference ??= DotNetObjectReference.Create(this);
            if (_observer is null)
            {
                var observer = await _module.InvokeAsync<IJSObjectReference>("createObserver", _reference);
                if (_disposed)
                {
                    await observer.InvokeVoidAsync("disconnect");
                    await observer.DisposeAsync();
                    return;
                }
                _observer = observer;
            }
            if (!_disposed)
            {
                await _observer.InvokeVoidAsync("observe", Sentinel);
            }
        }
        catch (JSException)
        {
            if (!_disposed)
            {
                _scrollError = true;
                ErrorMessage = "Unable to enable automatic feed loading. Please retry.";
                await InvokeAsync(StateHasChanged);
            }
        }
    }

    [JSInvokable]
    public Task OnFeedVisibleAsync() => InvokeAsync(LoadMoreAsync);

    private Task RetryAsync()
    {
        if (!_scrollError) return LoadMoreAsync();

        _scrollError = false;
        ErrorMessage = null;
        _observeAfterRender = true;
        return Task.CompletedTask;
    }

    private async Task LoadMoreAsync()
    {
        if (IsLoading || !HasMore || _disposed) return;

        IsLoading = true;
        ErrorMessage = null;
        await InvokeAsync(StateHasChanged);
        try
        {
            var page = await FeedService.GetDefaultFeedAsync(_nextTicks, _nextPostId, _cancellation.Token);
            if (_disposed) return;
            Posts.AddRange(page.Posts);
            _nextTicks = page.NextCreatedUtcTicks is null
                ? null : long.Parse(page.NextCreatedUtcTicks, CultureInfo.InvariantCulture);
            _nextPostId = page.NextPostId is null
                ? null : long.Parse(page.NextPostId, CultureInfo.InvariantCulture);
            HasMore = _nextPostId.HasValue;
            _observeAfterRender = HasMore;
        }
        catch (OperationCanceledException) when (_disposed)
        {
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or TaskCanceledException)
        {
            ErrorMessage = "Unable to load the feed right now.";
        }
        finally
        {
            IsLoading = false;
            if (!_disposed) await InvokeAsync(StateHasChanged);
        }
    }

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

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _cancellation.Cancel();
        try
        {
            if (_observer is not null)
            {
                try
                {
                    await _observer.InvokeVoidAsync("disconnect");
                }
                finally
                {
                    await _observer.DisposeAsync();
                }
            }
        }
        catch (JSException ex)
        {
            Logger.LogWarning(ex, "Unable to dispose the feed scroll observer.");
        }
        try
        {
            if (_module is not null) await _module.DisposeAsync();
        }
        catch (JSException ex)
        {
            Logger.LogWarning(ex, "Unable to dispose the feed scroll module.");
        }
        _reference?.Dispose();
        _cancellation.Dispose();
    }
}
