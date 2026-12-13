using Microsoft.AspNetCore.Components;

namespace Sayyit.Web.Shared.Components;

public partial class SideSegmentedButton
{
    [Parameter, EditorRequired] public string Label { get; set; } = string.Empty;

    [Parameter, EditorRequired] public string FirstLabel { get; set; } = string.Empty;

    [Parameter, EditorRequired] public string SecondLabel { get; set; } = string.Empty;

    [Parameter, EditorRequired] public string ThirdLabel { get; set; } = string.Empty;

    [Parameter, EditorRequired] public int SelectedIndex { get; set; }

    [Parameter] public bool Disabled { get; set; }

    [Parameter] public EventCallback OnFirstSelected { get; set; }

    [Parameter] public EventCallback OnSecondSelected { get; set; }

    [Parameter] public EventCallback OnThirdSelected { get; set; }

    protected override void OnParametersSet()
    {
        if (SelectedIndex is < 0 or > 2)
        {
            throw new ArgumentOutOfRangeException(nameof(SelectedIndex));
        }
    }

    private string GetButtonClass(int index) =>
        index == SelectedIndex ? "side-segmented-button__part side-segmented-button__part--selected" : "side-segmented-button__part";

    private string GetAriaPressed(int index) => index == SelectedIndex ? "true" : "false";

    private Task SelectAsync(int index)
    {
        if (Disabled || index == SelectedIndex)
        {
            return Task.CompletedTask;
        }

        return index switch
        {
            0 => OnFirstSelected.InvokeAsync(),
            1 => OnSecondSelected.InvokeAsync(),
            2 => OnThirdSelected.InvokeAsync(),
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
    }
}
