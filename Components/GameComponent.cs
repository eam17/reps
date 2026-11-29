using Microsoft.AspNetCore.Components;
using RepCity.Services;

namespace RepCity.Components;

/// <summary>Base for components that show game data: re-renders whenever the save changes.</summary>
public abstract class GameComponent : ComponentBase, IDisposable
{
    [Inject] protected GameState Game { get; set; } = default!;
    [Inject] protected UiService Ui { get; set; } = default!;
    [Inject] protected DeviceService Device { get; set; } = default!;
    [Inject] protected NavigationManager Nav { get; set; } = default!;

    protected override void OnInitialized() => Game.Changed += Refresh;

    private void Refresh() => _ = InvokeAsync(StateHasChanged);

    public virtual void Dispose()
    {
        Game.Changed -= Refresh;
        GC.SuppressFinalize(this);
    }
}
