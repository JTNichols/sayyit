using Microsoft.Extensions.Options;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Features.Posts.Votes;

public sealed class ScoringService(IOptions<ScoringOptions> options)
{
    public ScoringOptions Options { get; } = options.Value;

    public static decimal RoundScore(double value) => decimal.Round((decimal)value, 4, MidpointRounding.AwayFromZero);
    public static decimal RoundContribution(decimal value) => decimal.Round(value, 8, MidpointRounding.AwayFromZero);

    public decimal InitialScore(PostSide side) => PostScore(side, 0m);

    public decimal Response(decimal voterScore, short direction)
    {
        var beta = (decimal)Options.VoteWeight;
        return RoundContribution(direction * beta * voterScore);
    }

    public decimal PostScore(PostSide side, decimal sum) =>
        RoundScore(Math.Tanh(Options.PostSensitivityK * (double)((int)side + sum)));

    public decimal UserScore(decimal postSum, int postCount, decimal evidence, int voteCount)
    {
        var alpha = Options.VoteInfluenceOnUser;
        var count = postCount + alpha * voteCount;
        if (count == 0) return 0;
        var mean = ((double)postSum + alpha * (double)evidence) / count;
        return RoundScore((1 - Math.Exp(-Options.ConfidenceLambda * count)) * mean);
    }
}
