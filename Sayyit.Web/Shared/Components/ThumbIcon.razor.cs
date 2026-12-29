using Microsoft.AspNetCore.Components;

namespace Sayyit.Web.Shared.Components;

public partial class ThumbIcon
{
    [Parameter] public int Size { get; set; } = 20;

    [Parameter] public bool IsDown { get; set; }
}
