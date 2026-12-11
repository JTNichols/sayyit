namespace Sayyit.Web.Features.Home;

public partial class Home
{
    private bool IsCreatePostFormOpen { get; set; }

    private void OpenCreatePostForm()
    {
        IsCreatePostFormOpen = true;
    }

    private void CloseCreatePostForm()
    {
        IsCreatePostFormOpen = false;
    }
}
