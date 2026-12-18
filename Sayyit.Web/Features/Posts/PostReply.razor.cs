using Microsoft.AspNetCore.Components;
using Sayyit.Contracts.Features.Posts;

namespace Sayyit.Web.Features.Posts;

public partial class PostReply
{
    [Parameter, EditorRequired]
    public PostSummary Reply { get; set; } = default!;
}
