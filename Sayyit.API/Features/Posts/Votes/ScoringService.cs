using Microsoft.Extensions.Options;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.API.Features.Posts.Votes;

public sealed class ScoringService(IOptions<ScoringOptions> options)
{
    public ScoringOptions Options { get; } = options.Value;

    public static decimal RoundScore(double value) => decimal.Round((decimal)value, 4, MidpointRounding.AwayFromZero);
    public static decimal RoundContribution(decimal value) => decimal.Round(value, 8, MidpointRounding.AwayFromZero);

    public decimal InitialScore(PostSide side) => RoundScore((int)side * Options.InitialPostLean);

    public decimal Response(PostSide side, decimal voterScore, short direction)
    {
        var effective = voterScore == 0 ? (int)side * (decimal)Options.NeutralVoterConfidence : voterScore;
        var beta = (decimal)Options.VoteConfidenceWeight;
        return RoundContribution(direction * Math.Sign(effective) * (1 - beta + beta * Math.Abs(effective)));
    }

    public decimal PostScore(PostSide side, decimal sum, int count) => count == 0
        ? InitialScore(side)
        : RoundScore(Math.Tanh(Options.PostSensitivityK * (double)(sum / count)));

    public decimal UserScore(decimal postSum, int postCount, decimal evidence, int voteCount)
    {
        var alpha = Options.VoteInfluenceOnUser;
        var count = postCount + alpha * voteCount;
        if (count == 0) return 0;
        var mean = ((double)postSum + alpha * (double)evidence) / count;
        return RoundScore((1 - Math.Exp(-Options.ConfidenceLambda * count)) * mean);
    }
}
