using Microsoft.JSInterop;

namespace RepCity.Services;

/// <summary>Haptics, sounds, screen wake lock and file download (wwwroot/js/app.js).</summary>
public sealed class DeviceService(IJSRuntime js)
{
    public Task Vibrate(int ms) => Safe("repcity.vibrate", ms);

    public Task UnlockAudio() => Safe("repcity.unlockAudio");

    public Task Beep(bool sound) => sound ? Safe("repcity.beep") : Task.CompletedTask;

    public Task RestDone(bool sound) => Safe("repcity.restDone", sound);

    public Task Jingle(bool sound) => sound ? Safe("repcity.jingle") : Task.CompletedTask;

    public Task WakeLock(bool on) => Safe("repcity.wakeLock", on);

    public async Task Download(string fileName, string text, string mime = "application/json") =>
        await js.InvokeVoidAsync("repcity.download", fileName, text, mime);

    /// <summary>Opens the phone's share sheet (Save to Files, Drive, email…) or falls back to a download. Returns "shared", "downloaded" or "cancelled".</summary>
    public async Task<string> ShareFile(string fileName, string text, string mime = "application/json")
    {
        try
        {
            return await js.InvokeAsync<string>("repcity.shareFile", fileName, text, mime);
        }
        catch
        {
            await Download(fileName, text, mime);
            return "downloaded";
        }
    }

    public Task Countdown(bool sound) => sound ? Safe("repcity.countdown") : Task.CompletedTask;

    public Task Go(bool sound) => Safe("repcity.go", sound);

    private async Task Safe(string fn, params object?[] args)
    {
        try
        {
            await js.InvokeVoidAsync(fn, args);
        }
        catch
        {
            // device features are nice-to-have; never crash a workout over them
        }
    }
}
