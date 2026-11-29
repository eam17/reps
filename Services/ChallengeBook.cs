using RepCity.Models;

namespace RepCity.Services;

public sealed record ChallengeStage(string ExerciseId, int Goal);

public sealed record ChallengeDef(
    string Id,
    string Name,
    string Tagline,
    string Icon,
    Muscle Group,
    IReadOnlyList<ChallengeStage> Stages,
    int RecoveryDays = 2,
    int RestSeconds = 60,
    bool ReplacesMain = true);

/// <summary>What the coach should do with the challenge today.</summary>
public sealed record ChallengeSession(ChallengeDef Def, ExerciseDef Exercise, bool IsTest, List<int> Targets, string Label);

/// <summary>What happened to the challenge after a workout.</summary>
public sealed record ChallengeOutcome(string Headline, string Detail, bool StageCleared, bool Finished);

/// <summary>
/// "100 pushups" style programs: test your max → 5 climbing sets every other day (last set = max effort)
/// → retest after 6 sessions. Miss the targets and you repeat that session. Hit the stage goal on a test
/// and you graduate to the next stage (e.g. knee pushups → full pushups).
/// </summary>
public static class ChallengeBook
{
    public const int SessionsPerBlock = 6;
    public const int SetsPerDay = 5;

    public static readonly IReadOnlyList<ChallengeDef> All =
    [
        new("pushups-100", "100 Pushups", "The classic. Knee pushups to 50, then full pushups to 100.", "💯", Muscle.Push,
            [new("incline-pushup", 40), new("knee-pushup", 50), new("pushup", 100)]),
        new("squats-100", "100 Squats", "100 bodyweight squats in a row. Legs and lungs. Done as a finisher, so your heavy squats stay.", "🦵", Muscle.Legs,
            [new("bw-squat", 100)], ReplacesMain: false),
        new("hang-120", "2-Minute Hang", "Hang from the bar for 2 minutes. Monster grip = easier pullups. Done as a finisher.", "🐒", Muscle.Pull,
            [new("dead-hang", 120)], ReplacesMain: false),
        new("plank-180", "3-Minute Plank", "Hold a plank for 3 minutes straight.", "🧱", Muscle.Core,
            [new("plank", 180)], RecoveryDays: 1),
    ];

    // Set multipliers for the three sessions of each week (last value = minimum for the max set).
    private static readonly double[][] DayPattern =
    [
        [0.55, 0.65, 0.50, 0.50, 0.70],
        [0.60, 0.70, 0.55, 0.55, 0.75],
        [0.65, 0.75, 0.60, 0.60, 0.80],
    ];

    public static ChallengeDef? Find(string id) => All.FirstOrDefault(c => c.Id == id);

    /// <summary>Default starting stage: the pushup challenge starts on the rung you're on.</summary>
    public static int StartStage(ChallengeDef def, Profile profile)
    {
        if (def.Id != "pushups-100") return 0;
        int level = ExerciseLibrary.LevelOf(profile, ExerciseLibrary.PushChain);
        return level <= 2 ? 0 : level <= 4 ? 1 : 2;
    }

    public static ChallengeSession? Today(ChallengeState state)
    {
        var def = Find(state.Id);
        if (def is null) return null;
        var stage = def.Stages[Math.Clamp(state.Stage, 0, def.Stages.Count - 1)];
        var exercise = ExerciseLibrary.Find(stage.ExerciseId);
        if (exercise is null) return null;

        if (state.NeedsTest || state.WorkingMax <= 0)
        {
            return new ChallengeSession(def, exercise, true, [Math.Max(1, state.WorkingMax)],
                state.WorkingMax <= 0 ? "Test day · find your max" : "Test day · beat your max");
        }

        int week = state.Session / 3;
        int day = state.Session % 3;
        double boost = 1 + 0.15 * week;
        var targets = DayPattern[day]
            .Select(m => RoundFor(exercise, state.WorkingMax * m * boost))
            .ToList();
        return new ChallengeSession(def, exercise, false, targets, $"Day {state.Session + 1} of {SessionsPerBlock} · then retest");
    }

    public static PlannedExercise Plan(ChallengeSession s) => new()
    {
        Def = s.Exercise,
        Sets = s.IsTest ? 1 : SetsPerDay,
        Target = s.Targets[^1],
        SetTargets = s.IsTest ? null : s.Targets,
        LastSetMax = true,
        Tag = s.IsTest ? "challenge-test" : "challenge",
        RestSeconds = s.Def.RestSeconds,
        Note = $"{s.Def.Icon} {s.Def.Name} — {s.Label}"
    };

    /// <summary>Applies a finished challenge item to the state.</summary>
    public static ChallengeOutcome Apply(ChallengeState state, ActiveItem item, DateOnly date, List<ChallengeRecord> history)
    {
        var def = Find(state.Id)!;
        var stage = def.Stages[Math.Clamp(state.Stage, 0, def.Stages.Count - 1)];
        var exercise = ExerciseLibrary.Get(stage.ExerciseId);
        int best = item.Done.Count > 0 ? item.Done.Max() : 0;

        if (item.Tag == "challenge-test")
        {
            state.Log.Add(new ChallengeEntry { Date = date, Kind = "test", Stage = state.Stage, Session = 0, Value = best, Passed = true });
            int previous = state.WorkingMax;
            state.WorkingMax = Math.Max(1, best);
            state.NeedsTest = false;
            state.Session = 0;

            if (best >= stage.Goal)
            {
                history.Add(new ChallengeRecord { ChallengeId = def.Id, ExerciseId = exercise.Id, Goal = stage.Goal, CompletedOn = date });
                if (state.Stage + 1 < def.Stages.Count)
                {
                    state.Stage++;
                    state.WorkingMax = 0;
                    state.NeedsTest = true;
                    var next = ExerciseLibrary.Get(def.Stages[state.Stage].ExerciseId);
                    return new ChallengeOutcome($"{def.Name}: stage cleared!",
                        $"{exercise.Format(best)} of {exercise.Name}. Next stage: {next.Name} — starts with a test.", true, false);
                }
                return new ChallengeOutcome($"{def.Name}: COMPLETE!", $"{exercise.Format(best)} in one go. Legendary.", true, true);
            }

            string delta = previous > 0 ? $" ({(best - previous >= 0 ? "+" : "")}{best - previous} since last test)" : "";
            return new ChallengeOutcome($"{def.Name}: new max {exercise.Format(best)}{delta}",
                $"Next {SessionsPerBlock} sessions are built from it. Goal: {exercise.Format(stage.Goal)}.", false, false);
        }

        // regular challenge day
        bool allSets = item.Done.Count >= SetsPerDay;
        bool passed = allSets && item.Done.Select((v, i) => v >= item.TargetFor(i)).All(ok => ok);
        state.Log.Add(new ChallengeEntry { Date = date, Kind = "day", Stage = state.Stage, Session = state.Session, Value = item.Done.Sum(), Passed = passed });

        if (item.Done.Count > 0 && item.Done[^1] > state.WorkingMax)
            state.WorkingMax = item.Done[^1]; // a max set that beats the test raises future targets

        if (!passed)
            return new ChallengeOutcome($"{def.Name}: repeat this day",
                "You didn't hit every target, so next time you'll do this session again. That's how the program works — no penalty.", false, false);

        state.Session++;
        if (state.Session >= SessionsPerBlock)
        {
            state.Session = 0;
            state.NeedsTest = true;
            return new ChallengeOutcome($"{def.Name}: block complete!", "Next challenge session is a retest. Go set a new max.", false, false);
        }
        return new ChallengeOutcome($"{def.Name}: day passed",
            $"Next: day {state.Session + 1} of {SessionsPerBlock}.", false, false);
    }

    public static int Total(ChallengeState state)
    {
        var def = Find(state.Id);
        return def is null ? 0 : def.Stages[Math.Clamp(state.Stage, 0, def.Stages.Count - 1)].Goal;
    }

    private static int RoundFor(ExerciseDef e, double value)
    {
        if (e.Measure == Measure.Seconds)
            return Math.Max(5, (int)(Math.Round(value / 5.0) * 5));
        return Math.Max(1, (int)Math.Round(value));
    }
}
