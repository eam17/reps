using System.Text.Json.Serialization;

namespace RepCity.Models;

/// <summary>
/// Everything that gets persisted to localStorage (and exported as a backup).
/// Rules for future changes so old saves keep loading:
///  • only ADD properties (give them defaults); never rename or remove
///  • never rename exercise ids or enum values (unknown ones are tolerated, but their history is ignored)
///  • bump CurrentVersion and add a step in StorageService.Migrate when data needs reshaping
/// </summary>
public sealed class SaveData
{
    public const int CurrentVersion = 2;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>Last time this data was changed (used to pick the newer profile when syncing devices).</summary>
    public DateTime? UpdatedUtc { get; set; }

    public Profile? Profile { get; set; }
    public List<WorkoutSession> Sessions { get; set; } = new();
    public List<TestRun> Tests { get; set; } = new();
    public ChallengeState? Challenge { get; set; }
    public List<ChallengeRecord> ChallengeHistory { get; set; } = new();

    /// <summary>Ids of deleted workouts, so a delete on one device isn't undone by another device's copy.</summary>
    public List<string> DeletedSessionIds { get; set; } = new();

    /// <summary>The workout in progress on this device. Never synced.</summary>
    public ActiveWorkout? Active { get; set; }

    /// <summary>Copy without the device-local workout in progress (what gets synced).</summary>
    public SaveData ForSync() => new()
    {
        Version = Version,
        UpdatedUtc = UpdatedUtc,
        Profile = Profile,
        Sessions = Sessions,
        Tests = Tests,
        Challenge = Challenge,
        ChallengeHistory = ChallengeHistory,
        DeletedSessionIds = DeletedSessionIds,
        Active = null
    };
}

public sealed class Profile
{
    public string Callsign { get; set; } = "Rookie";
    public int WeeklyGoal { get; set; } = 3;
    public int RestSeconds { get; set; } = 90;
    public bool Sound { get; set; } = true;
    public string DistanceUnit { get; set; } = "mi";
    public DateOnly CreatedOn { get; set; }
    public DateTime? LastBackupUtc { get; set; }

    /// <summary>Current level on each skill path (chain id → level).</summary>
    public Dictionary<string, int> ChainLevels { get; set; } = new();

    /// <summary>Daily check-ins keyed by yyyy-MM-dd.</summary>
    public Dictionary<string, Feel> CheckIns { get; set; } = new();
}

public sealed class WorkoutSession
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateOnly Date { get; set; }
    public string Title { get; set; } = "";
    public PlanKind Kind { get; set; }
    public Effort Effort { get; set; } = Effort.JustRight;
    public int Minutes { get; set; }

    /// <summary>Number of non-cardio sets that were planned (for the completion bonus).</summary>
    public int PlannedSets { get; set; }

    public List<ExerciseLog> Exercises { get; set; } = new();
}

public sealed class ExerciseLog
{
    public string ExerciseId { get; set; } = "";

    /// <summary>One value per set: reps, seconds or minutes depending on the exercise.</summary>
    public List<int> Sets { get; set; } = new();

    /// <summary>"challenge", "challenge-test" or "challenge-clear" for challenge work.</summary>
    public string? Tag { get; set; }

    // Bike extras (all optional — whatever the bike's display shows)
    public double? Distance { get; set; }
    public int? Resistance { get; set; }
    public int? Rpe { get; set; }
}

/// <summary>A fitness test. Results are keyed by TestBook test id.</summary>
public sealed class TestRun
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateOnly Date { get; set; }
    public Dictionary<string, double> Results { get; set; } = new();

    /// <summary>Which exercise was used for variant-based tests (e.g. "push" → "knee-pushup").</summary>
    public Dictionary<string, string> Variants { get; set; } = new();
}

/// <summary>An in-progress challenge (100 pushups style).</summary>
public sealed class ChallengeState
{
    public string Id { get; set; } = "";
    public int Stage { get; set; }
    public DateOnly StartedOn { get; set; }

    /// <summary>Best single set from the last test (or a max set that beat it).</summary>
    public int WorkingMax { get; set; }

    /// <summary>0–5 within the current two-week block.</summary>
    public int Session { get; set; }

    public bool NeedsTest { get; set; } = true;
    public List<ChallengeEntry> Log { get; set; } = new();
}

public sealed class ChallengeEntry
{
    public DateOnly Date { get; set; }
    public string Kind { get; set; } = "day"; // "day" | "test"
    public int Stage { get; set; }
    public int Session { get; set; }
    public int Value { get; set; }
    public bool Passed { get; set; }
}

public sealed class ChallengeRecord
{
    public string ChallengeId { get; set; } = "";
    public string ExerciseId { get; set; } = "";
    public int Goal { get; set; }
    public DateOnly CompletedOn { get; set; }
}

/// <summary>A workout in progress. Saved after every set so a refresh never loses it.</summary>
public sealed class ActiveWorkout
{
    public string Title { get; set; } = "";
    public PlanKind Kind { get; set; }
    public int Heat { get; set; }
    public DateOnly Date { get; set; }
    public DateTime StartedUtc { get; set; }
    public int Current { get; set; }
    public List<ActiveItem> Items { get; set; } = new();
}

public sealed class ActiveItem
{
    public string ExerciseId { get; set; } = "";
    public int Sets { get; set; }
    public int Target { get; set; }
    public string? Note { get; set; }
    public List<int> Done { get; set; } = new();
    public bool Skipped { get; set; }

    /// <summary>Per-set targets (challenge days). When set, overrides Target per set.</summary>
    public List<int>? SetTargets { get; set; }

    /// <summary>The last set is "max effort, at least the target".</summary>
    public bool LastSetMax { get; set; }

    public string? Tag { get; set; }
    public int? RestSeconds { get; set; }

    public double? Distance { get; set; }
    public int? Resistance { get; set; }
    public int? Rpe { get; set; }

    [JsonIgnore]
    public bool Finished => Skipped || Done.Count >= Sets;

    public int TargetFor(int setIndex) =>
        SetTargets is { Count: > 0 } t ? t[Math.Clamp(setIndex, 0, t.Count - 1)] : Target;

    public bool IsMaxSet(int setIndex) => LastSetMax && setIndex == Sets - 1;
}
