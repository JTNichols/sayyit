namespace Sayyit.Contracts.Features.Posts;

public sealed class CreatePostRequest
{
    public string Body { get; set; } = string.Empty;

    public PostSide Side { get; set; } = PostSide.Middle;
}
