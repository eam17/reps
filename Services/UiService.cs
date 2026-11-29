namespace RepCity.Services;

public sealed record Toast(int Id, string Title, string? Detail, string Tone);

/// <summary>GTA-style HUD notifications and the "Mission Passed" screen.</summary>
public sealed class UiService
{
    private int _nextId;

    public List<Toast> Toasts { get; } = new();
    public CompletionResult? Celebration { get; private set; }
    public event Action? Changed;

    public void Notify(string title, string? detail = null, string tone = "pink")
    {
        var toast = new Toast(++_nextId, title, detail, tone);
        Toasts.Add(toast);
        if (Toasts.Count > 3) Toasts.RemoveAt(0);
        Changed?.Invoke();
        _ = DismissLater(toast);
    }

    public void Celebrate(CompletionResult result)
    {
        Celebration = result;
        Changed?.Invoke();
    }

    public void EndCelebration()
    {
        Celebration = null;
        Changed?.Invoke();
    }

    private async Task DismissLater(Toast toast)
    {
        await Task.Delay(4200);
        if (Toasts.Remove(toast))
            Changed?.Invoke();
    }
}
