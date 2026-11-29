using RepCity.Models;

namespace RepCity.Services;

public sealed record MissionProgress(double Ratio, string Label);

public sealed record MissionDef(
    string Id,
    string Category,
    string Title,
    string Description,
    int RewardXp,
    Func<Agg, MissionProgress> Progress);

/// <summary>Long-term goals. Completing one pays out bonus XP on the workout that finishes it.</summary>
public static class MissionBook
{
    public static readonly IReadOnlyList<MissionDef> All = new List<MissionDef>
    {
        // Story
        Count("first-workout", "Story", "Fresh Off the Bus", "Finish your first workout.", 50, a => a.Workouts, 1),
        Count("workouts-5", "Story", "Settling In", "Complete 5 workouts.", 100, a => a.Workouts, 5),
        Count("workouts-25", "Story", "Known Around Town", "Complete 25 workouts.", 300, a => a.Workouts, 25),
        Count("workouts-100", "Story", "Made It", "Complete 100 workouts.", 1000, a => a.Workouts, 100),

        // Pushups
        Best3("knee-10x3", "Pushup Path", "Knee Deep", "3 sets of 10 knee pushups in one workout.", 150, "knee-pushup", 10),
        Best("neg-push-5", "Pushup Path", "Controlled Fall", "5 pushup negatives in a single set.", 150, "pushup-negative", 5, " reps"),
        Best("first-pushup", "Pushup Path", "Gravity Defied", "Your first full pushup.", 300, "pushup", 1, " reps"),
        Best("pushups-10", "Pushup Path", "Ten Down", "10 full pushups in a single set.", 600, "pushup", 10, " reps"),

        // Pullups
        Best("hang-30", "Pullup Path", "Hang Tough", "Hold a 30-second dead hang.", 150, "dead-hang", 30, "s"),
        Best("slow-neg-5", "Pullup Path", "Slow Burn", "5 slow negatives in a single set.", 200, "slow-negative", 5, " reps"),
        Best("first-pullup", "Pullup Path", "Liftoff", "Your first real pullup.", 600, "pullup", 1, " reps"),
        Best("pullups-5", "Pullup Path", "Pull Rank", "5 pullups in a single set.", 1000, "pullup", 5, " reps"),

        // Legs & core
        Best3("goblet-12x3", "Legs & Core", "Heavy Lifting", "3 sets of 12 goblet squats in one workout.", 150, "goblet-squat", 12),
        Best("farmer-60", "Legs & Core", "Iron Grip", "Carry the 30s for 60 seconds straight.", 150, "farmer-carry", 60, "s"),
        Best("plank-60", "Legs & Core", "Rock Solid", "Hold a 60-second plank.", 150, "plank", 60, "s"),
        Count("reps-1000", "Legs & Core", "Rep Machine", "Log 1,000 total reps.", 250, a => a.TotalReps, 1000, " reps"),

        // Cardio
        Count("bike-60", "Cardio", "Joyride", "Ride 60 total bike minutes.", 100, a => a.BikeMinutes, 60, " min"),
        Count("bike-300", "Cardio", "Road Trip", "Ride 300 total bike minutes.", 300, a => a.BikeMinutes, 300, " min"),
        Count("bike-1000", "Cardio", "Cross Country", "Ride 1,000 total bike minutes.", 800, a => a.BikeMinutes, 1000, " min"),

        // Strength
        Best("pike-8", "Strength", "Pike Pusher", "8 pike pushups in a single set.", 200, "pike-pushup", 8, " reps"),
        Best("press-5", "Strength", "One-Arm Bandit", "5 one-arm presses with the 30 (per side).", 300, "db-press-1arm", 5, " reps"),
        Best("bulgarian-8", "Strength", "Single-Leg Strong", "8 Bulgarian split squats per side with the 30s.", 300, "bulgarian", 8, " reps"),
        Best("nordic-3", "Strength", "Hamstring Hero", "3 Nordic curl negatives in a set.", 300, "nordic-negative", 3, " reps"),
        Best("legraise-5", "Strength", "Toes Up", "5 hanging leg raises in a set.", 250, "hanging-leg-raise", 5, " reps"),

        // Cardio extras
        Count("hard-rides-10", "Cardio", "Getaway Driver", "Finish 10 hard rides (intervals, tempo or hills).", 300, a => a.HardRides, 10, " rides"),

        // Tests & challenges
        Count("test-1", "Proving Ground", "Benchmark", "Take your first fitness test.", 150, a => a.Tests, 1),
        Count("test-3", "Proving Ground", "Progress Report", "Take 3 fitness tests.", 400, a => a.Tests, 3),
        Count("challenge-day-1", "Proving Ground", "Challenge Accepted", "Do your first challenge session.", 100, a => a.ChallengeDays, 1),
        Count("challenge-clear-1", "Proving Ground", "Stage Clear", "Clear a challenge stage.", 500, a => a.ChallengeClears, 1),
        Best("century", "Proving Ground", "Century", "100 pushups in one set.", 2000, "pushup", 100, " reps"),

        // Consistency (totals only — nothing to break)
        Count("goalweek-1", "Consistency", "Routine", "Hit your weekly workout goal.", 100, a => a.GoalWeeks, 1, " wk"),
        Count("goalweek-4", "Consistency", "On the Grind", "Hit your weekly goal in 4 different weeks.", 400, a => a.GoalWeeks, 4, " wks"),
        Count("goalweek-12", "Consistency", "Lifer", "Hit your weekly goal in 12 different weeks.", 1200, a => a.GoalWeeks, 12, " wks"),
        Count("comeback", "Consistency", "Comeback Kid", "Come back after 2+ weeks off. Breaks happen — returning is what counts.", 200, a => a.Comebacks, 1),
    };

    private static MissionDef Count(string id, string cat, string title, string desc, int xp, Func<Agg, int> value, int goal, string unit = "") =>
        new(id, cat, title, desc, xp, a =>
        {
            int v = Math.Min(value(a), goal);
            return new MissionProgress(v / (double)goal, $"{v}/{goal}{unit}");
        });

    private static MissionDef Best(string id, string cat, string title, string desc, int xp, string exerciseId, int goal, string unit) =>
        Count(id, cat, title, desc, xp, a => a.Best.GetValueOrDefault(exerciseId), goal, unit);

    private static MissionDef Best3(string id, string cat, string title, string desc, int xp, string exerciseId, int goal) =>
        Count(id, cat, title, desc, xp, a => a.Best3.GetValueOrDefault(exerciseId), goal, " (3rd set)");
}

public sealed record Contract(string Title, double Ratio, string Label);

/// <summary>Weekly contracts reset every Monday.</summary>
public static class Contracts
{
    public const int BikeGoal = 45;

    public static List<Contract> ForWeek(IReadOnlyList<WorkoutSession> sessions, Profile profile, DateOnly today)
    {
        var start = Dates.WeekStart(today);
        var week = sessions
            .Where(s => s.Date >= start && s.Date <= today && s.Exercises.Any(e => e.Sets.Count > 0))
            .ToList();
        int goal = Math.Max(1, profile.WeeklyGoal);
        int count = week.Count;

        int bike = week.SelectMany(s => s.Exercises)
            .Where(e => ExerciseLibrary.Find(e.ExerciseId)?.Measure == Measure.Minutes)
            .Sum(e => e.Sets.Sum());

        int groups = week.SelectMany(s => s.Exercises)
            .Where(e => e.Sets.Count > 0)
            .Select(e => ExerciseLibrary.Find(e.ExerciseId))
            .Where(d => d is not null && !d.Warmup && d.Group != Muscle.Cardio)
            .Select(d => d!.Group)
            .Distinct()
            .Count();

        return
        [
            new Contract($"Complete {goal} workouts", Math.Min(1.0, count / (double)goal), $"{Math.Min(count, goal)}/{goal}"),
            new Contract($"Ride {BikeGoal} bike minutes", Math.Min(1.0, bike / (double)BikeGoal), $"{Math.Min(bike, BikeGoal)}/{BikeGoal} min"),
            new Contract("Train every muscle group", groups / 4.0, $"{groups}/4"),
        ];
    }

    public static int DaysLeft(DateOnly today) => 7 - Dates.Between(Dates.WeekStart(today), today);
}
