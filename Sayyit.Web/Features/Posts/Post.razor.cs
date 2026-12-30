using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Sayyit.Contracts.Features.Posts;
using Sayyit.Web.Features.Posts.Services;
using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Routing;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Posts
{
    public partial class Post : IDisposable
    {
        [Parameter, EditorRequired]
        public PostContract? PostModel { get; set; }

        [Parameter]
        public bool LinkToDetail { get; set; }

        [Parameter]
        public bool ShowReplies { get; set; } = true;

        [Parameter]
        public EventCallback<ReplyResponse> OnReplied { get; set; }

        [Inject] private VoteClient VoteClient { get; set; } = default!;
        [Inject] private ReplyClient ReplyClient { get; set; } = default!;
        [Inject] private NavigationManager Navigation { get; set; } = default!;
        [Inject] private ILogger<Post> Logger { get; set; } = default!;
        [CascadingParameter] private Task<AuthenticationState> AuthenticationStateTask { get; set; } = default!;

        private VoteState? CurrentVote { get; set; }
        private bool IsAuthenticated { get; set; }
        private bool IsVoting { get; set; }
        private string? VoteError { get; set; }
        private long? LoadedPostId { get; set; }
        private Task<AuthenticationState>? LoadedAuthentication { get; set; }
        private long StateVersion { get; set; }
        private bool IsReplyFormOpen { get; set; }
        private bool IsLoadingReplies { get; set; }
        private bool IsRetryingReplies { get; set; }
        private readonly List<PostSummary> Replies = [];
        private readonly List<PostSummary> RepliesCreatedDuringLoad = [];
        private long? LoadedRepliesPostId { get; set; }
        private CancellationTokenSource? ReplyLoadCancellation { get; set; }
        private bool IsDisposed { get; set; }

        protected override async Task OnParametersSetAsync()
        {
            if (PostModel is null)
            {
                CancelReplyLoad();
                LoadedRepliesPostId = null;
                Replies.Clear();
                RepliesCreatedDuringLoad.Clear();
                IsLoadingReplies = false;
                IsRetryingReplies = false;
                StateVersion++;
                LoadedPostId = null;
                CurrentVote = null;
                IsVoting = false;
                return;
            }

            var postId = PostModel.PostId;
            Task replyLoad = Task.CompletedTask;
            if (!ShowReplies)
            {
                CancelReplyLoad();
                LoadedRepliesPostId = null;
                Replies.Clear();
                RepliesCreatedDuringLoad.Clear();
                IsLoadingReplies = false;
                IsRetryingReplies = false;
            }
            else if (LoadedRepliesPostId != postId)
            {
                CancelReplyLoad();
                LoadedRepliesPostId = postId;
                Replies.Clear();
                RepliesCreatedDuringLoad.Clear();
                var cancellation = new CancellationTokenSource();
                ReplyLoadCancellation = cancellation;
                replyLoad = LoadRepliesAsync(postId, cancellation);
            }
            if (LoadedPostId == postId && LoadedAuthentication == AuthenticationStateTask)
            {
                await replyLoad;
                return;
            }

            var version = ++StateVersion;
            LoadedPostId = postId;
            LoadedAuthentication = AuthenticationStateTask;
            CurrentVote = null;
            VoteError = null;
            IsVoting = true;
            await Task.WhenAll(replyLoad, LoadVoteStateAsync(postId, version));
        }

        private async Task LoadVoteStateAsync(long postId, long version)
        {
            try
            {
                var authenticated = (await AuthenticationStateTask).User.Identity?.IsAuthenticated == true;
                if (version != StateVersion) return;
                IsAuthenticated = authenticated;
                if (!authenticated) return;
                var state = await VoteClient.GetVoteAsync(postId);
                if (version == StateVersion) ApplyVoteState(state);
            }
            catch (AccessTokenNotAvailableException ex) { if (version == StateVersion) ex.Redirect(); }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or TaskCanceledException)
            {
                if (version == StateVersion) VoteError = DescribeVoteError(ex);
            }
            finally
            {
                if (version == StateVersion && !IsDisposed)
                {
                    IsVoting = false;
                    await InvokeAsync(StateHasChanged);
                }
            }
        }

        private async Task OpenReplyAsync()
        {
            if (PostModel is null) return;
            var authenticated = (await AuthenticationStateTask).User.Identity?.IsAuthenticated == true;
            if (!authenticated)
            {
                Navigation.NavigateToLogin("authentication/login");
                return;
            }
            IsReplyFormOpen = true;
        }

        private void CloseReplyForm() => IsReplyFormOpen = false;

        private async Task LoadRepliesAsync(long postId, CancellationTokenSource cancellation)
        {
            IsLoadingReplies = true;
            IsRetryingReplies = false;
            var retryDelay = TimeSpan.FromSeconds(1);
            try
            {
                while (!cancellation.IsCancellationRequested)
                {
                    try
                    {
                        using var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellation.Token);
                        attempt.CancelAfter(TimeSpan.FromSeconds(30));
                        var page = await ReplyClient.GetRepliesAsync(postId, cancellationToken: attempt.Token);
                        if (cancellation.IsCancellationRequested) return;
                        if (page.Replies is null)
                            throw new InvalidDataException("The reply list was missing.");

                        var merged = RepliesCreatedDuringLoad
                            .Concat(page.Replies)
                            .DistinctBy(reply => reply.PostId)
                            .OrderByDescending(reply => reply.CreatedUtc)
                            .ThenByDescending(reply => reply.PostId)
                            .ToList();
                        Replies.Clear();
                        Replies.AddRange(merged);
                        RepliesCreatedDuringLoad.Clear();
                        IsLoadingReplies = false;
                        IsRetryingReplies = false;
                        await InvokeAsync(StateHasChanged);
                        return;
                    }
                    catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
                    {
                        return;
                    }
                    catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or OperationCanceledException)
                    {
                        Logger.LogWarning(ex, "Unable to load replies; retrying.");
                        IsLoadingReplies = false;
                        IsRetryingReplies = true;
                        await InvokeAsync(StateHasChanged);
                        await Task.Delay(retryDelay, cancellation.Token);
                        retryDelay = TimeSpan.FromSeconds(Math.Min(retryDelay.TotalSeconds * 2, 30));
                    }
                }
            }
            catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
            {
            }
            finally
            {
                if (ReferenceEquals(ReplyLoadCancellation, cancellation))
                    ReplyLoadCancellation = null;
                cancellation.Dispose();
            }
        }

        private void CancelReplyLoad()
        {
            ReplyLoadCancellation?.Cancel();
            ReplyLoadCancellation = null;
        }

        public void Dispose()
        {
            IsDisposed = true;
            StateVersion++;
            CancelReplyLoad();
        }

        private async Task HandleRepliedAsync(ReplyResponse response)
        {
            if (IsDisposed || PostModel is null || response.Reply.ParentPostId != PostModel.PostId) return;
            PostModel.LeftRightScore = response.UpdatedParentScore;
            if (!ShowReplies)
            {
                await OnReplied.InvokeAsync(response);
                return;
            }

            var reply = new PostSummary
            {
                PostId = response.Reply.PostId,
                ParentPostId = PostModel.PostId,
                AuthorDisplayName = response.Reply.AuthorDisplayName,
                Body = response.Reply.Body,
                Side = response.Reply.Side,
                CreatedUtc = response.Reply.CreatedUtc
            };
            Replies.RemoveAll(existing => existing.PostId == reply.PostId);
            Replies.Insert(0, reply);
            if (ReplyLoadCancellation is not null)
                RepliesCreatedDuringLoad.Add(reply);
            await InvokeAsync(StateHasChanged);
        }

        private async Task ReloadVoteAsync()
        {
            LoadedPostId = null;
            await OnParametersSetAsync();
        }

        private async Task VoteAsync(VoteDirection direction)
        {
            if (PostModel is null || CurrentVote is null || IsVoting || CurrentVote.IsOwnPost) return;
            IsVoting = true;
            VoteError = null;
            var version = StateVersion;
            var postId = PostModel.PostId;
            try
            {
                var state = await VoteClient.SetVoteAsync(postId, CurrentVote.Direction == direction ? null : direction);
                if (version == StateVersion) ApplyVoteState(state);
            }
            catch (AccessTokenNotAvailableException ex) { if (version == StateVersion) ex.Redirect(); }
            catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidDataException or TaskCanceledException)
            {
                if (version == StateVersion) VoteError = DescribeVoteError(ex);
            }
            finally { if (version == StateVersion) IsVoting = false; }
        }

        private void ApplyVoteState(VoteState state)
        {
            CurrentVote = state;
            if (PostModel is not null)
            {
                PostModel.LikeCount = state.LikeCount;
                PostModel.DislikeCount = state.DislikeCount;
                PostModel.LeftRightScore = state.LeftRightScore;
            }
        }

        private static string DescribeVoteError(Exception exception) => exception is HttpRequestException http
            ? http.StatusCode switch
            {
                HttpStatusCode.TooManyRequests => "Too many votes. Please wait and try again.",
                HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized => "You are not allowed to vote on this post.",
                HttpStatusCode.NotFound => "The post or your user profile was not found.",
                _ => "Unable to update voting right now."
            }
            : "Unable to update voting right now.";

        // Same Left/Center/Right thresholds as the post side rules in the readme.
        private static string ScoreClass(decimal score) => score switch
        {
            < -0.1m => "post--score-left",
            > 0.1m => "post--score-right",
            _ => "post--score-center"
        };

        // Truncates rather than rounds, so 999,999 shows as 999K instead of 1000K.
        private static string FormatCount(int count)
        {
            var (unit, suffix) = count switch
            {
                >= 1_000_000_000 => (1_000_000_000, "B"),
                >= 1_000_000 => (1_000_000, "M"),
                >= 1_000 => (1_000, "K"),
                _ => (1, "")
            };
            var whole = count / unit;
            var value = unit > 1 && whole < 10 ? count / (unit / 10) / 10m : whole;
            return value.ToString("0.#", CultureInfo.CurrentCulture) + suffix;
        }

        private static DateTime AsUtc(DateTime value) =>
            value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Local => value.ToUniversalTime(),
                _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
            };

        private static string ToRelativeTime(DateTime value)
        {
            var elapsed = DateTime.UtcNow - AsUtc(value);
            if (elapsed < TimeSpan.Zero)
            {
                elapsed = TimeSpan.Zero;
            }

            if (elapsed < TimeSpan.FromMinutes(1))
            {
                return $"{Math.Round(elapsed.TotalSeconds, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)}s";
            }

            if (elapsed < TimeSpan.FromHours(1))
            {
                return $"{Math.Round(elapsed.TotalMinutes, MidpointRounding.AwayFromZero).ToString(CultureInfo.InvariantCulture)}m";
            }

            var (valueInUnits, suffix) = elapsed switch
            {
                _ when elapsed < TimeSpan.FromDays(1) => (elapsed.TotalHours, "h"),
                _ when elapsed < TimeSpan.FromDays(30) => (elapsed.TotalDays, "d"),
                _ when elapsed < TimeSpan.FromDays(365) => (elapsed.TotalDays / 7, "w"),
                _ => (elapsed.TotalDays / 365, "y")
            };

            return $"{valueInUnits.ToString("0.#", CultureInfo.InvariantCulture)}{suffix}";
        }

        private static string ToUtcIso(DateTime value) =>
            AsUtc(value).ToString("O", CultureInfo.InvariantCulture);
    }
}
