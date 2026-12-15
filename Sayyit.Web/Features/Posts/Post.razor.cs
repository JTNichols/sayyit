using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Sayyit.Contracts.Features.Posts;
using Sayyit.Web.Features.Posts.Services;
using System.Globalization;
using System.Net;
using System.Text.Json;
using PostContract = Sayyit.Contracts.Features.Posts.Post;

namespace Sayyit.Web.Features.Posts
{
    public partial class Post
    {
        [Parameter, EditorRequired]
        public PostContract? PostModel { get; set; }

        [Parameter]
        public bool LinkToDetail { get; set; }

        [Inject] private VoteClient VoteClient { get; set; } = default!;
        [CascadingParameter] private Task<AuthenticationState> AuthenticationStateTask { get; set; } = default!;

        private VoteState? CurrentVote { get; set; }
        private bool IsAuthenticated { get; set; }
        private bool IsVoting { get; set; }
        private string? VoteError { get; set; }
        private long? LoadedPostId { get; set; }
        private Task<AuthenticationState>? LoadedAuthentication { get; set; }
        private long StateVersion { get; set; }

        protected override async Task OnParametersSetAsync()
        {
            if (PostModel is null)
            {
                StateVersion++;
                LoadedPostId = null;
                CurrentVote = null;
                IsVoting = false;
                return;
            }
            if (LoadedPostId == PostModel.PostId && LoadedAuthentication == AuthenticationStateTask) return;
            var version = ++StateVersion;
            var postId = PostModel.PostId;
            LoadedPostId = postId;
            LoadedAuthentication = AuthenticationStateTask;
            CurrentVote = null;
            VoteError = null;
            IsVoting = true;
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
            finally { if (version == StateVersion) IsVoting = false; }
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

        private static DateTime AsUtc(DateTime value) =>
            value.Kind switch
            {
                DateTimeKind.Utc => value,
                DateTimeKind.Local => value.ToUniversalTime(),
                _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
            };

        private static string ToLocalDisplay(DateTime value) =>
            AsUtc(value)
                .ToLocalTime()
                .ToString("g", CultureInfo.CurrentCulture);

        private static string ToUtcIso(DateTime value) =>
            AsUtc(value).ToString("O", CultureInfo.InvariantCulture);
    }
}
