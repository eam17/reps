using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using RepCity.Models;

namespace RepCity.Services;

/// <summary>
/// Persists everything to the browser's localStorage as JSON.
/// Built to survive app updates: unknown fields are ignored, unknown enum values fall back to defaults,
/// older save versions are snapshotted before being migrated, and unreadable data is never overwritten.
/// </summary>
public sealed class StorageService(IJSRuntime js)
{
    private const string Key = "repcity.save.v1";
    private const string CorruptKey = "repcity.save.unreadable";
    private const string SnapshotPrefix = "repcity.save.snapshot-";

    private static readonly JsonSerializerOptions Options = new()
    {
        Converters = { new LenientEnumConverterFactory() },
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        NumberHandling = JsonNumberHandling.AllowReadingFromString,
    };

    private static readonly JsonSerializerOptions Pretty = new(Options) { WriteIndented = true };

    /// <summary>Set when stored data couldn't be read; the raw text is kept under a separate key.</summary>
    public bool HadUnreadableData { get; private set; }

    public async Task<SaveData> LoadAsync()
    {
        string? json = null;
        try
        {
            json = await js.InvokeAsync<string?>("localStorage.getItem", Key);
            if (string.IsNullOrWhiteSpace(json)) return new SaveData();

            var data = Normalize(JsonSerializer.Deserialize<SaveData>(json, Options));
            if (data.Version < SaveData.CurrentVersion)
            {
                // keep the exact old save around before reshaping anything
                await js.InvokeVoidAsync("localStorage.setItem", SnapshotPrefix + data.Version, json);
                Migrate(data);
                await SaveAsync(data);
            }
            return data;
        }
        catch
        {
            // Never silently lose data: stash the unreadable copy before starting fresh.
            HadUnreadableData = true;
            if (!string.IsNullOrWhiteSpace(json))
                await js.InvokeVoidAsync("localStorage.setItem", CorruptKey, json);
            return new SaveData();
        }
    }

    public async Task<string?> ReadUnreadableAsync() =>
        await js.InvokeAsync<string?>("localStorage.getItem", CorruptKey);

    public async Task SaveAsync(SaveData data) =>
        await js.InvokeVoidAsync("localStorage.setItem", Key, JsonSerializer.Serialize(data, Options));

    public string Export(SaveData data) => JsonSerializer.Serialize(data, Pretty);

    /// <summary>Compact JSON used for syncing (deterministic, so identical data gives identical text).</summary>
    public static string Serialize(SaveData data) => JsonSerializer.Serialize(data, Options);

    public static SaveData? TryParse(string json)
    {
        try
        {
            var data = JsonSerializer.Deserialize<SaveData>(json, Options);
            if (data is null) return null;
            data = Normalize(data);
            if (data.Version < SaveData.CurrentVersion) Migrate(data);
            return data;
        }
        catch
        {
            return null;
        }
    }

    public async Task<string?> GetRawAsync(string key) => await js.InvokeAsync<string?>("localStorage.getItem", key);

    public async Task SetRawAsync(string key, string? value)
    {
        if (value is null) await js.InvokeVoidAsync("localStorage.removeItem", key);
        else await js.InvokeVoidAsync("localStorage.setItem", key, value);
    }

    public SaveData? Parse(string json)
    {
        try
        {
            var data = JsonSerializer.Deserialize<SaveData>(json, Options);
            if (data?.Profile is null) return null;
            data = Normalize(data);
            if (data.Version < SaveData.CurrentVersion) Migrate(data);
            return data;
        }
        catch
        {
            return null;
        }
    }

    public async Task SnapshotAsync(SaveData current, string label) =>
        await js.InvokeVoidAsync("localStorage.setItem", SnapshotPrefix + label, JsonSerializer.Serialize(current, Options));

    /// <summary>Workout log as CSV, one row per set — opens in Excel / Google Sheets.</summary>
    public static string ExportCsv(SaveData data)
    {
        var sb = new StringBuilder();
        sb.AppendLine("date,workout,effort,exercise,set,value,unit,distance,resistance,rpe,tag");
        foreach (var s in data.Sessions.OrderBy(s => s.Date))
        {
            foreach (var e in s.Exercises)
            {
                var def = ExerciseLibrary.Find(e.ExerciseId);
                for (int i = 0; i < e.Sets.Count; i++)
                {
                    sb.Append(Fmt.Key(s.Date)).Append(',')
                      .Append(Csv(s.Title)).Append(',')
                      .Append(s.Effort).Append(',')
                      .Append(Csv(def?.Name ?? e.ExerciseId)).Append(',')
                      .Append(i + 1).Append(',')
                      .Append(e.Sets[i]).Append(',')
                      .Append(def?.Unit ?? "").Append(',')
                      .Append(i == 0 && e.Distance is { } d ? d.ToString(CultureInfo.InvariantCulture) : "").Append(',')
                      .Append(i == 0 && e.Resistance is { } r ? r.ToString(CultureInfo.InvariantCulture) : "").Append(',')
                      .Append(i == 0 && e.Rpe is { } p ? p.ToString(CultureInfo.InvariantCulture) : "").Append(',')
                      .Append(e.Tag ?? "")
                      .AppendLine();
                }
            }
        }
        return sb.ToString();
    }

    private static string Csv(string value) =>
        value.Contains(',') || value.Contains('"') ? "\"" + value.Replace("\"", "\"\"") + "\"" : value;

    /// <summary>Upgrade steps between save versions. Add a step whenever CurrentVersion is bumped.</summary>
    private static void Migrate(SaveData data)
    {
        // v1 → v2: tests, challenges and bike fields were added (all optional, defaults are fine);
        // rest default went from 75s to 90s for heavier, lower-rep work.
        if (data.Version < 2 && data.Profile is { RestSeconds: 75 } p)
            p.RestSeconds = 90;

        data.Version = SaveData.CurrentVersion;
    }

    private static SaveData Normalize(SaveData? data)
    {
        data ??= new SaveData();
        data.Sessions ??= new();
        data.Tests ??= new();
        data.ChallengeHistory ??= new();
        data.DeletedSessionIds ??= new();
        foreach (var s in data.Sessions)
        {
            s.Exercises ??= new();
            foreach (var e in s.Exercises) e.Sets ??= new();
        }
        foreach (var t in data.Tests)
        {
            t.Results ??= new();
            t.Variants ??= new();
        }
        if (data.Challenge is not null)
        {
            data.Challenge.Log ??= new();
            if (ChallengeBook.Find(data.Challenge.Id) is null) data.Challenge = null;
        }
        if (data.Profile is not null)
        {
            data.Profile.ChainLevels ??= new();
            data.Profile.CheckIns ??= new();
            data.Profile.Callsign ??= "Rookie";
            data.Profile.DistanceUnit ??= "mi";
        }
        if (data.Active is not null)
        {
            data.Active.Items ??= new();
            foreach (var i in data.Active.Items) i.Done ??= new();
        }
        return data;
    }
}

/// <summary>Enums as strings; unknown names (from a future/older app version) fall back to the default instead of failing the whole load.</summary>
public sealed class LenientEnumConverterFactory : JsonConverterFactory
{
    public override bool CanConvert(Type typeToConvert) => typeToConvert.IsEnum;

    public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options) =>
        (JsonConverter)Activator.CreateInstance(typeof(LenientEnumConverter<>).MakeGenericType(typeToConvert))!;
}

public sealed class LenientEnumConverter<T> : JsonConverter<T> where T : struct, Enum
{
    public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && Enum.TryParse<T>(reader.GetString(), ignoreCase: true, out var parsed))
            return parsed;
        if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out var number))
            return (T)Enum.ToObject(typeof(T), number);
        return default;
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString());

    public override T ReadAsPropertyName(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) =>
        Enum.TryParse<T>(reader.GetString(), ignoreCase: true, out var parsed) ? parsed : default;

    public override void WriteAsPropertyName(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WritePropertyName(value.ToString());
}
