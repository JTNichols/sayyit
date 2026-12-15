using Microsoft.AspNetCore.Components;

namespace Sayyit.Web.Features.Home;

public partial class Home
{
    [Inject] private NavigationManager Navigation { get; set; } = default!;

    protected override void OnInitialized() => Navigation.NavigateTo("/feed", replace: true);
}
