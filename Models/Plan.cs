namespace RepCity.Models;

public sealed class PlannedExercise
{
    public required ExerciseDef Def { get; init; }
    public int Sets { get; set; }
    public int Target { get; set; }
    public string? Note { get; set; }

    /// <summary>Per-set targets (challenge days).</summary>
    public List<int>? SetTargets { get; set; }
    public bool LastSetMax { get; set; }
    public string? Tag { get; set; }
    public int? RestSeconds { get; set; }

    public string Dose
    {
        get
        {
            if (Def.Measure == Measure.Minutes) return $"{Target} min";
            if (SetTargets is { Count: > 0 } t)
            {
                var parts = t.Select((v, i) => LastSetMax && i == t.Count - 1 ? $"{v}+" : v.ToString());
                return $"{string.Join(" · ", parts)} {Def.Unit}{(Def.PerSide ? "/side" : "")}";
            }
            if (LastSetMax && Sets == 1) return Target > 1 ? $"1 max set (beat {Def.Format(Target)})" : "1 max set — find your max";
            return $"{Sets} × {Def.Format(Target)}";
        }
    }
}

public sealed class DayPlan
{
    public PlanKind Kind { get; init; }
    public string Title { get; init; } = "";
    public string Subtitle { get; init; } = "";

    /// <summary>Intensity, shown as 1–5 "heat" stars.</summary>
    public int Heat { get; init; } = 1;

    public List<PlannedExercise> Items { get; init; } = new();
    public List<string> Reasons { get; init; } = new();

    /// <summary>True for recovery / bonus plans that are fine to skip.</summary>
    public bool Optional { get; init; }

    /// <summary>True when this is a soft rest suggestion that the user can override.</summary>
    public bool CanForce { get; init; }

    public bool IsExpress { get; init; }

    public int EstimatedMinutes => Math.Max(5, (int)Math.Round(Items.Sum(i =>
        i.Def.Measure == Measure.Minutes
            ? i.Target
            : i.Sets * 1.9 * (i.Def.PerSide ? 1.4 : 1.0))));

    /// <summary>A ~12-minute version: warm-up, the main moves only, 2 sets each, shorter rides.</summary>
    public DayPlan Express()
    {
        var items = new List<PlannedExercise>();
        int moves = 0;
        foreach (var i in Items)
        {
            if (i.Def.Warmup)
            {
                items.Add(Copy(i, i.Sets, Math.Min(i.Target, 3)));
                continue;
            }
            if (moves >= 3) break;
            if (i.Def.Measure == Measure.Minutes)
            {
                items.Add(Copy(i, 1, Math.Min(i.Target, 10)));
            }
            else if (i.Tag is not null)
            {
                // challenge sets stay intact (they're quick, and partial days don't count)
                items.Add(Copy(i, i.Sets, i.Target));
            }
            else
            {
                items.Add(Copy(i, Math.Min(i.Sets, 2), i.Target));
            }
            moves++;
        }

        return new DayPlan
        {
            Kind = Kind,
            Title = Title,
            Subtitle = "Express · ~12 min · full XP for showing up",
            Heat = Math.Max(1, Heat - 1),
            Items = items,
            Reasons = ["Express version: the essentials only. A short workout beats a skipped one every time."],
            Optional = Optional,
            CanForce = false,
            IsExpress = true
        };
    }

    private static PlannedExercise Copy(PlannedExercise i, int sets, int target) => new()
    {
        Def = i.Def,
        Sets = sets,
        Target = target,
        Note = i.Note,
        SetTargets = i.SetTargets?.ToList(),
        LastSetMax = i.LastSetMax,
        Tag = i.Tag,
        RestSeconds = i.RestSeconds
    };
}
