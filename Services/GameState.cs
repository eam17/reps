using System.Globalization;
using RepCity.Models;

namespace RepCity.Services;

/// <summary>App-wide state: the save file, the derived character sheet, and workout actions.</summary>
public sealed class GameState(StorageService storage)
{
    private Task? _loading;
    private CharacterSheet? _sheet;
    private DateOnly _sheetDay;

    public SaveData Data { get; private set; } = new();
    public bool Loaded { get; private set; }
    public bool HadUnreadableData => storage.HadUnreadableData;
    public event Action? Changed;

    /// <summary>Raised after a real data change was saved (not for in-progress workout saves). Sync listens to this.</summary>
    public event Action? Saved;

    public Profile? Profile => Data.Profile;

    public static DateOnly Today => DateOnly.FromDateTime(DateTime.Now);

    public CharacterSheet Sheet
    {
        get
        {
            var today = Today;
            if (_sheet is null || _sheetDay != today)
            {
                _sheet = Progression.Compute(Data.Sessions, Data.Profile ?? new Profile(), today);
                _sheetDay = today;
            }
            return _sheet;
        }
    }

    public Task LoadAsync() => _loading ??= LoadCore();

    private async Task LoadCore()
    {
        Data = await storage.LoadAsync();
        Loaded = true;
        _sheet = null;
        Changed?.Invoke();
    }

    public async Task SaveAsync()
    {
        _sheet = null;
        Data.UpdatedUtc = DateTime.UtcNow;
        await storage.SaveAsync(Data);
        Changed?.Invoke();
        Saved?.Invoke();
    }

    /// <summary>Swaps in merged data from sync, keeping this device's workout in progress.</summary>
    public async Task ReplaceFromSync(SaveData merged)
    {
        merged.Active = Data.Active;
        Data = merged;
        _sheet = null;
        await storage.SaveAsync(Data);
        Changed?.Invoke();
    }

    /// <summary>Saves the in-progress workout without recomputing stats.</summary>
    public Task SaveActiveAsync() => storage.SaveAsync(Data);

    // ── Profile ──────────────────────────────────────────────────────

    public async Task CreateProfile(string callsign, int push, int pull, int squat, int goal)
    {
        Data.Profile = new Profile
        {
            Callsign = string.IsNullOrWhiteSpace(callsign) ? "Rookie" : callsign.Trim(),
            WeeklyGoal = goal,
            CreatedOn = Today,
            ChainLevels = new()
            {
                [ExerciseLibrary.PushChain] = push,
                [ExerciseLibrary.PullChain] = pull,
                [ExerciseLibrary.SquatChain] = squat,
            }
        };
        await SaveAsync();
    }

    public Feel? CheckIn
    {
        get
        {
            if (Data.Profile is null) return null;
            return Data.Profile.CheckIns.TryGetValue(Fmt.Key(Today), out var feel) ? feel : null;
        }
    }

    public async Task SetCheckIn(Feel feel)
    {
        var p = Data.Profile!;
        p.CheckIns[Fmt.Key(Today)] = feel;
        var cutoff = Today.AddDays(-30);
        foreach (var key in p.CheckIns.Keys.ToList())
        {
            if (DateOnly.TryParseExact(key, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) && d < cutoff)
                p.CheckIns.Remove(key);
        }
        await SaveAsync();
    }

    public async Task SetChainLevel(string chain, int level)
    {
        Data.Profile!.ChainLevels[chain] = level;
        await SaveAsync();
    }

    // ── Planning ─────────────────────────────────────────────────────

    public DayPlan Plan(bool force = false) => Planner.Build(Data, Today, CheckIn, force);

    public PlannedExercise Suggest(ExerciseDef def) => Planner.Suggest(Data, Today, def);

    public IEnumerable<(Muscle Group, int? DaysSince, bool Ready, int ReadyIn)> Readiness()
    {
        foreach (var m in new[] { Muscle.Push, Muscle.Pull, Muscle.Legs, Muscle.Core })
        {
            DateOnly? last = Data.Sessions
                .Where(s => TrainingHistory.Trains(s, m))
                .Select(s => (DateOnly?)s.Date)
                .Max();
            int? days = last is null ? null : Dates.Between(last.Value, Today);
            int need = m == Muscle.Core ? 1 : 2;
            int readyIn = days is null ? 0 : Math.Max(0, need - days.Value);
            yield return (m, days, readyIn == 0, readyIn);
        }
    }

    // ── Workouts ─────────────────────────────────────────────────────

    public async Task StartWorkout(DayPlan plan)
    {
        Data.Active = new ActiveWorkout
        {
            Title = plan.Title + (plan.IsExpress ? " (Express)" : ""),
            Kind = plan.Kind,
            Heat = plan.Heat,
            Date = Today,
            StartedUtc = DateTime.UtcNow,
            Items = plan.Items.Select(i => new ActiveItem
            {
                ExerciseId = i.Def.Id,
                Sets = i.Sets,
                Target = i.Target,
                Note = i.Note,
                SetTargets = i.SetTargets?.ToList(),
                LastSetMax = i.LastSetMax,
                Tag = i.Tag,
                RestSeconds = i.RestSeconds,
            }).ToList()
        };
        await SaveAsync();
    }

    public async Task StartFreestyle()
    {
        Data.Active = new ActiveWorkout
        {
            Title = "Freestyle",
            Kind = PlanKind.Freestyle,
            Heat = 2,
            Date = Today,
            StartedUtc = DateTime.UtcNow,
        };
        await SaveAsync();
    }

    public async Task AbandonWorkout()
    {
        Data.Active = null;
        await SaveAsync();
    }

    public async Task<CompletionResult?> FinishWorkout(Effort effort)
    {
        var active = Data.Active;
        var profile = Data.Profile;
        if (active is null || profile is null) return null;

        var session = new WorkoutSession
        {
            Date = active.Date,
            Title = active.Title,
            Kind = active.Kind,
            Effort = effort,
            Minutes = Math.Max(1, (int)Math.Round((DateTime.UtcNow - active.StartedUtc).TotalMinutes)),
            PlannedSets = active.Items
                .Where(i => ExerciseLibrary.Find(i.ExerciseId)?.Measure != Measure.Minutes)
                .Sum(i => i.Sets),
            Exercises = active.Items
                .Where(i => i.Done.Count > 0)
                .Select(i => new ExerciseLog
                {
                    ExerciseId = i.ExerciseId,
                    Sets = i.Done.ToList(),
                    Tag = i.Tag,
                    Distance = i.Distance,
                    Resistance = i.Resistance,
                    Rpe = i.Rpe,
                })
                .ToList()
        };

        if (session.Exercises.Count == 0)
        {
            await AbandonWorkout();
            return null;
        }

        var before = Sheet;

        // Skill path level-ups: top of the rep range on 2+ sets (and every planned set, up to 3).
        var unlocks = new List<(ExerciseDef From, ExerciseDef To)>();
        if (effort != Effort.TooHard)
        {
            foreach (var item in active.Items.Where(i => i.Tag is null))
            {
                var def = ExerciseLibrary.Find(item.ExerciseId);
                if (def?.Chain is null || item.Done.Count == 0) continue;

                int topSets = item.Done.Count(v => v >= def.Max);
                bool maxed = topSets >= 2 && topSets >= Math.Min(item.Sets, 3);
                var path = ExerciseLibrary.ChainOf(def.Chain);
                int current = ExerciseLibrary.LevelOf(profile, def.Chain);

                if (maxed && def.Level >= current && def.Level < path.Count)
                {
                    profile.ChainLevels[def.Chain] = def.Level + 1;
                    unlocks.Add((def, path[def.Level]));
                }
            }
        }

        // Challenge progress
        var callouts = new List<Callout>();
        if (Data.Challenge is { } challenge)
        {
            foreach (var item in active.Items.Where(i => i.Tag is "challenge" or "challenge-test" && i.Done.Count > 0))
            {
                var outcome = ChallengeBook.Apply(challenge, item, session.Date, Data.ChallengeHistory);
                callouts.Add(new Callout(outcome.StageCleared ? "🏁" : "💯", outcome.Headline, outcome.Detail,
                    outcome.StageCleared ? "gold" : "teal"));
                if (outcome.StageCleared)
                {
                    var log = session.Exercises.FirstOrDefault(e => e.ExerciseId == item.ExerciseId && e.Tag == item.Tag);
                    if (log is not null) log.Tag = "challenge-clear";
                }
                if (outcome.Finished) Data.Challenge = null;
            }
        }

        Data.Sessions.Add(session);
        Data.Active = null;
        await SaveAsync();

        var result = CompletionResult.Diff(before, Sheet, session, unlocks);
        result.Callouts.AddRange(callouts);
        return result;
    }

    public async Task DeleteSession(string id)
    {
        Data.Sessions.RemoveAll(s => s.Id == id);
        if (!Data.DeletedSessionIds.Contains(id)) Data.DeletedSessionIds.Add(id);
        await SaveAsync();
    }

    // ── Fitness test ─────────────────────────────────────────────────

    public async Task<CompletionResult> SubmitTest(TestRun run, int bikeMinutes, int? bikeResistance, int? bikeRpe)
    {
        var profile = Data.Profile!;
        var before = Sheet;
        run.Date = Today;

        var session = new WorkoutSession
        {
            Date = Today,
            Title = "Proving Ground",
            Kind = PlanKind.Test,
            Effort = Effort.JustRight,
            Minutes = 30,
        };

        void Log(string exerciseId, double value) =>
            session.Exercises.Add(new ExerciseLog { ExerciseId = exerciseId, Sets = [(int)Math.Round(value)], Tag = null });

        if (run.Results.TryGetValue("push", out var push) && run.Variants.TryGetValue("push", out var pushId) && push > 0) Log(pushId, push);
        if (run.Results.TryGetValue("hang", out var hang) && hang > 0) Log("dead-hang", hang);
        if (run.Results.TryGetValue("squat", out var squat) && run.Variants.TryGetValue("squat", out var squatId) && squat > 0) Log(squatId, squat);
        if (run.Results.TryGetValue("plank", out var plank) && plank > 0) Log("plank", plank);
        if (run.Results.TryGetValue("bike", out var dist) && dist > 0)
        {
            session.Exercises.Add(new ExerciseLog
            {
                ExerciseId = "bike-test",
                Sets = [Math.Max(1, bikeMinutes)],
                Distance = dist,
                Resistance = bikeResistance,
                Rpe = bikeRpe,
            });
            if (bikeResistance is { } r) run.Results["bike-resistance"] = r;
        }

        var placements = TestBook.Place(run, profile);
        Data.Tests.Add(run);
        if (session.Exercises.Count > 0) Data.Sessions.Add(session);
        await SaveAsync();

        var result = CompletionResult.Diff(before, Sheet, session, [], "TEST COMPLETE");
        foreach (var p in placements)
            result.Callouts.Add(new Callout("🎯", "Placement", p, "teal"));
        foreach (var g in TestBook.Goals(Data))
            result.Callouts.Add(new Callout(g.Icon, "New 4-week goal", $"{g.Title}: {TestBook.Format(g.Baseline, g.Unit)} → {TestBook.Format(g.Target, g.Unit)}", "gold"));
        return result;
    }

    // ── Challenges ───────────────────────────────────────────────────

    public async Task StartChallenge(string id)
    {
        var def = ChallengeBook.Find(id);
        if (def is null || Data.Profile is null) return;
        Data.Challenge = new ChallengeState
        {
            Id = id,
            Stage = ChallengeBook.StartStage(def, Data.Profile),
            StartedOn = Today,
            NeedsTest = true,
        };
        await SaveAsync();
    }

    public async Task QuitChallenge()
    {
        Data.Challenge = null;
        await SaveAsync();
    }

    // ── Settings / backup ────────────────────────────────────────────

    public string ExportJson() => storage.Export(Data);

    public string ExportCsv() => StorageService.ExportCsv(Data);

    public Task<string?> ReadUnreadableAsync() => storage.ReadUnreadableAsync();

    public async Task MarkBackedUp()
    {
        if (Data.Profile is null) return;
        Data.Profile.LastBackupUtc = DateTime.UtcNow;
        await SaveAsync();
    }

    /// <summary>Set by the sync service: when this device last synced successfully.</summary>
    public DateTime? LastSyncUtc { get; set; }

    /// <summary>True when there's progress worth protecting and no backup or sync in the last week.</summary>
    public bool BackupDue
    {
        get
        {
            if (Data.Profile is not { } p || Data.Sessions.Count < 3) return false;
            var latest = new[] { p.LastBackupUtc, LastSyncUtc }.Max();
            return latest is null || (DateTime.UtcNow - latest.Value).TotalDays >= 7;
        }
    }

    public async Task<bool> ImportJson(string json)
    {
        var data = storage.Parse(json);
        if (data is null) return false;
        await storage.SnapshotAsync(Data, "before-import");
        Data = data;
        await SaveAsync();
        return true;
    }

    public async Task ResetAll()
    {
        await storage.SnapshotAsync(Data, "before-reset");
        Data = new SaveData();
        await SaveAsync();
    }
}
