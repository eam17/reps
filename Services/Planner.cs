using RepCity.Models;

namespace RepCity.Services;

/// <summary>
/// The coach. Looks at your history, today's date and how you feel, and suggests today's workout.
///
/// Rules (beginner strength training basics):
///  • Push / Pull / Legs need ~48h before being trained hard again. Core recovers in ~24h.
///  • Main skill paths (pushup, pullup, squat) are trained every time their muscle is ready.
///  • Accessories rotate (least recently done first) — each is the current rung of a path or a standalone move.
///  • Double progression on low rep ranges: hit the top of the range → harder rung (or a bonus set if there's no harder rung).
///  • Time off → fewer sets and lighter targets (and one rung easier after a month off).
///  • 3 strength days in a row, or the weekly goal already hit and you lifted yesterday → recovery suggestion (overridable).
///  • An active challenge takes over its muscle group's main slot when that group is recovered.
/// </summary>
public static class Planner
{
    private static readonly Muscle[] Big = [Muscle.Pull, Muscle.Push, Muscle.Legs];
    private static readonly string[] HardRides = ["bike-intervals", "bike-tempo", "bike-hills"];

    private sealed record Ctx(TrainingHistory H, Profile P, double Factor, int LevelShift, Feel? Feel, ChallengeSession? Challenge);

    public static DayPlan Build(SaveData data, DateOnly today, Feel? feel, bool force = false)
    {
        var profile = data.Profile!;
        var h = new TrainingHistory(data.Sessions, today);
        var challenge = data.Challenge is { } cs ? ChallengeBook.Today(cs) : null;
        var reasons = new List<string>();

        if (h.TodaySessions.Count > 0)
            return DonePlan(h, profile);

        if (h.Past.Count == 0)
            return FirstDay(h, profile, challenge);

        int daysOff = Dates.Between(h.Past[^1].Date, today);
        double factor = 1.0;
        int levelShift = 0;

        if (daysOff >= 31)
        {
            factor = 0.5;
            levelShift = -1;
            reasons.Add($"Welcome back! It's been {daysOff} days, so today is one rung easier with low volume. You'll be back up fast — muscle memory is real.");
        }
        else if (daysOff >= 15)
        {
            factor = 0.6;
            reasons.Add($"Welcome back after {daysOff} days. Easing in with fewer sets and lighter targets.");
        }
        else if (daysOff >= 8)
        {
            factor = 0.75;
            reasons.Add($"{daysOff} days since your last workout — trimmed a bit so you don't get wrecked.");
        }
        else if (daysOff >= 4)
        {
            factor = 0.9;
            reasons.Add($"{daysOff} days of rest — slightly lighter today.");
        }

        if (feel == Feel.Sore)
        {
            factor *= 0.8;
            reasons.Add("You're sore, so sets are trimmed.");
        }

        if (h.Past[^1].Effort == Effort.TooHard && daysOff <= 3)
        {
            factor *= 0.9;
            reasons.Add("Your last workout felt too hard, so we're dialing it back a notch.");
        }

        int streak = h.StrengthStreak();
        int week = h.StrengthDaysInLast7();
        int goal = Math.Max(1, profile.WeeklyGoal);

        if (!force)
        {
            if (feel == Feel.Wiped)
                return Recovery(h, profile, "You said you're wiped. Recovery is where the gains actually get built.", reasons);
            if (streak >= 3)
                return Recovery(h, profile, $"{streak} strength days in a row. Your muscles grow while you rest — take it easy today.", reasons);
            if (week >= goal && streak >= 1)
                return Recovery(h, profile, $"{week} strength workouts in the last 7 days — weekly goal hit. Rest up today.", reasons);
        }

        var ctx = new Ctx(h, profile, factor, levelShift, feel, challenge);
        var ready = Big.Where(m => (h.DaysSince(m) ?? 99) >= 2).ToList();
        bool coreReady = (h.DaysSince(Muscle.Core) ?? 99) >= 1;

        foreach (var m in Big.Except(ready))
            reasons.Add($"{Fmt.Group(m)} trained {DaysText(h.DaysSince(m) ?? 0)} — still recovering (48h rule).");

        if (ready.Count == Big.Length) return FullBody(ctx, coreReady, reasons);
        if (ready.Count > 0) return Focus(ctx, ready, coreReady, reasons);
        return CardioCore(ctx, coreReady, reasons);
    }

    /// <summary>Target for an exercise added mid-workout (swap / add).</summary>
    public static PlannedExercise Suggest(SaveData data, DateOnly today, ExerciseDef def)
    {
        var ctx = new Ctx(new TrainingHistory(data.Sessions, today), data.Profile!, 1.0, 0, null, null);
        return Prescribe(ctx, def, BaseSets(def));
    }

    // ── Plan builders ────────────────────────────────────────────────

    private static DayPlan FirstDay(TrainingHistory h, Profile p, ChallengeSession? challenge)
    {
        var c = new Ctx(h, p, 0.67, 0, null, challenge);
        var items = new List<PlannedExercise>
        {
            Prescribe(c, Warmup, 1),
            Prescribe(c, MainExercise(c, ExerciseLibrary.PullChain), 3),
            Prescribe(c, MainExercise(c, ExerciseLibrary.PushChain), 3),
            Prescribe(c, MainExercise(c, ExerciseLibrary.SquatChain), 3),
            Prescribe(c, ExerciseLibrary.ChainAt(ExerciseLibrary.CoreChain, ExerciseLibrary.LevelOf(p, ExerciseLibrary.CoreChain)), 2),
        };
        var reasons = new List<string>
        {
            "First workout! Short and sweet: learn each movement and see where you're at.",
            "Leave a rep or two in the tank on every set. Log what you actually did — the coach adjusts from there.",
            "Tip: take the Proving Ground fitness test in the next few days to get personal goals."
        };
        ApplyChallenge(c, items, [Muscle.Pull, Muscle.Push, Muscle.Legs, Muscle.Core], reasons);

        return new DayPlan
        {
            Kind = PlanKind.FirstDay,
            Title = "Fresh Off the Bus",
            Subtitle = "First mission · learn the moves",
            Heat = 1,
            Items = items,
            Reasons = reasons
        };
    }

    private static DayPlan FullBody(Ctx c, bool coreReady, List<string> reasons)
    {
        var items = new List<PlannedExercise>
        {
            Prescribe(c, Warmup, 1),
            Prescribe(c, MainExercise(c, ExerciseLibrary.PullChain), 3),
            Prescribe(c, MainExercise(c, ExerciseLibrary.PushChain), 3),
            Prescribe(c, MainExercise(c, ExerciseLibrary.SquatChain), 3),
        };

        items.AddRange(PickAccessories(c, Muscle.Legs, 1).Select(e => Prescribe(c, e, BaseSets(e))));

        var upper = ExerciseLibrary.AccessoryOptions(Muscle.Pull, c.P, c.LevelShift)
            .Concat(ExerciseLibrary.AccessoryOptions(Muscle.Push, c.P, c.LevelShift))
            .OrderByDescending(e => c.H.DaysSinceExercise(e.Id) ?? 9999)
            .First();
        items.Add(Prescribe(c, upper, BaseSets(upper)));

        if (coreReady)
            items.AddRange(PickAccessories(c, Muscle.Core, 1).Select(e => Prescribe(c, e, BaseSets(e))));

        reasons.Insert(0, "Everything is recovered — full-body day. The best bang for your buck as a beginner.");
        var groups = coreReady ? new[] { Muscle.Pull, Muscle.Push, Muscle.Legs, Muscle.Core } : Big;
        ApplyChallenge(c, items, groups, reasons);

        return new DayPlan
        {
            Kind = PlanKind.FullBody,
            Title = "The Big Score",
            Subtitle = "Full body · heavy & skill work",
            Heat = Heat(c, 3),
            Items = items,
            Reasons = reasons
        };
    }

    private static DayPlan Focus(Ctx c, List<Muscle> ready, bool coreReady, List<string> reasons)
    {
        var items = new List<PlannedExercise> { Prescribe(c, Warmup, 1) };
        int extras = ready.Count == 1 ? 2 : 1;

        foreach (var m in ready)
        {
            items.Add(Prescribe(c, MainExercise(c, ExerciseLibrary.MainChainFor(m)), 3));
            items.AddRange(PickAccessories(c, m, extras).Select(e => Prescribe(c, e, BaseSets(e))));
        }

        if (coreReady)
            items.AddRange(PickAccessories(c, Muscle.Core, 1).Select(e => Prescribe(c, e, BaseSets(e))));

        if (ready.Count == 1 && c.Feel != Feel.Sore)
        {
            var ride = ready[0] == Muscle.Legs
                ? Prescribe(c, ExerciseLibrary.Get("bike-easy"), 1)
                : PickRide(c, allowHills: false);
            if (ride.Def.Id == "bike-easy")
            {
                ride.Target = Math.Min(ride.Target, 12);
                ride.Note = "Finisher — easy pace, effort 3–4/10.";
            }
            items.Add(ride);
        }

        var groups = coreReady ? ready.Append(Muscle.Core).ToArray() : ready.ToArray();
        ApplyChallenge(c, items, groups, reasons);

        bool push = ready.Contains(Muscle.Push), pull = ready.Contains(Muscle.Pull), legs = ready.Contains(Muscle.Legs);
        var (title, subtitle) = (push, pull, legs) switch
        {
            (true, true, false) => ("Upper Hand", "Upper body · push + pull"),
            (false, false, true) => ("Leg It", "Lower body · squat + hinge"),
            (true, false, false) => ("Push Your Luck", "Push · chest, shoulders, triceps"),
            (false, true, false) => ("Pulling Strings", "Pull · back, biceps, grip"),
            _ => ("Split Job", string.Join(" + ", ready.Select(Fmt.Group)) + " focus")
        };

        reasons.Insert(0, $"Training what's recovered: {string.Join(", ", ready.Select(Fmt.Group))}.");
        return new DayPlan
        {
            Kind = PlanKind.Focus,
            Title = title,
            Subtitle = subtitle,
            Heat = Heat(c, 3),
            Items = items,
            Reasons = reasons
        };
    }

    private static DayPlan CardioCore(Ctx c, bool coreReady, List<string> reasons)
    {
        var ride = PickRide(c, allowHills: (c.H.DaysSince(Muscle.Legs) ?? 99) >= 1);
        var items = new List<PlannedExercise> { ride };

        if (coreReady)
            items.AddRange(PickAccessories(c, Muscle.Core, 2).Select(e => Prescribe(c, e, BaseSets(e))));

        reasons.Insert(0, "Your big muscles need another day, so today is engine work: bike + core.");
        if (coreReady) ApplyChallenge(c, items, [Muscle.Core], reasons);

        bool hard = ride.Def.Id != "bike-easy";
        return new DayPlan
        {
            Kind = PlanKind.CardioCore,
            Title = "Getaway Driver",
            Subtitle = $"{ride.Def.Name} + core",
            Heat = Heat(c, hard ? 3 : 2),
            Items = items,
            Reasons = reasons
        };
    }

    private static DayPlan Recovery(TrainingHistory h, Profile p, string why, List<string> reasons)
    {
        var c = new Ctx(h, p, 0.7, 0, Feel.Sore, null);
        var ride = Prescribe(c, ExerciseLibrary.Get("bike-easy"), 1);
        ride.Target = Math.Min(Math.Max(ride.Target, 10), 15);
        ride.Note = "Effort 2–3/10. Truly easy — this is blood flow, not training.";
        var items = new List<PlannedExercise>
        {
            ride,
            Prescribe(c, ExerciseLibrary.Get("bird-dog"), 2),
        };

        reasons.Insert(0, why);
        reasons.Add("This is optional. A full rest day is totally fine — and it charges your rested XP bonus for next time.");
        reasons.Add("Finish with 5 minutes of easy stretching: hips, hamstrings, chest, shoulders.");
        return new DayPlan
        {
            Kind = PlanKind.Recovery,
            Title = "Lay Low",
            Subtitle = "Active recovery · optional",
            Heat = 1,
            Items = items,
            Reasons = reasons,
            Optional = true,
            CanForce = true
        };
    }

    private static DayPlan DonePlan(TrainingHistory h, Profile p)
    {
        var c = new Ctx(h, p, 0.8, 0, null, null);
        bool rodeToday = h.TodaySessions.Any(s => s.Exercises.Any(e =>
            e.Sets.Count > 0 && ExerciseLibrary.Find(e.ExerciseId) is { Group: Muscle.Cardio, Warmup: false }));

        var items = new List<PlannedExercise>();
        if (!rodeToday)
        {
            var ride = Prescribe(c, ExerciseLibrary.Get("bike-easy"), 1);
            ride.Target = Math.Min(ride.Target, 15);
            ride.Note = "Totally optional bonus. Effort 3/10.";
            items.Add(ride);
        }

        return new DayPlan
        {
            Kind = PlanKind.Done,
            Title = "Mission Complete",
            Subtitle = "You already trained today",
            Heat = 1,
            Items = items,
            Optional = true,
            Reasons =
            {
                "Today's work is done. Eat some protein, drink water, and get good sleep — that's when you get stronger.",
                "Every rest day adds to your rested XP bonus for the next workout."
            }
        };
    }

    // ── Challenge ────────────────────────────────────────────────────

    /// <summary>Swaps the challenge in for its group's main slot (or adds it) when that group is on today's menu.</summary>
    private static void ApplyChallenge(Ctx c, List<PlannedExercise> items, Muscle[] groupsToday, List<string> reasons)
    {
        if (c.Challenge is not { } ch || !groupsToday.Contains(ch.Def.Group)) return;
        if (ch.Def.Group == Muscle.Core && (c.H.DaysSince(Muscle.Core) ?? 99) < ch.Def.RecoveryDays) return;

        var plan = ChallengeBook.Plan(ch);
        if (!ch.Def.ReplacesMain)
        {
            items.Add(plan);
            reasons.Add($"{ch.Def.Icon} {ch.Def.Name}: {ch.Label}. It's the finisher, so your strength work comes first.");
            return;
        }

        int index = items.FindIndex(i => i.Def.Group == ch.Def.Group && !i.Def.Warmup
                                          && (i.Def.Chain == ExerciseLibrary.MainChainFor(ch.Def.Group) || ch.Def.Group == Muscle.Core));
        if (index >= 0) items.RemoveAt(index);

        int insertAt = items.Count > 0 && items[0].Def.Warmup ? 1 : 0;
        items.Insert(insertAt, plan);
        reasons.Add($"{ch.Def.Icon} {ch.Def.Name}: {ch.Label}. It goes first so you're fresh for the max set.");
    }

    // ── Helpers ──────────────────────────────────────────────────────

    private static ExerciseDef Warmup => ExerciseLibrary.Get("bike-warmup");

    private static int BaseSets(ExerciseDef def) =>
        def.Measure == Measure.Minutes ? 1 : def.Chain is not null ? 3 : 2;

    private static ExerciseDef MainExercise(Ctx c, string chain) =>
        ExerciseLibrary.ChainAt(chain, Math.Max(1, ExerciseLibrary.LevelOf(c.P, chain) + c.LevelShift));

    /// <summary>Least-recently-done first, so the program rotates on its own. Newly unlocked rungs come up quickly.</summary>
    private static List<ExerciseDef> PickAccessories(Ctx c, Muscle group, int count) =>
        ExerciseLibrary.AccessoryOptions(group, c.P, c.LevelShift)
            .OrderByDescending(e => c.H.DaysSinceExercise(e.Id) ?? 9999)
            .Take(count)
            .ToList();

    /// <summary>One hard ride (intervals / tempo / hills, rotating) every ~2 days when fresh; otherwise an easy ride.</summary>
    private static PlannedExercise PickRide(Ctx c, bool allowHills)
    {
        int? lastHard = HardRides.Select(id => c.H.DaysSinceExercise(id)).Where(d => d is not null).Min();
        bool canGoHard = c.Feel != Feel.Sore && c.Factor >= 0.9 && (lastHard ?? 99) >= 2;

        if (!canGoHard)
        {
            var easy = Prescribe(c, ExerciseLibrary.Get("bike-easy"), 1);
            easy.Note ??= "Effort 3–4/10 — the talk test should be easy.";
            return easy;
        }

        var pick = HardRides
            .Where(id => allowHills || id != "bike-hills")
            .OrderByDescending(id => c.H.DaysSinceExercise(id) ?? 9999)
            .First();
        return Prescribe(c, ExerciseLibrary.Get(pick), 1);
    }

    private static PlannedExercise Prescribe(Ctx c, ExerciseDef def, int baseSets)
    {
        int sets = def.Measure == Measure.Minutes
            ? 1
            : Math.Max(1, (int)Math.Round(baseSets * c.Factor, MidpointRounding.AwayFromZero));
        string? note = null;
        int target;

        var last = c.H.Last(def.Id);

        if (def.Warmup)
        {
            target = def.Max;
        }
        else if (last is null)
        {
            target = def.Min;
            if (def.Chain is not null) note = "New move — nail the form before chasing reps.";
            if (ExerciseLibrary.IsBike(def)) note = def.Zone;
        }
        else
        {
            var (log, session) = last.Value;
            int low = log.Sets.Min();
            int high = log.Sets.Max();
            int bump = session.Effort switch
            {
                Effort.Easy => def.Step * 2,
                Effort.TooHard => 0,
                _ => def.Step
            };

            if (def.Measure == Measure.Minutes)
            {
                // bike: effort rating (1–10) from last time fine-tunes the jump
                if (log.Rpe is >= 9) bump = 0;
                else if (log.Rpe is { } rpe && rpe <= 5 && def.Id != "bike-easy") bump = def.Step * 2;
                target = Math.Clamp(high + bump, def.Min, def.Max);
                note = def.Zone;
            }
            else if (low >= def.Max)
            {
                target = def.Max;
                if (def.Chain is null || def.Level >= ExerciseLibrary.ChainOf(def.Chain).Count)
                {
                    if (sets < 4)
                    {
                        sets++;
                        note = "You maxed the range last time — bonus set added. Slow the lowering down to make it harder.";
                    }
                }
                else
                {
                    note = "Hit the top of the range on 2+ sets to unlock the next, harder rung.";
                }
            }
            else if (high < def.Min)
            {
                target = def.Min;
                note = def.Chain is not null
                    ? "This was tough last time. If you can't hit the minimum again, drop a rung in Stats → Skill paths."
                    : "Tough last time — aim for the minimum with clean form.";
            }
            else
            {
                target = Math.Clamp(low + bump, def.Min, def.Max);
            }
        }

        if (c.Factor < 0.8 && !def.Warmup)
            target = Math.Max(def.Min, (int)Math.Round(target * Math.Min(1.0, c.Factor + 0.2)));

        return new PlannedExercise { Def = def, Sets = sets, Target = target, Note = note };
    }

    private static int Heat(Ctx c, int baseHeat)
    {
        int heat = baseHeat;
        if (c.Feel == Feel.Fresh && c.Factor >= 1) heat++;
        if (c.Challenge is not null) heat++;
        if (c.Factor < 0.8) heat--;
        return Math.Clamp(heat, 1, 5);
    }

    private static string DaysText(int days) => days switch
    {
        0 => "today",
        1 => "yesterday",
        _ => $"{days} days ago"
    };
}

/// <summary>Read-only queries over workout history, relative to a given day.</summary>
internal sealed class TrainingHistory
{
    public DateOnly Today { get; }

    /// <summary>Sessions before today, oldest first.</summary>
    public List<WorkoutSession> Past { get; }

    public List<WorkoutSession> TodaySessions { get; }

    public TrainingHistory(IEnumerable<WorkoutSession> sessions, DateOnly today)
    {
        Today = today;
        var real = sessions.Where(s => s.Exercises.Any(e => e.Sets.Count > 0)).OrderBy(s => s.Date).ToList();
        Past = real.Where(s => s.Date < today).ToList();
        TodaySessions = real.Where(s => s.Date == today).ToList();
    }

    public static bool Trains(WorkoutSession s, Muscle group) =>
        s.Exercises.Any(e => e.Sets.Count > 0
                             && ExerciseLibrary.Find(e.ExerciseId) is { } d
                             && d.Group == group
                             && !d.Warmup);

    public static bool IsStrength(WorkoutSession s) =>
        Trains(s, Muscle.Push) || Trains(s, Muscle.Pull) || Trains(s, Muscle.Legs);

    public int? DaysSince(Muscle group)
    {
        for (int i = Past.Count - 1; i >= 0; i--)
            if (Trains(Past[i], group))
                return Dates.Between(Past[i].Date, Today);
        return null;
    }

    public int? DaysSinceExercise(string id)
    {
        for (int i = Past.Count - 1; i >= 0; i--)
            if (Past[i].Exercises.Any(e => e.ExerciseId == id && e.Sets.Count > 0))
                return Dates.Between(Past[i].Date, Today);
        return null;
    }

    /// <summary>Most recent regular log of an exercise (challenge sets and tests don't drive normal progression).</summary>
    public (ExerciseLog Log, WorkoutSession Session)? Last(string id)
    {
        for (int i = Past.Count - 1; i >= 0; i--)
        {
            if (Past[i].Kind == PlanKind.Test) continue;
            var log = Past[i].Exercises.LastOrDefault(e => e.ExerciseId == id && e.Sets.Count > 0 && e.Tag is null);
            if (log is not null) return (log, Past[i]);
        }
        return null;
    }

    /// <summary>Consecutive strength days ending yesterday.</summary>
    public int StrengthStreak()
    {
        var days = Past.Where(IsStrength).Select(s => s.Date).ToHashSet();
        int n = 0;
        var d = Today.AddDays(-1);
        while (days.Contains(d))
        {
            n++;
            d = d.AddDays(-1);
        }
        return n;
    }

    public int StrengthDaysInLast7() =>
        Past.Where(s => Dates.Between(s.Date, Today) <= 7 && IsStrength(s)).Select(s => s.Date).Distinct().Count();
}
