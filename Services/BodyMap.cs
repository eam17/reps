using RepCity.Models;
using static RepCity.Models.BodyPart;

namespace RepCity.Services;

public sealed record MuscleTargets(BodyPart[] Primary, BodyPart[] Secondary);

public sealed record MuscleStatus(BodyPart Part, int? DaysSince, double WeekSets, IReadOnlyList<string> LastHitBy);

/// <summary>
/// Which muscles each exercise hits, and how recently each muscle was trained.
/// A muscle counts as "trained" in a session once it gets 1+ set as a main mover,
/// or about 4 sets as a helper (helper sets count 30%).
/// </summary>
public static class BodyMap
{
    public const double HelperWeight = 0.3;
    public const double TrainedThreshold = 1.0;

    private static readonly Dictionary<string, MuscleTargets> Targets = new()
    {
        // pushup path
        ["wall-pushup"] = new([Chest, Triceps, FrontDelts], [Abs]),
        ["incline-pushup"] = new([Chest, Triceps, FrontDelts], [Abs]),
        ["knee-pushup"] = new([Chest, Triceps, FrontDelts], [Abs]),
        ["pushup-negative"] = new([Chest, Triceps, FrontDelts], [Abs]),
        ["pushup"] = new([Chest, Triceps, FrontDelts], [Abs, Obliques]),
        ["decline-pushup"] = new([Chest, FrontDelts, Triceps], [Abs]),
        ["archer-pushup"] = new([Chest, Triceps, FrontDelts], [Abs, Obliques]),

        // pullup path
        ["dead-hang"] = new([Forearms, Lats], [UpperBack]),
        ["scap-pull"] = new([Lats, UpperBack], [Forearms]),
        ["negative-pullup"] = new([Lats, Biceps, UpperBack], [Forearms, RearDelts, Abs]),
        ["slow-negative"] = new([Lats, Biceps, UpperBack], [Forearms, RearDelts, Abs]),
        ["top-hold-negative"] = new([Lats, Biceps, UpperBack], [Forearms, RearDelts, Abs]),
        ["pullup"] = new([Lats, Biceps, UpperBack], [Forearms, RearDelts, Abs]),
        ["weighted-pullup"] = new([Lats, Biceps, UpperBack], [Forearms, RearDelts, Abs]),

        // squat path
        ["bw-squat"] = new([Quads, Glutes], [Hamstrings, Abs]),
        ["goblet-squat"] = new([Quads, Glutes], [Hamstrings, Abs, UpperBack]),
        ["tempo-goblet"] = new([Quads, Glutes], [Hamstrings, Abs, UpperBack]),
        ["split-squat"] = new([Quads, Glutes], [Hamstrings, Calves, Forearms]),
        ["bulgarian"] = new([Quads, Glutes], [Hamstrings, Calves, Forearms]),
        ["pistol-negative"] = new([Quads, Glutes], [Hamstrings, Calves, Abs]),

        // hinge path
        ["glute-bridge"] = new([Glutes], [Hamstrings]),
        ["db-rdl"] = new([Hamstrings, Glutes], [LowerBack, Forearms]),
        ["sl-rdl"] = new([Hamstrings, Glutes], [LowerBack, Obliques]),
        ["sl-rdl-heavy"] = new([Hamstrings, Glutes], [LowerBack, Forearms, Obliques]),
        ["nordic-negative"] = new([Hamstrings], [Glutes, Calves]),

        // row path
        ["db-row"] = new([Lats, UpperBack], [Biceps, RearDelts, Forearms]),
        ["bent-row"] = new([UpperBack, Lats], [Biceps, RearDelts, LowerBack]),
        ["pause-row"] = new([Lats, UpperBack], [Biceps, RearDelts, Forearms]),
        ["table-row"] = new([UpperBack, Lats], [Biceps, RearDelts, Abs]),
        ["table-row-feet-up"] = new([UpperBack, Lats], [Biceps, RearDelts, Abs]),

        // overhead path
        ["jug-press"] = new([FrontDelts, SideDelts, Triceps], [UpperBack, Abs]),
        ["pike-pushup"] = new([FrontDelts, Triceps], [SideDelts, UpperBack, Chest]),
        ["db-press-1arm"] = new([FrontDelts, SideDelts, Triceps], [Obliques, UpperBack]),
        ["elevated-pike"] = new([FrontDelts, Triceps], [SideDelts, UpperBack, Chest]),
        ["wall-handstand"] = new([FrontDelts, SideDelts, Triceps], [UpperBack, Abs]),

        // core path
        ["dead-bug"] = new([Abs], [Obliques]),
        ["hollow-hold"] = new([Abs], [Obliques]),
        ["hanging-knee-raise"] = new([Abs], [Forearms, Obliques]),
        ["hanging-leg-raise"] = new([Abs, Obliques], [Forearms]),
        ["toes-to-bar"] = new([Abs, Obliques], [Forearms, Lats]),

        // arm paths
        ["jug-curl"] = new([Biceps], [Forearms]),
        ["hammer-curl"] = new([Biceps, Forearms], []),
        ["chin-negative"] = new([Biceps, Lats], [Forearms, UpperBack]),
        ["jug-triceps"] = new([Triceps], []),
        ["db-overhead-ext"] = new([Triceps], [Abs]),
        ["diamond-pushup"] = new([Triceps, Chest], [FrontDelts, Abs]),

        // standalone
        ["floor-press"] = new([Chest, Triceps], [FrontDelts]),
        ["jug-lateral"] = new([SideDelts], [UpperBack]),
        ["jug-reverse-fly"] = new([RearDelts, UpperBack], []),
        ["reverse-lunge"] = new([Quads, Glutes], [Hamstrings, Calves, Forearms]),
        ["calf-raise"] = new([Calves], []),
        ["plank"] = new([Abs], [Obliques, FrontDelts]),
        ["side-plank"] = new([Obliques], [Abs]),
        ["bird-dog"] = new([LowerBack, Glutes], [Abs]),
        ["farmer-carry"] = new([Forearms, UpperBack], [Abs, Obliques, Calves]),
        ["suitcase-carry"] = new([Obliques, Forearms], [UpperBack, Abs]),

        // bike (the warm-up doesn't count)
        ["bike-easy"] = new([], [Quads, Calves]),
        ["bike-tempo"] = new([Quads], [Calves, Glutes]),
        ["bike-intervals"] = new([Quads], [Calves, Glutes, Hamstrings]),
        ["bike-hills"] = new([Quads, Glutes], [Calves, Hamstrings]),
        ["bike-test"] = new([Quads], [Calves, Glutes, Hamstrings]),
    };

    public static MuscleTargets? For(string exerciseId) => Targets.GetValueOrDefault(exerciseId);

    /// <summary>"Chest · Triceps · Front delts" for an exercise's main movers.</summary>
    public static string Describe(string exerciseId) =>
        For(exerciseId) is { Primary.Length: > 0 } t ? string.Join(" · ", t.Primary.Select(Name)) : "";

    public static Dictionary<BodyPart, MuscleStatus> Compute(IReadOnlyList<WorkoutSession> sessions, DateOnly today)
    {
        var lastDate = new Dictionary<BodyPart, DateOnly>();
        var lastBy = new Dictionary<BodyPart, List<string>>();
        var week = new Dictionary<BodyPart, double>();

        foreach (var s in sessions.Where(s => s.Date <= today).OrderBy(s => s.Date))
        {
            var load = new Dictionary<BodyPart, double>();
            var hitBy = new Dictionary<BodyPart, List<string>>();

            foreach (var log in s.Exercises)
            {
                if (log.Sets.Count == 0) continue;
                var def = ExerciseLibrary.Find(log.ExerciseId);
                var targets = For(log.ExerciseId);
                if (def is null || targets is null) continue;

                int sets = log.Sets.Count;
                foreach (var p in targets.Primary) Add(p, sets, def.Name);
                foreach (var p in targets.Secondary) Add(p, sets * HelperWeight, def.Name);
            }

            foreach (var (part, amount) in load)
            {
                if (Dates.Between(s.Date, today) <= 6)
                    week[part] = week.GetValueOrDefault(part) + amount;

                if (amount < TrainedThreshold) continue;

                if (lastDate.TryGetValue(part, out var prev) && prev == s.Date)
                {
                    foreach (var name in hitBy[part])
                        if (!lastBy[part].Contains(name)) lastBy[part].Add(name);
                }
                else
                {
                    lastDate[part] = s.Date;
                    lastBy[part] = hitBy[part].ToList();
                }
            }

            void Add(BodyPart part, double amount, string name)
            {
                load[part] = load.GetValueOrDefault(part) + amount;
                if (!hitBy.TryGetValue(part, out var names)) hitBy[part] = names = new List<string>();
                if (!names.Contains(name)) names.Add(name);
            }
        }

        var result = new Dictionary<BodyPart, MuscleStatus>();
        foreach (var part in Enum.GetValues<BodyPart>())
        {
            int? days = lastDate.TryGetValue(part, out var d) ? Dates.Between(d, today) : null;
            IReadOnlyList<string> by = lastBy.TryGetValue(part, out var list) ? list : [];
            result[part] = new MuscleStatus(part, days, week.GetValueOrDefault(part), by);
        }
        return result;
    }

    /// <summary>CSS class for the recency color: green = recent → red = neglected.</summary>
    public static string Bucket(int? days) => days switch
    {
        null => "never",
        <= 1 => "d0",
        2 => "d2",
        <= 4 => "d3",
        <= 7 => "d5",
        <= 13 => "d8",
        _ => "d14"
    };

    public static readonly (string Css, string Label)[] Legend =
    [
        ("d0", "0–1d"),
        ("d2", "2d"),
        ("d3", "3–4d"),
        ("d5", "5–7d"),
        ("d8", "1–2wk"),
        ("d14", "2wk+"),
        ("never", "never"),
    ];

    public static string Status(MuscleStatus s)
    {
        string when = s.DaysSince switch
        {
            null => "Not trained yet",
            0 => "Trained today",
            1 => "Trained yesterday",
            int n when n < 14 => $"Trained {n} days ago",
            int n => $"Trained {n / 7} weeks ago"
        };
        return s.WeekSets >= 0.95 ? $"{when} · ~{Fmt.Int(s.WeekSets)} sets this week" : when;
    }

    public static string Name(BodyPart p) => p switch
    {
        FrontDelts => "Front delts",
        SideDelts => "Side delts",
        RearDelts => "Rear delts",
        UpperBack => "Traps & upper back",
        LowerBack => "Lower back",
        Forearms => "Forearms & grip",
        _ => p.ToString()
    };
}
