namespace Sayyit.Contracts.Features.Feed;

public static class FeedReplyPreview
{
    public const int BodyLimit = 100;

    public static string TruncateBody(string body)
    {
        if (body.Length <= BodyLimit)
        {
            return body;
        }

        var length = BodyLimit;
        if (char.IsHighSurrogate(body[length - 1]) && char.IsLowSurrogate(body[length]))
        {
            length--;
        }

        return body[..length].TrimEnd() + "...";
    }
}
