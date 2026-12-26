namespace Sayyit.API.Features.Confidence;

/// <summary>
/// Settings for the Confidence (C) score, bound from the "Confidence" configuration section.
/// <para>
/// Overall equation (C is always between 0 and 1):
/// <c>C = WEmail*E_mail + WPhone*E_phone + WA*A + WP*P + WR*R</c>
/// </para>
/// <para>
/// where E_mail and E_phone are 0 or 1 (verified or not), and the other components are each
/// in [0, 1] and use a saturating curve, <c>1 - exp(-x / Tau)</c>:
/// <c>A = 1 - exp(-d / TauA)</c>, <c>P = 1 - exp(-p / TauP)</c>, <c>R = 1 - exp(-r / TauR)</c>.
/// </para>
/// <para>
/// d = distinct UTC days with a login and a read, p = distinct UTC days with a qualifying post,
/// r = sum of the previous-snapshot C of distinct other users who responded within
/// <see cref="RollingWindowDays"/> (with <see cref="PairDiscount"/> applied to mutual responders).
/// Only activity on or after the user's BanResetUtc is counted.
/// </para>
/// <para>The five weights must sum to 1.0, so that C stays within [0, 1].</para>
/// </summary>
public sealed class ConfidenceOptions
{
    public const string SectionName = "Confidence";

    public double WEmail { get; set; } = 0.05;
    public double WPhone { get; set; } = 0.25;
    public double WA { get; set; } = 0.15;
    public double WP { get; set; } = 0.20;
    public double WR { get; set; } = 0.35;
    public double TauA { get; set; } = 180;
    public double TauP { get; set; } = 100;
    public double TauR { get; set; } = 10;
    public int MinPostLength { get; set; } = 20;
    public int RollingWindowDays { get; set; } = 30;
    public double PairDiscount { get; set; } = 0.5;
    public TimeSpan RunTimeUtc { get; set; } = new(3, 0, 0);
    public int BatchSize { get; set; } = 500;

    public bool IsValid()
    {
        var weights = new[] { WEmail, WPhone, WA, WP, WR };
        return weights.All(double.IsFinite) &&
               weights.All(weight => weight is >= 0 and <= 1) &&
               Math.Abs(weights.Sum() - 1.0) < 0.000001 &&
               new[] { TauA, TauP, TauR }.All(value => double.IsFinite(value) && value > 0) &&
               MinPostLength >= 1 && RollingWindowDays > 0 &&
               double.IsFinite(PairDiscount) && PairDiscount is >= 0 and <= 1 &&
               BatchSize > 0 && RunTimeUtc >= TimeSpan.Zero && RunTimeUtc < TimeSpan.FromDays(1);
    }
}
