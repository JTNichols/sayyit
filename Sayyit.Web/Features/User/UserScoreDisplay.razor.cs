using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.WebAssembly.Authentication;
using Sayyit.Web.Features.User.Services;

namespace Sayyit.Web.Features.User;

public partial class UserScoreDisplay : IAsyncDisposable
{
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromSeconds(30);
    private readonly CancellationTokenSource _lifetime = new();
    private Task? _refreshTask;

    [Inject] private CurrentUserScoreClient ScoreClient { get; set; } = default!;
    [Inject] private ILogger<UserScoreDisplay> Logger { get; set; } = default!;

    private decimal? Score { get; set; }

    protected override void OnInitialized()
    {
        _refreshTask = RefreshPeriodicallyAsync(_lifetime.Token);
    }

    private async Task RefreshPeriodicallyAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(RefreshInterval);
        try
        {
            do
            {
                try
                {
                    var score = await ScoreClient.GetScoreAsync(cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    Score = score;
                    await InvokeAsync(StateHasChanged);
                }
                catch (Exception ex) when (
                    ex is AccessTokenNotAvailableException or HttpRequestException or JsonException or InvalidDataException or OperationCanceledException)
                {
                    if (cancellationToken.IsCancellationRequested)
                    {
                        return;
                    }

                    Logger.LogWarning("Unable to refresh the current user score ({ErrorType}).", ex.GetType().Name);
                }
            }
            while (await timer.WaitForNextTickAsync(cancellationToken));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private static string ScoreClass(decimal score) => score switch
    {
        < 0 => "user-score__left",
        > 0 => "user-score__right",
        _ => "user-score__center"
    };

    private static string FormatScore(decimal score)
    {
        var percentage = Math.Abs(score * 100m).ToString("0.#", CultureInfo.CurrentCulture);
        var side = score switch
        {
            < 0 => "Left",
            > 0 => "Right",
            _ => "Center"
        };
        return $"{percentage}% {side}";
    }

    public async ValueTask DisposeAsync()
    {
        _lifetime.Cancel();
        if (_refreshTask is not null)
        {
            await _refreshTask;
        }
        _lifetime.Dispose();
    }
}
