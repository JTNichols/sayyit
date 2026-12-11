namespace Sayyit.Web.Shared.Layout;

public partial class MainLayout
{
    private bool isOverflowMenuOpen;

    private void ToggleOverflowMenu()
    {
        isOverflowMenuOpen = !isOverflowMenuOpen;
    }

    private void CloseOverflowMenu()
    {
        isOverflowMenuOpen = false;
    }
}
