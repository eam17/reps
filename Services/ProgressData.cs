using RepCity.Models;

namespace RepCity.Services;

public sealed record ChartPoint(DateOnly Date, double Value, string? Note = null);

public sealed record Metric(
    string Id,
    string Group,
    string Name,
    string Unit,
    IReadOnlyList<ChartPoint> Points,
    string Tone,
    double? Goal = null,
    string? GoalLabel = null,
    bool ZeroBased = true,
    int Decimals = 0);

public sealed record Bar(string Label, double Value, bool Current);

/// <summary>Builds chartable series from the workout log, tests and XP.</summary>
public static class ProgressData
{
    public static List<Metric> Metrics(SaveData data, CharacterSheet sheet)
    {
        var metrics = new List<Metric>();
        var sessions = data.Sessions.Where(s => s.Exercises.Any(e => e.Sets.Count > 0)).OrderBy(s => s.Date).ToList();
        string unit = data.Profile?.DistanceUnit ?? "mi";

        // Exercises: best set per workout day
        var byExercise = sessions
            .SelectMany(s => s.Exercises.Where(e => e.Sets.Count > 0).Select(e => (s.Date, Log: e)))
            .GroupBy(x => x.Log.ExerciseId);

        foreach (var group in byExercise)
        {
            var def = ExerciseLibrary.Find(group.Key);
            if (def is null || def.Warmup || ExerciseLibrary.IsBike(def)) continue;
            var points = group
                .GroupBy(x => x.Date)
                .Select(g => new ChartPoint(g.Key, g.Max(x => x.Log.Sets.Max()),
                    g.Any(x => x.Log.Tag is not null) ? "challenge" : null))
                .OrderBy(p => p.Date)
                .ToList();
            string chainNote = def.Chain is not null ? $" · {ExerciseLibrary.ChainName(def.Chain)}" : "";
            metrics.Add(new Metric($"ex:{def.Id}", "Exercises (best set per workout)", def.Name + chainNote,
                def.Unit + (def.PerSide ? "/side" : ""), points, "pink",
                Goal: def.Chain is not null ? def.Max : null,
                GoalLabel: def.Chain is not null ? "next rung" : null));
        }

        // Bike: average speed per ride (rides with distance), split by ride type
        var rides = sessions
            .SelectMany(s => s.Exercises.Select(e => (s.Date, Log: e)))
            .Where(x => x.Log.Distance is > 0 && x.Log.Sets.Sum() > 0
                        && ExerciseLibrary.Find(x.Log.ExerciseId) is { Group: Muscle.Cardio, Warmup: false })
            .ToList();
        foreach (var type in rides.GroupBy(x => x.Log.ExerciseId))
        {
            var def = ExerciseLibrary.Get(type.Key);
            var points = type
                .Select(x => new ChartPoint(x.Date, Math.Round(x.Log.Distance!.Value / x.Log.Sets.Sum() * 60, 1),
                    x.Log.Rpe is { } r ? $"effort {r}" : null))
                .OrderBy(p => p.Date)
                .ToList();
            metrics.Add(new Metric($"bike:{def.Id}", "Bike", $"{def.Name} — avg speed", $"{unit}/h", points, "green",
                ZeroBased: false, Decimals: 1));
        }

        var bikeMinutes = sessions
            .Select(s => new ChartPoint(s.Date, s.Exercises
                .Where(e => ExerciseLibrary.Find(e.ExerciseId) is { Group: Muscle.Cardio })
                .Sum(e => e.Sets.Sum())))
            .Where(p => p.Value > 0)
            .GroupBy(p => p.Date)
            .Select(g => new ChartPoint(g.Key, g.Sum(p => p.Value)))
            .ToList();
        if (bikeMinutes.Count > 0)
            metrics.Add(new Metric("bike:minutes", "Bike", "Minutes per ride day", "min", bikeMinutes, "green"));

        // Fitness tests
        var tests = data.Tests.OrderBy(t => t.Date).ToList();
        foreach (var t in TestBook.All)
        {
            var points = tests.Where(x => x.Results.ContainsKey(t.Id))
                .Select(x => new ChartPoint(x.Date, x.Results[t.Id]))
                .ToList();
            if (points.Count == 0) continue;
            var goal = TestBook.Goals(data).FirstOrDefault(g => g.Id == t.Id);
            bool bike = t.Id == "bike";
            metrics.Add(new Metric($"test:{t.Id}", "Fitness test", t.Name, bike ? unit : t.Unit, points, "gold",
                Goal: goal?.Target, GoalLabel: goal is null ? null : "4-week goal",
                ZeroBased: !bike, Decimals: bike ? 2 : 0));
        }

        // Challenge: best (max) set per session
        if (data.Challenge is { } ch && ChallengeBook.Find(ch.Id) is { } cdef)
        {
            var stage = cdef.Stages[Math.Clamp(ch.Stage, 0, cdef.Stages.Count - 1)];
            var ex = ExerciseLibrary.Get(stage.ExerciseId);
            var points = sessions
                .SelectMany(s => s.Exercises.Where(e => e.Tag is not null && e.ExerciseId == stage.ExerciseId).Select(e => (s.Date, Log: e)))
                .GroupBy(x => x.Date)
                .Select(g => new ChartPoint(g.Key, g.Max(x => x.Log.Sets.Max())))
                .OrderBy(p => p.Date)
                .ToList();
            if (points.Count > 0)
                metrics.Insert(0, new Metric("challenge", "Challenge", $"{cdef.Name} — {ex.Name} max set", ex.Unit, points, "gold",
                    Goal: stage.Goal, GoalLabel: "goal"));
        }

        // XP over time
        var xpPoints = new List<ChartPoint>();
        int total = 0;
        foreach (var g in sessions.GroupBy(s => s.Date))
        {
            total += g.Sum(s => sheet.SessionXp.GetValueOrDefault(s.Id));
            xpPoints.Add(new ChartPoint(g.Key, total));
        }
        if (xpPoints.Count > 0)
            metrics.Add(new Metric("xp", "Character", "Total XP", "XP", xpPoints, "purple"));

        return metrics;
    }

    /// <summary>The chart to show first: the challenge, else your current pushup rung, else the busiest exercise.</summary>
    public static string? DefaultMetric(List<Metric> metrics, Profile profile)
    {
        if (metrics.FirstOrDefault(m => m.Id == "challenge") is { } c) return c.Id;
        var push = ExerciseLibrary.ChainAt(ExerciseLibrary.PushChain, ExerciseLibrary.LevelOf(profile, ExerciseLibrary.PushChain));
        if (metrics.FirstOrDefault(m => m.Id == $"ex:{push.Id}" && m.Points.Count > 1) is { } p) return p.Id;
        return metrics.Where(m => m.Id.StartsWith("ex:")).OrderByDescending(m => m.Points.Count).FirstOrDefault()?.Id
               ?? metrics.FirstOrDefault()?.Id;
    }

    /// <summary>Workouts per week for the last N weeks (Monday-based).</summary>
    public static List<Bar> WeeklyWorkouts(SaveData data, DateOnly today, int weeks = 12)
    {
        var counts = data.Sessions
            .Where(s => s.Exercises.Any(e => e.Sets.Count > 0))
            .GroupBy(s => Dates.WeekStart(s.Date))
            .ToDictionary(g => g.Key, g => g.Count());
        return Weeks(today, weeks, w => counts.GetValueOrDefault(w));
    }

    /// <summary>Bike minutes per week for the last N weeks.</summary>
    public static List<Bar> WeeklyBike(SaveData data, DateOnly today, int weeks = 12)
    {
        var minutes = data.Sessions
            .GroupBy(s => Dates.WeekStart(s.Date))
            .ToDictionary(g => g.Key, g => g.Sum(s => s.Exercises
                .Where(e => ExerciseLibrary.Find(e.ExerciseId) is { Group: Muscle.Cardio })
                .Sum(e => e.Sets.Sum())));
        return Weeks(today, weeks, w => minutes.GetValueOrDefault(w));
    }

    private static List<Bar> Weeks(DateOnly today, int weeks, Func<DateOnly, double> value)
    {
        var current = Dates.WeekStart(today);
        var bars = new List<Bar>();
        for (int i = weeks - 1; i >= 0; i--)
        {
            var w = current.AddDays(-7 * i);
            bars.Add(new Bar(Fmt.Date(w, "M/d"), value(w), i == 0));
        }
        return bars;
    }
}
