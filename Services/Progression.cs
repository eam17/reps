using RepCity.Models;

namespace RepCity.Services;

/// <summary>Running totals used by missions. Everything here only ever goes up — nothing can be "broken".</summary>
public sealed class Agg
{
    public int Goal { get; init; } = 3;
    public int Workouts { get; set; }
    public int BikeMinutes { get; set; }
    public int HardRides { get; set; }
    public int TotalSets { get; set; }
    public int TotalReps { get; set; }
    public int Tests { get; set; }
    public int ChallengeDays { get; set; }
    public int ChallengeClears { get; set; }
    public int Comebacks { get; set; }

    /// <summary>Best single set per exercise.</summary>
    public Dictionary<string, int> Best { get; } = new();

    /// <summary>Best "3 sets of X" per exercise (value of the 3rd-best set in one workout).</summary>
    public Dictionary<string, int> Best3 { get; } = new();

    /// <summary>Workouts per week, keyed by Monday.</summary>
    public Dictionary<DateOnly, int> WeekCounts { get; } = new();

    /// <summary>Total weeks (not necessarily in a row) where the weekly goal was hit.</summary>
    public int GoalWeeks => WeekCounts.Values.Count(v => v >= Goal);
}

/// <summary>Your "character": XP, level, rank and stat bars, all derived from the workout log.</summary>
public sealed class CharacterSheet
{
    public int TotalXp { get; init; }
    public int Level { get; init; }
    public int XpIntoLevel { get; init; }
    public int XpForNext { get; init; }
    public string Rank => Progression.RankFor(Level);
    public string? NextRank => Progression.NextRank(Level);

    /// <summary>0–100 per muscle group (Cardio included).</summary>
    public Dictionary<Muscle, double> Muscles { get; init; } = new();
    public Dictionary<Muscle, double> Peaks { get; init; } = new();
    public Dictionary<Muscle, DateOnly> LastTrained { get; init; } = new();

    public double Strength => (Muscles[Muscle.Push] + Muscles[Muscle.Pull] + Muscles[Muscle.Legs] + Muscles[Muscle.Core]) / 4.0;
    public double StrengthPeak => (Peaks[Muscle.Push] + Peaks[Muscle.Pull] + Peaks[Muscle.Legs] + Peaks[Muscle.Core]) / 4.0;
    public double Cardio => Muscles[Muscle.Cardio];
    public double Focus { get; init; }
    public double FocusPeak { get; init; }

    /// <summary>Bonus % on the next workout's XP, earned by resting (25% per rest day, max 100%).</summary>
    public int RestedBonus { get; init; }

    public int GoalWeeks => Agg.GoalWeeks;
    public int ThisWeekCount { get; init; }
    public required Agg Agg { get; init; }

    public Dictionary<string, int> Best => Agg.Best;
    public Dictionary<string, DateOnly> MissionsDone { get; init; } = new();
    public Dictionary<string, int> SessionXp { get; init; } = new();
    public Dictionary<string, int> SessionRested { get; init; } = new();
}

public static class Progression
{
    public const double StartStat = 5;
    public const int DecayGraceDays = 5;
    public const int RestedPerDay = 25;
    public const int RestedMax = 100;

    private static readonly (int Level, string Title)[] Ranks =
    [
        (1, "Couch Potato"),
        (3, "New in Town"),
        (5, "Street Rookie"),
        (8, "Block Regular"),
        (12, "Gym Rat"),
        (16, "Enforcer"),
        (20, "Heavy Hitter"),
        (25, "Kingpin"),
        (30, "Living Legend"),
    ];

    public static string RankFor(int level) => Ranks.Last(r => level >= r.Level).Title;

    public static string? NextRank(int level)
    {
        foreach (var r in Ranks)
            if (r.Level > level) return $"{r.Title} at level {r.Level}";
        return null;
    }

    public static int XpToNext(int level) => 100 + (level - 1) * 50;

    public static (int Level, int Into, int Next) LevelFromXp(int xp)
    {
        int level = 1;
        int remaining = xp;
        while (remaining >= XpToNext(level))
        {
            remaining -= XpToNext(level);
            level++;
        }
        return (level, remaining, XpToNext(level));
    }

    public static int RestedFor(DateOnly? lastWorkout, DateOnly day) =>
        lastWorkout is { } last ? Math.Clamp((Dates.Between(last, day) - 1) * RestedPerDay, 0, RestedMax) : 0;

    /// <summary>Replays the whole log day by day: gains on training days, a slow fade on long breaks.</summary>
    public static CharacterSheet Compute(IReadOnlyList<WorkoutSession> sessions, Profile profile, DateOnly today)
    {
        var sim = new Sim(Math.Max(1, profile.WeeklyGoal));
        var ordered = sessions
            .Where(s => s.Exercises.Any(e => e.Sets.Count > 0))
            .OrderBy(s => s.Date)
            .ToList();

        if (ordered.Count > 0)
        {
            var byDate = ordered.GroupBy(s => s.Date).ToDictionary(g => g.Key, g => g.ToList());
            var end = today > ordered[^1].Date ? today : ordered[^1].Date;
            for (var day = ordered[0].Date; day <= end; day = day.AddDays(1))
            {
                if (byDate.TryGetValue(day, out var list))
                    foreach (var s in list)
                        sim.Apply(s);
                sim.EndOfDay(day);
            }
        }

        var (level, into, next) = LevelFromXp(sim.Xp);
        return new CharacterSheet
        {
            TotalXp = sim.Xp,
            Level = level,
            XpIntoLevel = into,
            XpForNext = next,
            Muscles = new Dictionary<Muscle, double>(sim.Stat),
            Peaks = new Dictionary<Muscle, double>(sim.Peak),
            LastTrained = new Dictionary<Muscle, DateOnly>(sim.Last),
            Focus = sim.Focus,
            FocusPeak = sim.FocusPeak,
            RestedBonus = sim.LastWorkout == today ? 0 : RestedFor(sim.LastWorkout, today),
            ThisWeekCount = sim.Agg.WeekCounts.GetValueOrDefault(Dates.WeekStart(today)),
            Agg = sim.Agg,
            MissionsDone = sim.MissionsDone,
            SessionXp = sim.SessionXp,
            SessionRested = sim.SessionRested,
        };
    }

    private sealed class Sim
    {
        public readonly Agg Agg;
        public readonly Dictionary<Muscle, double> Stat = new();
        public readonly Dictionary<Muscle, double> Peak = new();
        public readonly Dictionary<Muscle, DateOnly> Last = new();
        public readonly Dictionary<string, DateOnly> MissionsDone = new();
        public readonly Dictionary<string, int> SessionXp = new();
        public readonly Dictionary<string, int> SessionRested = new();
        public double Focus = StartStat;
        public double FocusPeak = StartStat;
        public DateOnly? LastWorkout;
        public int Xp;

        public Sim(int goal)
        {
            Agg = new Agg { Goal = goal };
            foreach (var m in Enum.GetValues<Muscle>())
            {
                Stat[m] = StartStat;
                Peak[m] = StartStat;
            }
        }

        public void Apply(WorkoutSession s)
        {
            int baseXp = 0;
            int bonusXp = 0;
            int setsDone = 0;
            var gains = new Dictionary<Muscle, double>();

            foreach (var log in s.Exercises)
            {
                var def = ExerciseLibrary.Find(log.ExerciseId);
                if (def is null || log.Sets.Count == 0) continue;

                int prevBest = Agg.Best.TryGetValue(def.Id, out var pb) ? pb : -1;
                int best = log.Sets.Max();

                if (def.Measure == Measure.Minutes)
                {
                    int minutes = log.Sets.Sum();
                    Agg.BikeMinutes += minutes;
                    if (def.Intensity >= 0.14) Agg.HardRides++;
                    baseXp += minutes * 3;
                    AddGain(gains, Muscle.Cardio, minutes * def.Intensity);
                }
                else
                {
                    setsDone += log.Sets.Count;
                    Agg.TotalSets += log.Sets.Count;
                    if (def.Measure == Measure.Reps)
                        Agg.TotalReps += log.Sets.Sum() * (def.PerSide ? 2 : 1);
                    baseXp += log.Sets.Count * 10;

                    // harder rungs on a skill path count more
                    double boost = def.Chain is null ? 1.0 : 0.85 + def.Level * 0.1;
                    AddGain(gains, def.Group, log.Sets.Count * 0.7 * boost);
                }
                foreach (var sec in def.Secondary)
                    AddGain(gains, sec, log.Sets.Count * 0.3);

                if (prevBest >= 0 && best > prevBest && !def.Warmup)
                    bonusXp += 30; // personal record

                Agg.Best[def.Id] = Math.Max(prevBest, best);

                if (log.Sets.Count >= 3)
                {
                    int third = log.Sets.OrderByDescending(v => v).ElementAt(2);
                    Agg.Best3[def.Id] = Math.Max(Agg.Best3.GetValueOrDefault(def.Id), third);
                }

                switch (log.Tag)
                {
                    case "challenge":
                        Agg.ChallengeDays++;
                        bonusXp += 40;
                        break;
                    case "challenge-test":
                        Agg.ChallengeDays++;
                        bonusXp += 60;
                        break;
                    case "challenge-clear":
                        Agg.ChallengeDays++;
                        Agg.ChallengeClears++;
                        bonusXp += 300;
                        break;
                }

                Last[def.Group] = s.Date;
                foreach (var sec in def.Secondary)
                    Last[sec] = s.Date;
            }

            baseXp += 50; // mission passed
            if (s.PlannedSets > 0 && setsDone >= s.PlannedSets)
                baseXp += 25; // 100% completion
            if (s.Kind == PlanKind.Test)
            {
                Agg.Tests++;
                bonusXp += 100;
            }

            // Rested bonus: rest days boost the next workout. Coming back is rewarded, never punished.
            int restedPct = RestedFor(LastWorkout, s.Date);
            int rested = baseXp * restedPct / 100;
            if (LastWorkout is { } lw && Dates.Between(lw, s.Date) >= 14)
                Agg.Comebacks++;

            Agg.Workouts++;
            var week = Dates.WeekStart(s.Date);
            int weekCount = Agg.WeekCounts.GetValueOrDefault(week) + 1;
            Agg.WeekCounts[week] = weekCount;
            if (weekCount == Agg.Goal)
                bonusXp += 100; // weekly goal hit

            foreach (var (m, g) in gains)
            {
                // muscle memory: lost ground comes back twice as fast
                double gain = Stat[m] < Peak[m] ? g * 2 : g;
                Stat[m] = Math.Min(100, Stat[m] + gain * (1 - Stat[m] / 110.0));
                Peak[m] = Math.Max(Peak[m], Stat[m]);
            }

            double completion = s.PlannedSets > 0 ? Math.Min(1.0, setsDone / (double)s.PlannedSets) : 1.0;
            double focusGain = (1.5 + 2.0 * completion) * (1 - Focus / 110.0);
            Focus = Math.Min(100, Focus + (Focus < FocusPeak ? focusGain * 2 : focusGain));
            FocusPeak = Math.Max(FocusPeak, Focus);
            LastWorkout = s.Date;

            foreach (var mission in MissionBook.All)
            {
                if (MissionsDone.ContainsKey(mission.Id)) continue;
                if (mission.Progress(Agg).Ratio >= 1.0)
                {
                    MissionsDone[mission.Id] = s.Date;
                    bonusXp += mission.RewardXp;
                }
            }

            int xp = baseXp + rested + bonusXp;
            Xp += xp;
            SessionXp[s.Id] = xp;
            SessionRested[s.Id] = rested;
        }

        /// <summary>GTA-style fade: skip a muscle group for more than 5 days and it slowly drops (never below 60% of your best).</summary>
        public void EndOfDay(DateOnly day)
        {
            foreach (var m in Enum.GetValues<Muscle>())
            {
                if (!Last.TryGetValue(m, out var last)) continue;
                if (Dates.Between(last, day) > DecayGraceDays)
                {
                    double floor = Math.Max(StartStat, Peak[m] * 0.6);
                    Stat[m] = Math.Max(floor, Stat[m] - 0.3);
                }
            }

            if (LastWorkout is { } lw && Dates.Between(lw, day) > DecayGraceDays)
                Focus = Math.Max(Math.Max(StartStat, FocusPeak * 0.6), Focus - 0.4);
        }

        private static void AddGain(Dictionary<Muscle, double> gains, Muscle m, double amount) =>
            gains[m] = gains.GetValueOrDefault(m) + amount;
    }
}

public sealed record StatChange(string Name, double Before, double After, string Tone);

public sealed record Callout(string Icon, string Title, string Detail, string Tone);

/// <summary>What the "Mission Passed" screen shows after finishing a workout.</summary>
public sealed class CompletionResult
{
    public string Banner { get; init; } = "MISSION PASSED";
    public int XpGained { get; init; }
    public int RestedXp { get; init; }
    public int LevelBefore { get; init; }
    public int LevelAfter { get; init; }
    public string RankBefore { get; init; } = "";
    public string RankAfter { get; init; } = "";
    public int SetsLogged { get; init; }
    public int Minutes { get; init; }
    public bool FullCompletion { get; init; }
    public List<StatChange> Stats { get; } = new();
    public List<string> Unlocks { get; init; } = new();
    public List<MissionDef> Missions { get; init; } = new();
    public List<string> Records { get; } = new();
    public List<Callout> Callouts { get; } = new();

    public static CompletionResult Diff(CharacterSheet before, CharacterSheet after, WorkoutSession session,
        List<(ExerciseDef From, ExerciseDef To)> unlocks, string banner = "MISSION PASSED")
    {
        int sets = session.Exercises
            .Where(e => ExerciseLibrary.Find(e.ExerciseId)?.Measure != Measure.Minutes)
            .Sum(e => e.Sets.Count);

        var r = new CompletionResult
        {
            Banner = banner,
            XpGained = after.SessionXp.GetValueOrDefault(session.Id),
            RestedXp = after.SessionRested.GetValueOrDefault(session.Id),
            LevelBefore = before.Level,
            LevelAfter = after.Level,
            RankBefore = before.Rank,
            RankAfter = after.Rank,
            SetsLogged = sets,
            Minutes = session.Minutes,
            FullCompletion = session.PlannedSets > 0 && sets >= session.PlannedSets,
            Unlocks = unlocks.Select(u => $"{u.From.Name} → {u.To.Name}").ToList(),
            Missions = MissionBook.All
                .Where(m => after.MissionsDone.ContainsKey(m.Id) && !before.MissionsDone.ContainsKey(m.Id))
                .ToList(),
        };

        r.AddStat("Strength", before.Strength, after.Strength, "pink");
        r.AddStat("Cardio", before.Cardio, after.Cardio, "green");
        r.AddStat("Focus", before.Focus, after.Focus, "purple");
        foreach (var m in new[] { Muscle.Push, Muscle.Pull, Muscle.Legs, Muscle.Core })
            r.AddStat(Fmt.Group(m), before.Muscles[m], after.Muscles[m], "orange");

        foreach (var id in session.Exercises.Select(e => e.ExerciseId).Distinct())
        {
            var def = ExerciseLibrary.Find(id);
            if (def is null || def.Warmup) continue;
            if (before.Best.TryGetValue(id, out var old) && after.Best.TryGetValue(id, out var now) && now > old)
                r.Records.Add($"{def.Name}: {def.Format(now)}");
        }

        return r;
    }

    private void AddStat(string name, double before, double after, string tone)
    {
        if (after - before >= 0.05)
            Stats.Add(new StatChange(name, before, after, tone));
    }
}
