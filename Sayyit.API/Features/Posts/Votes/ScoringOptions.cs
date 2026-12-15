namespace Sayyit.API.Features.Posts.Votes;

public sealed class ScoringOptions
{
    public double PostSensitivityK { get; set; } = 0.1;
    public double ConfidenceLambda { get; set; } = 0.1;
    public double VoteInfluenceOnUser { get; set; } = 0.2;
    public double VoteConfidenceWeight { get; set; } = 0.5;
    public double InitialPostLean { get; set; } = 0.1;
    public double NeutralVoterConfidence { get; set; } = 0.1;

    public bool IsValid() =>
        double.IsFinite(PostSensitivityK) && PostSensitivityK >= 0 &&
        double.IsFinite(ConfidenceLambda) && ConfidenceLambda >= 0 &&
        double.IsFinite(VoteInfluenceOnUser) && VoteInfluenceOnUser is >= 0 and <= 1000000 &&
        double.IsFinite(VoteConfidenceWeight) && VoteConfidenceWeight is >= 0 and <= 1 &&
        double.IsFinite(InitialPostLean) && InitialPostLean is > 0 and <= 1 &&
        double.IsFinite(NeutralVoterConfidence) && NeutralVoterConfidence is > 0 and <= 1;
}
