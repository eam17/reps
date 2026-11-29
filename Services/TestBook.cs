using RepCity.Models;

namespace RepCity.Services;

public sealed record TestDef(string Id, string Name, string Icon, string Unit, string How, string? Chain = null);

public sealed record Goal(string Id, string Title, string Icon, double Baseline, double Target, double Current, string Unit, bool RetestOnly)
{
    public double Ratio => Target <= Baseline ? (Current >= Target ? 1 : 0) : Math.Clamp((Current - Baseline) / (Target - Baseline), 0, 1);
    public bool Done => Current >= Target;
}

/// <summary>
/// The "Proving Ground" fitness test. It measures where you are, places you on the right rung of each path,
/// and turns the numbers into 4-week goals. Retest every 4 weeks.
/// </summary>
public static class TestBook
{
    public const int RetestDays = 28;

    public static readonly IReadOnlyList<TestDef> All =
    [
        new("push", "Pushup test", "💪", "reps",
            "Your current pushup variation (or the hardest you can do 3+ of). One set, as many clean reps as possible. Stop when form breaks.",
            ExerciseLibrary.PushChain),
        new("hang", "Dead hang", "🐒", "sec",
            "Hang from the bar with straight arms for as long as you can. Start the timer when your feet leave the floor."),
        new("negative", "Negative pullup", "⬇️", "sec",
            "Get your chin over the bar (use a chair) and lower as slowly as you can. Time from chin-over-bar to straight arms. Enter 0 if you can't control it yet."),
        new("squat", "Squat test", "🦵", "reps",
            "Your current squat variation. One set, as many clean reps as possible.",
            ExerciseLibrary.SquatChain),
        new("plank", "Plank", "🧱", "sec",
            "Forearm plank, as long as you can hold a straight body. Stop when your hips sag."),
        new("bike", "10-minute bike test", "⏱️", "dist",
            "3 min easy, then ride as far as you can in 10 minutes at a hard, steady pace, then 2 min easy. Note the distance and your resistance level. Use the same resistance next time to compare."),
    ];

    public static TestRun? Latest(SaveData data) => data.Tests.OrderBy(t => t.Date).LastOrDefault();

    public static TestRun? Previous(SaveData data) =>
        data.Tests.OrderBy(t => t.Date).SkipLast(1).LastOrDefault();

    /// <summary>Days until a retest is due (≤ 0 = due now). Null if never tested.</summary>
    public static int? DueIn(SaveData data, DateOnly today) =>
        Latest(data) is { } t ? RetestDays - Dates.Between(t.Date, today) : null;

    /// <summary>Moves skill paths based on test results. Returns human-readable placement notes.</summary>
    public static List<string> Place(TestRun run, Profile profile)
    {
        var notes = new List<string>();

        foreach (var (key, chain) in new[] { ("push", ExerciseLibrary.PushChain), ("squat", ExerciseLibrary.SquatChain) })
        {
            if (!run.Results.TryGetValue(key, out var reps) || !run.Variants.TryGetValue(key, out var variantId)) continue;
            var variant = ExerciseLibrary.Find(variantId);
            if (variant?.Chain != chain) continue;

            int current = ExerciseLibrary.LevelOf(profile, chain);
            int placed = current;
            var path = ExerciseLibrary.ChainOf(chain);

            if (reps >= variant.Max + 2 && variant.Level < path.Count) placed = variant.Level + 1;
            else if (reps >= variant.Min) placed = variant.Level;
            else if (reps < variant.Min && variant.Level > 1) placed = variant.Level - 1;

            if (placed != current)
            {
                profile.ChainLevels[chain] = placed;
                notes.Add($"{ExerciseLibrary.ChainName(chain)} → {ExerciseLibrary.ChainAt(chain, placed).Name}");
            }
        }

        // Pullup path: the slow negative is the best predictor of a first pullup.
        if (run.Results.TryGetValue("negative", out var neg) || run.Results.ContainsKey("hang"))
        {
            double hang = run.Results.GetValueOrDefault("hang");
            int suggested = neg >= 10 ? 5 : neg >= 6 ? 4 : neg >= 2 ? 3 : hang >= 30 ? 2 : 1;
            int current = ExerciseLibrary.LevelOf(profile, ExerciseLibrary.PullChain);
            // never demote someone who can already do pullups; otherwise follow the test (max one rung down)
            if (current < 6)
            {
                int placed = Math.Max(suggested, current - 1);
                if (placed != current)
                {
                    profile.ChainLevels[ExerciseLibrary.PullChain] = placed;
                    notes.Add($"Pullup Path → {ExerciseLibrary.ChainAt(ExerciseLibrary.PullChain, placed).Name}");
                }
            }
        }

        return notes;
    }

    /// <summary>4-week goals from the latest test. Progress comes from your training logs since the test where possible.</summary>
    public static List<Goal> Goals(SaveData data)
    {
        var goals = new List<Goal>();
        var test = Latest(data);
        if (test is null) return goals;

        var since = data.Sessions.Where(s => s.Date >= test.Date).ToList();
        int BestSince(string exerciseId) => since
            .SelectMany(s => s.Exercises)
            .Where(e => e.ExerciseId == exerciseId && e.Sets.Count > 0)
            .Select(e => e.Sets.Max())
            .DefaultIfEmpty(0)
            .Max();

        string unit = data.Profile?.DistanceUnit ?? "mi";

        if (test.Results.TryGetValue("push", out var push) && test.Variants.TryGetValue("push", out var pushId)
            && ExerciseLibrary.Find(pushId) is { } pushEx)
        {
            double target = Math.Max(push + 2, Math.Round(push * 1.3));
            goals.Add(new Goal("push", $"{pushEx.Name} in one set", "💪", push, target, Math.Max(push, BestSince(pushId)), "reps", false));
        }

        if (test.Results.TryGetValue("hang", out var hang))
        {
            double target = hang < 20 ? hang + 10 : Math.Min(120, hang + 15);
            goals.Add(new Goal("hang", "Dead hang", "🐒", hang, target, Math.Max(hang, BestSince("dead-hang")), "sec", false));
        }

        if (test.Results.TryGetValue("negative", out var neg))
        {
            double target = neg < 10 ? Math.Min(10, neg + 3) : neg + 3;
            goals.Add(new Goal("negative", neg >= 10 ? "Negative pullup (first pullup is close!)" : "Negative pullup — lower slower", "⬇️",
                neg, target, neg, "sec", true));
        }

        if (test.Results.TryGetValue("squat", out var squat) && test.Variants.TryGetValue("squat", out var squatId)
            && ExerciseLibrary.Find(squatId) is { } squatEx)
        {
            double target = Math.Max(squat + 3, Math.Round(squat * 1.25));
            goals.Add(new Goal("squat", $"{squatEx.Name} in one set", "🦵", squat, target, Math.Max(squat, BestSince(squatId)), "reps", false));
        }

        if (test.Results.TryGetValue("plank", out var plank))
        {
            double target = Math.Min(300, plank + 15);
            goals.Add(new Goal("plank", "Plank hold", "🧱", plank, target, Math.Max(plank, BestSince("plank")), "sec", false));
        }

        if (test.Results.TryGetValue("bike", out var dist) && dist > 0)
        {
            double target = Math.Round(dist * 1.05, 2);
            string lvl = test.Results.TryGetValue("bike-resistance", out var r) ? $" at level {r:0}" : "";
            goals.Add(new Goal("bike", $"10-min bike distance{lvl}", "⏱️", dist, target, dist, unit, true));
        }

        return goals;
    }

    public static string Format(double value, string unit) => unit switch
    {
        "sec" => $"{value:0}s",
        "reps" => $"{value:0}",
        _ => $"{value:0.##} {unit}"
    };
}
