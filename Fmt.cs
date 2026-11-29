using System.Globalization;
using RepCity.Models;

namespace RepCity;

/// <summary>Formatting helpers. CSS values always use invariant culture.</summary>
public static class Fmt
{
    public static string Pct(double value, double max)
    {
        double pct = max <= 0 ? 0 : Math.Clamp(value / max * 100.0, 0, 100);
        return pct.ToString("0.##", CultureInfo.InvariantCulture);
    }

    public static string Num(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    public static string Int(double value) => Math.Round(value).ToString("0", CultureInfo.InvariantCulture);

    public static string Date(DateOnly date, string format = "MMM d") =>
        date.ToString(format, CultureInfo.InvariantCulture);

    public static string Key(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public static string Group(Muscle m) => m switch
    {
        Muscle.Push => "Push",
        Muscle.Pull => "Pull",
        Muscle.Legs => "Legs",
        Muscle.Core => "Core",
        _ => "Cardio"
    };

    public static string GroupDetail(Muscle m) => m switch
    {
        Muscle.Push => "chest · shoulders · triceps",
        Muscle.Pull => "back · biceps · grip",
        Muscle.Legs => "quads · glutes · hamstrings",
        Muscle.Core => "abs · obliques · lower back",
        _ => "heart · lungs"
    };

    public static string EffortText(Effort e) => e switch
    {
        Effort.Easy => "😎 Easy",
        Effort.TooHard => "🥵 Too hard",
        _ => "💪 Just right"
    };
}

public static class Dates
{
    /// <summary>Monday of the week containing <paramref name="d"/>.</summary>
    public static DateOnly WeekStart(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7));

    public static int Between(DateOnly from, DateOnly to) => to.DayNumber - from.DayNumber;
}
