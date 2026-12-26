namespace Sayyit.API.Features.Confidence;

public sealed record ConfidenceComponents(decimal EMail, decimal Phone, decimal A, decimal P, decimal R, decimal C);

public interface IConfidenceCalculator
{
    ConfidenceComponents Calculate(bool emailVerified, bool phoneVerified, int activityDays, int postDays, decimal responderWeight);
}

public sealed class ConfidenceCalculator(Microsoft.Extensions.Options.IOptions<ConfidenceOptions> options) : IConfidenceCalculator
{
    private readonly ConfidenceOptions _options = options.Value;

    public ConfidenceComponents Calculate(bool emailVerified, bool phoneVerified, int activityDays, int postDays, decimal responderWeight)
    {
        var email = emailVerified ? 1m : 0m;
        var phone = phoneVerified ? 1m : 0m;
        var activity = ActivityComponent(activityDays, _options.TauA);
        var posts = ActivityComponent(postDays, _options.TauP);
        var responses = ActivityComponent((double)responderWeight, _options.TauR);

        var c = (decimal)_options.WEmail * email
              + (decimal)_options.WPhone * phone
              + (decimal)_options.WA * activity
              + (decimal)_options.WP * posts
              + (decimal)_options.WR * responses;

        c = Math.Clamp(c, 0m, 1m);
        return new ConfidenceComponents(email, phone, Round(activity), Round(posts), Round(responses), Round(c));
    }

    private static decimal ActivityComponent(double count, double tau)
    {
        if (count <= 0 || tau <= 0)
        {
            return 0m;
        }

        var value = 1.0 - Math.Exp(-count / tau);
        return (decimal)Math.Clamp(value, 0.0, 1.0);
    }

    private static decimal Round(decimal value) => decimal.Round(value, 4, MidpointRounding.AwayFromZero);
}
