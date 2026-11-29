namespace RepCity.Models;

public sealed class ExerciseDef
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required Muscle Group { get; init; }
    public Muscle[] Secondary { get; init; } = [];
    public Measure Measure { get; init; } = Measure.Reps;

    /// <summary>Bottom of the target range (reps, seconds or minutes).</summary>
    public int Min { get; init; }

    /// <summary>Top of the target range. Hitting it on your sets = time to progress.</summary>
    public int Max { get; init; }

    /// <summary>How much the target grows per successful session.</summary>
    public int Step { get; init; } = 1;

    public bool PerSide { get; init; }
    public bool Warmup { get; init; }

    /// <summary>Only used by special flows (e.g. the fitness test), never planned or picked.</summary>
    public bool Hidden { get; init; }

    /// <summary>Effort guide for bike rides (no heart-rate monitor needed).</summary>
    public string? Zone { get; init; }

    /// <summary>Cardio stat gain per minute (bike only).</summary>
    public double Intensity { get; init; } = 0.12;
    public string Equipment { get; init; } = "";
    public string Cue { get; init; } = "";
    public string Icon { get; init; } = "💪";

    /// <summary>Skill path this exercise belongs to (pushup / pullup / squat), if any.</summary>
    public string? Chain { get; init; }

    /// <summary>Position in the skill path, starting at 1.</summary>
    public int Level { get; init; }

    public string Unit => Measure switch
    {
        Measure.Seconds => "sec",
        Measure.Minutes => "min",
        _ => "reps"
    };

    public string Format(int value) => $"{value} {Unit}{(PerSide ? "/side" : "")}";
}
