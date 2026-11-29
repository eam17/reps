using RepCity.Models;

namespace RepCity.Services;

/// <summary>A progression ladder for one movement pattern. Hitting the top of a rung's range unlocks the next, harder rung.</summary>
public sealed record ChainInfo(string Id, string Name, Muscle Group, bool Main, int DefaultLevel);

/// <summary>
/// Every exercise the coach can program, built around the gear on hand:
/// 30 lb dumbbells, 1-gallon jugs, a pullup bar, floor/wall/counter/couch, and an exercise bike.
///
/// Strength style: low rep ranges, and progress = a harder variation (heavier, one-sided, slower,
/// or a tougher bodyweight lever) rather than endless reps. Jug moves stay higher-rep because jugs can't get heavier.
/// </summary>
public static class ExerciseLibrary
{
    public const string PushChain = "push";
    public const string PullChain = "pull";
    public const string SquatChain = "squat";
    public const string HingeChain = "hinge";
    public const string PressChain = "press";
    public const string RowChain = "row";
    public const string CoreChain = "core";
    public const string CurlChain = "curl";
    public const string TricepsChain = "triceps";

    public static readonly IReadOnlyList<ChainInfo> ChainInfos =
    [
        new(PullChain, "Pullup Path", Muscle.Pull, true, 3),
        new(PushChain, "Pushup Path", Muscle.Push, true, 3),
        new(SquatChain, "Squat Path", Muscle.Legs, true, 1),
        new(HingeChain, "Hinge Path", Muscle.Legs, false, 2),
        new(RowChain, "Row Path", Muscle.Pull, false, 1),
        new(PressChain, "Overhead Path", Muscle.Push, false, 1),
        new(CoreChain, "Core Path", Muscle.Core, false, 1),
        new(CurlChain, "Biceps Path", Muscle.Pull, false, 1),
        new(TricepsChain, "Triceps Path", Muscle.Push, false, 1),
    ];

    public static readonly IReadOnlyList<ExerciseDef> All = new List<ExerciseDef>
    {
        // ── Pushup path (main) ───────────────────────────────────────
        new() { Id = "wall-pushup", Name = "Wall Pushups", Group = Muscle.Push, Chain = PushChain, Level = 1,
            Min = 8, Max = 15, Equipment = "Wall", Icon = "🧱",
            Cue = "Hands on the wall at shoulder height, walk your feet back. One straight line head to heels, chest to the wall, push away." },
        new() { Id = "incline-pushup", Name = "Counter Pushups", Group = Muscle.Push, Chain = PushChain, Level = 2,
            Min = 6, Max = 12, Equipment = "Kitchen counter or sturdy table", Icon = "🪑",
            Cue = "Hands on the counter edge, feet back. Squeeze your glutes so your hips don't sag. Chest to the edge, press back up." },
        new() { Id = "knee-pushup", Name = "Knee Pushups", Group = Muscle.Push, Chain = PushChain, Level = 3,
            Min = 5, Max = 10, Equipment = "Floor (pad your knees)", Icon = "💪",
            Cue = "Knees down, hips pushed forward so knees-to-shoulders is one straight line. Elbows about 45° from your sides. Chest to a fist above the floor." },
        new() { Id = "pushup-negative", Name = "Pushup Negatives", Group = Muscle.Push, Chain = PushChain, Level = 4,
            Min = 3, Max = 6, Equipment = "Floor", Icon = "⬇️",
            Cue = "Start at the top of a full pushup. Lower for a slow 4-count all the way down. Drop to your knees to get back up, reset, repeat." },
        new() { Id = "pushup", Name = "Full Pushups", Group = Muscle.Push, Chain = PushChain, Level = 5,
            Min = 3, Max = 8, Equipment = "Floor", Icon = "🔥",
            Cue = "Body rigid like a plank, chest to a fist above the floor, press up. Stop a rep before your form breaks." },
        new() { Id = "decline-pushup", Name = "Feet-Up Pushups", Group = Muscle.Push, Chain = PushChain, Level = 6,
            Min = 4, Max = 8, Equipment = "Couch or chair", Icon = "🚀",
            Cue = "Feet up on a couch or chair, hands on the floor. More of your bodyweight on your arms." },
        new() { Id = "archer-pushup", Name = "Archer Pushups", Group = Muscle.Push, Chain = PushChain, Level = 7,
            Min = 3, Max = 6, PerSide = true, Equipment = "Floor", Icon = "🏹",
            Cue = "Hands extra wide. Lower toward one hand while the other arm stays straight and helps. The road to one-arm pushups." },

        // ── Pullup path (main) ───────────────────────────────────────
        new() { Id = "dead-hang", Name = "Dead Hang", Group = Muscle.Pull, Chain = PullChain, Level = 1,
            Measure = Measure.Seconds, Min = 10, Max = 40, Step = 5, Equipment = "Pullup bar", Icon = "🐒",
            Cue = "Grab the bar shoulder-width, lift your feet, arms straight. Breathe and hold. Builds the grip and shoulders for everything after." },
        new() { Id = "scap-pull", Name = "Scapular Pulls", Group = Muscle.Pull, Chain = PullChain, Level = 2,
            Min = 5, Max = 10, Equipment = "Pullup bar", Icon = "🧲",
            Cue = "From a dead hang, pull your shoulders down and back without bending your arms. You'll rise an inch. Hold 1 second, relax, repeat." },
        new() { Id = "negative-pullup", Name = "Negative Pullups", Group = Muscle.Pull, Chain = PullChain, Level = 3,
            Min = 3, Max = 6, Equipment = "Pullup bar + chair", Icon = "⬇️",
            Cue = "Use a chair to get your chin over the bar. Lower as slowly as you can — aim for 3–5 seconds. Step back up and repeat." },
        new() { Id = "slow-negative", Name = "Slow Negatives", Group = Muscle.Pull, Chain = PullChain, Level = 4,
            Min = 3, Max = 5, Equipment = "Pullup bar + chair", Icon = "🐢",
            Cue = "Same as negatives, but fight gravity for 6+ seconds every rep. Pause at the top for 1–2 seconds first." },
        new() { Id = "top-hold-negative", Name = "Top Hold + Negative", Group = Muscle.Pull, Chain = PullChain, Level = 5,
            Min = 3, Max = 5, Equipment = "Pullup bar + chair", Icon = "⏸️",
            Cue = "Chin over the bar, hold 5 seconds, then lower as slowly as you can. Last stop before your first real pullup." },
        new() { Id = "pullup", Name = "Pullups", Group = Muscle.Pull, Chain = PullChain, Level = 6,
            Min = 1, Max = 6, Equipment = "Pullup bar", Icon = "🏆",
            Cue = "From a dead hang, pull until your chin clears the bar. Control the way down. Singles count." },
        new() { Id = "weighted-pullup", Name = "Weighted Pullups", Group = Muscle.Pull, Chain = PullChain, Level = 7,
            Min = 2, Max = 5, Equipment = "Pullup bar + 30 lb dumbbell", Icon = "⚓",
            Cue = "Squeeze a 30 lb dumbbell between your feet (or wear a backpack with the jugs). Same strict pullup." },

        // ── Squat path (main) ────────────────────────────────────────
        new() { Id = "bw-squat", Name = "Bodyweight Squats", Group = Muscle.Legs, Chain = SquatChain, Level = 1,
            Min = 8, Max = 15, Equipment = "Bodyweight", Icon = "🦵",
            Cue = "Feet shoulder-width, sit back and down like into a chair, chest up, knees track over toes. Hold a counter for balance if needed." },
        new() { Id = "goblet-squat", Name = "Goblet Squats", Group = Muscle.Legs, Chain = SquatChain, Level = 2,
            Min = 6, Max = 12, Equipment = "One 30 lb dumbbell", Icon = "🏋️",
            Cue = "Hold one dumbbell vertically against your chest. Sit down between your knees, elbows inside knees, stand tall." },
        new() { Id = "tempo-goblet", Name = "Tempo Goblet Squats", Group = Muscle.Legs, Chain = SquatChain, Level = 3,
            Min = 5, Max = 8, Equipment = "One 30 lb dumbbell", Icon = "⏱️",
            Cue = "4 seconds down, 2-second pause at the bottom, drive up hard. Slow reps make a light weight heavy." },
        new() { Id = "split-squat", Name = "Split Squats", Group = Muscle.Legs, Chain = SquatChain, Level = 4,
            Min = 6, Max = 10, PerSide = true, Equipment = "Both 30 lb dumbbells", Icon = "🦵",
            Cue = "Long staggered stance, a dumbbell in each hand. Drop your back knee toward the floor, front shin mostly vertical." },
        new() { Id = "bulgarian", Name = "Bulgarian Split Squats", Group = Muscle.Legs, Chain = SquatChain, Level = 5,
            Min = 5, Max = 8, PerSide = true, Equipment = "Couch + both 30s", Icon = "🔥",
            Cue = "Rear foot up on a couch, a dumbbell in each hand. Lower until your front thigh is about parallel. Brutal — in a good way." },
        new() { Id = "pistol-negative", Name = "Pistol Negatives", Group = Muscle.Legs, Chain = SquatChain, Level = 6,
            Min = 3, Max = 6, PerSide = true, Equipment = "Couch", Icon = "🎯",
            Cue = "Stand on one leg in front of the couch, other leg out front. Lower yourself on one leg as slowly as you can, sit, stand up on both." },

        // ── Hinge path ───────────────────────────────────────────────
        new() { Id = "glute-bridge", Name = "Weighted Glute Bridges", Group = Muscle.Legs, Chain = HingeChain, Level = 1,
            Min = 8, Max = 15, Equipment = "30 lb dumbbell on hips", Icon = "🌉",
            Cue = "On your back, feet flat, dumbbell on your hips. Drive your hips up and squeeze your glutes hard for 2 seconds at the top." },
        new() { Id = "db-rdl", Name = "Romanian Deadlifts", Group = Muscle.Legs, Chain = HingeChain, Level = 2,
            Min = 6, Max = 12, Equipment = "Both 30 lb dumbbells", Icon = "🏋️",
            Cue = "Soft knees, push your hips back, slide the dumbbells down your thighs until your hamstrings stretch. Flat back. Squeeze glutes to stand." },
        new() { Id = "sl-rdl", Name = "Single-Leg RDLs", Group = Muscle.Legs, Chain = HingeChain, Level = 3,
            Min = 5, Max = 10, PerSide = true, Equipment = "One 30 lb dumbbell", Icon = "🦩",
            Cue = "Dumbbell in the hand opposite your standing leg. Hinge forward as the back leg rises, hips square. Touch a wall for balance at first." },
        new() { Id = "sl-rdl-heavy", Name = "Heavy Single-Leg RDLs", Group = Muscle.Legs, Chain = HingeChain, Level = 4,
            Min = 4, Max = 8, PerSide = true, Equipment = "Both 30 lb dumbbells", Icon = "🦩",
            Cue = "Same move, a dumbbell in each hand — 60 lb on one leg. Slow and controlled." },
        new() { Id = "nordic-negative", Name = "Nordic Curl Negatives", Group = Muscle.Legs, Chain = HingeChain, Level = 5,
            Min = 3, Max = 5, Equipment = "Couch to hook your feet", Icon = "🧗",
            Cue = "Kneel on a pad, heels hooked under the couch. Keep hips straight and lower your body forward as slowly as possible. Catch yourself with your hands." },

        // ── Row path ─────────────────────────────────────────────────
        new() { Id = "db-row", Name = "One-Arm Dumbbell Rows", Group = Muscle.Pull, Chain = RowChain, Level = 1,
            Min = 8, Max = 12, PerSide = true, Equipment = "30 lb dumbbell + couch", Icon = "🚣",
            Cue = "Hand and knee on a couch, back flat. Pull the dumbbell toward your hip, squeeze your shoulder blade back, lower slowly." },
        new() { Id = "bent-row", Name = "Bent-Over Rows", Group = Muscle.Pull, Chain = RowChain, Level = 2,
            Min = 6, Max = 10, Equipment = "Both 30 lb dumbbells", Icon = "🚣",
            Cue = "Hinge to about 45° with a flat back. Pull both dumbbells to your ribs, pause, lower with control." },
        new() { Id = "pause-row", Name = "Pause Rows", Group = Muscle.Pull, Chain = RowChain, Level = 3,
            Min = 5, Max = 8, PerSide = true, Equipment = "30 lb dumbbell + couch", Icon = "⏸️",
            Cue = "One-arm row, but hold the top for 3 full seconds and take 3 seconds to lower. Makes 30 lb feel like 45." },
        new() { Id = "table-row", Name = "Table Rows", Group = Muscle.Pull, Chain = RowChain, Level = 4,
            Min = 4, Max = 10, Equipment = "Very sturdy table", Icon = "🛠️",
            Cue = "Lie under a sturdy table, grab the edge, body straight, pull your chest to the edge. Only use a table that can't tip!" },
        new() { Id = "table-row-feet-up", Name = "Feet-Up Table Rows", Group = Muscle.Pull, Chain = RowChain, Level = 5,
            Min = 4, Max = 8, Equipment = "Sturdy table + chair", Icon = "🛠️",
            Cue = "Same, with your feet up on a chair so your body is level. Pull hard, pause at the top." },

        // ── Overhead path ────────────────────────────────────────────
        new() { Id = "jug-press", Name = "Jug Overhead Press", Group = Muscle.Push, Chain = PressChain, Level = 1,
            Min = 8, Max = 12, Equipment = "Two gallon jugs", Icon = "🫙",
            Cue = "Stand tall, brace your abs, press the jugs overhead until your arms are straight. No leaning back." },
        new() { Id = "pike-pushup", Name = "Pike Pushups", Group = Muscle.Push, Chain = PressChain, Level = 2,
            Min = 4, Max = 10, Equipment = "Floor", Icon = "🔺",
            Cue = "Hips high in an upside-down V. Lower the top of your head toward the floor between your hands, press back up. Bodyweight shoulder press." },
        new() { Id = "db-press-1arm", Name = "One-Arm DB Press", Group = Muscle.Push, Chain = PressChain, Level = 3,
            Min = 4, Max = 8, PerSide = true, Equipment = "30 lb dumbbell", Icon = "🏋️",
            Cue = "Half-kneeling, press the 30 overhead with one arm, ribs down, no leaning. Heavy for a beginner — that's the point." },
        new() { Id = "elevated-pike", Name = "Elevated Pike Pushups", Group = Muscle.Push, Chain = PressChain, Level = 4,
            Min = 4, Max = 8, Equipment = "Couch or chair", Icon = "🔺",
            Cue = "Feet up on the couch, hips stacked over your shoulders. Lower your head between your hands, press up." },
        new() { Id = "wall-handstand", Name = "Wall Handstand Hold", Group = Muscle.Push, Chain = PressChain, Level = 5,
            Measure = Measure.Seconds, Min = 10, Max = 40, Step = 5, Equipment = "Wall", Icon = "🤸",
            Cue = "Walk your feet up the wall, belly facing it, arms locked. Hold, breathe, walk down with control." },

        // ── Core path ────────────────────────────────────────────────
        new() { Id = "dead-bug", Name = "Dead Bugs", Group = Muscle.Core, Chain = CoreChain, Level = 1,
            Min = 6, Max = 10, PerSide = true, Equipment = "Floor", Icon = "🐞",
            Cue = "On your back, arms up, knees at 90°. Slowly lower the opposite arm and leg while your lower back stays pressed into the floor." },
        new() { Id = "hollow-hold", Name = "Hollow Hold", Group = Muscle.Core, Chain = CoreChain, Level = 2,
            Measure = Measure.Seconds, Min = 10, Max = 40, Step = 5, Equipment = "Floor", Icon = "🍌",
            Cue = "On your back, lower back glued down, lift shoulders and legs a few inches. Bend your knees to make it easier." },
        new() { Id = "hanging-knee-raise", Name = "Hanging Knee Raises", Group = Muscle.Core, Chain = CoreChain, Level = 3,
            Min = 5, Max = 12, Equipment = "Pullup bar", Icon = "🐒",
            Cue = "Hang from the bar, pull your knees up to your chest by curling your pelvis. No swinging. Also builds grip." },
        new() { Id = "hanging-leg-raise", Name = "Hanging Leg Raises", Group = Muscle.Core, Chain = CoreChain, Level = 4,
            Min = 4, Max = 10, Equipment = "Pullup bar", Icon = "🦵",
            Cue = "Straight legs up to hip height or higher, slow on the way down." },
        new() { Id = "toes-to-bar", Name = "Toes to Bar", Group = Muscle.Core, Chain = CoreChain, Level = 5,
            Min = 3, Max = 8, Equipment = "Pullup bar", Icon = "🦶",
            Cue = "Bring your toes all the way to the bar with control. Elite core strength." },

        // ── Biceps path ──────────────────────────────────────────────
        new() { Id = "jug-curl", Name = "Jug Biceps Curls", Group = Muscle.Pull, Chain = CurlChain, Level = 1,
            Min = 10, Max = 15, Equipment = "Two gallon jugs", Icon = "🫙",
            Cue = "Elbows pinned to your sides. Curl, squeeze, lower for a slow 3-count." },
        new() { Id = "hammer-curl", Name = "Hammer Curls", Group = Muscle.Pull, Chain = CurlChain, Level = 2,
            Min = 4, Max = 8, PerSide = true, Equipment = "30 lb dumbbell", Icon = "🔨",
            Cue = "Palm facing in, curl the 30 without swinging your body. Alternate arms. Heavy and short — your style." },
        new() { Id = "chin-negative", Name = "Chin-up Negatives", Group = Muscle.Pull, Chain = CurlChain, Level = 3,
            Min = 3, Max = 5, Equipment = "Pullup bar + chair", Icon = "⬇️",
            Cue = "Palms facing you, chin over the bar, lower as slowly as you can. Bodyweight biceps work." },

        // ── Triceps path ─────────────────────────────────────────────
        new() { Id = "jug-triceps", Name = "Jug Triceps Extensions", Group = Muscle.Push, Chain = TricepsChain, Level = 1,
            Min = 10, Max = 15, Equipment = "One gallon jug", Icon = "🫙",
            Cue = "One jug in both hands overhead. Bend your elbows to lower it behind your head, then straighten." },
        new() { Id = "db-overhead-ext", Name = "DB Overhead Extensions", Group = Muscle.Push, Chain = TricepsChain, Level = 2,
            Min = 6, Max = 10, Equipment = "One 30 lb dumbbell", Icon = "🏋️",
            Cue = "Hold the 30 by one end with both hands overhead. Lower behind your head, elbows pointing forward, extend." },
        new() { Id = "diamond-pushup", Name = "Diamond Pushups", Group = Muscle.Push, Chain = TricepsChain, Level = 3,
            Min = 4, Max = 10, Equipment = "Floor (knees OK)", Icon = "💎",
            Cue = "Hands close together under your chest. Elbows brush your sides. Do them from your knees until full ones are possible." },

        // ── Standalone accessories ───────────────────────────────────
        new() { Id = "floor-press", Name = "Dumbbell Floor Press", Group = Muscle.Push,
            Min = 6, Max = 10, Equipment = "Both 30 lb dumbbells", Icon = "🏋️",
            Cue = "Lie on the floor, knees bent. Press the dumbbells up, lower until your upper arms touch the floor. Pause, press." },
        new() { Id = "jug-lateral", Name = "Jug Lateral Raises", Group = Muscle.Push,
            Min = 10, Max = 15, Equipment = "Two gallon jugs", Icon = "🫙",
            Cue = "Slight bend in the elbows, raise the jugs out to shoulder height. 3 seconds down. Light weight — make it count." },
        new() { Id = "jug-reverse-fly", Name = "Jug Reverse Flys", Group = Muscle.Pull,
            Min = 10, Max = 15, Equipment = "Two gallon jugs", Icon = "🦅",
            Cue = "Hinge forward, arms slightly bent. Raise the jugs out to your sides and squeeze your upper back. Pause at the top." },
        new() { Id = "reverse-lunge", Name = "Reverse Lunges", Group = Muscle.Legs,
            Min = 6, Max = 10, PerSide = true, Equipment = "Both 30 lb dumbbells", Icon = "🦵",
            Cue = "A dumbbell in each hand. Step back, lower your back knee toward the floor, push through your front heel to return." },
        new() { Id = "calf-raise", Name = "Single-Leg Calf Raises", Group = Muscle.Legs,
            Min = 6, Max = 12, PerSide = true, Equipment = "30 lb dumbbell + step", Icon = "🦶",
            Cue = "One foot on a step edge, dumbbell in the same-side hand, other hand on the wall. Full stretch, rise high, pause." },
        new() { Id = "plank", Name = "Plank", Group = Muscle.Core,
            Measure = Measure.Seconds, Min = 20, Max = 60, Step = 5, Equipment = "Floor", Icon = "🧱",
            Cue = "Forearms down, body straight, squeeze glutes and abs hard. Drop to your knees if your hips sag." },
        new() { Id = "side-plank", Name = "Side Plank", Group = Muscle.Core,
            Measure = Measure.Seconds, Min = 15, Max = 40, Step = 5, PerSide = true, Equipment = "Floor", Icon = "📐",
            Cue = "On your forearm, hips lifted in a straight line. Bottom knee down to make it easier." },
        new() { Id = "bird-dog", Name = "Bird Dogs", Group = Muscle.Core,
            Min = 6, Max = 10, PerSide = true, Equipment = "Floor", Icon = "🐕",
            Cue = "On hands and knees, reach opposite arm and leg out long, hold 2 seconds. Hips stay square. Great on recovery days." },
        new() { Id = "farmer-carry", Name = "Farmer's Carry", Group = Muscle.Core, Secondary = [Muscle.Pull, Muscle.Legs],
            Measure = Measure.Seconds, Min = 30, Max = 60, Step = 10, Equipment = "Both 30 lb dumbbells", Icon = "🧳",
            Cue = "A dumbbell in each hand, stand tall, walk laps with short steps. Shoulders down. Heavy grip work for your pullups." },
        new() { Id = "suitcase-carry", Name = "Suitcase Carry", Group = Muscle.Core, Secondary = [Muscle.Pull],
            Measure = Measure.Seconds, Min = 20, Max = 45, Step = 5, PerSide = true, Equipment = "One 30 lb dumbbell", Icon = "💼",
            Cue = "One dumbbell in one hand, walk without leaning. Your obliques fight to keep you upright." },

        // ── Bike ─────────────────────────────────────────────────────
        new() { Id = "bike-warmup", Name = "Bike Warm-up", Group = Muscle.Cardio, Warmup = true,
            Measure = Measure.Minutes, Min = 5, Max = 5, Equipment = "Exercise bike", Icon = "🚴", Intensity = 0.08,
            Zone = "Easy · effort 3/10",
            Cue = "Easy spin, light resistance. Get the blood moving and your joints warm before lifting." },
        new() { Id = "bike-easy", Name = "Easy Ride", Group = Muscle.Cardio,
            Measure = Measure.Minutes, Min = 10, Max = 40, Step = 3, Equipment = "Exercise bike", Icon = "🚴", Intensity = 0.10,
            Zone = "Easy · effort 3–4/10 · you can talk in full sentences",
            Cue = "Your cardio base. Pick a resistance where you could chat the whole time. Breathing through your nose is a good sign. Too easy is better than too hard here." },
        new() { Id = "bike-tempo", Name = "Tempo Blocks", Group = Muscle.Cardio,
            Measure = Measure.Minutes, Min = 15, Max = 30, Step = 3, Equipment = "Exercise bike", Icon = "🛣️", Intensity = 0.14,
            Zone = "Steady · effort 6/10 · short sentences only",
            Cue = "Blocks of comfortably-hard riding with easy spins between. You can talk, but only in short sentences. Builds your ability to hold a pace." },
        new() { Id = "bike-intervals", Name = "Sprint Intervals", Group = Muscle.Cardio,
            Measure = Measure.Minutes, Min = 12, Max = 24, Step = 2, Equipment = "Exercise bike", Icon = "⚡", Intensity = 0.16,
            Zone = "Hard · effort 8/10 · can't talk during the push",
            Cue = "30 seconds hard, 90 seconds easy, repeated. Hard means you couldn't say a sentence. Easy means truly easy — recover fully." },
        new() { Id = "bike-hills", Name = "Hill Climbs", Group = Muscle.Cardio, Secondary = [Muscle.Legs],
            Measure = Measure.Minutes, Min = 14, Max = 26, Step = 4, Equipment = "Exercise bike", Icon = "⛰️", Intensity = 0.15,
            Zone = "Heavy · effort 7/10 · slow, grinding pedal strokes",
            Cue = "Crank the resistance way up and grind at a slow cadence (about 60 rpm) for 2 minutes, then spin easy. Strength for your legs on the bike." },
        new() { Id = "bike-test", Name = "10-Minute Bike Test", Group = Muscle.Cardio, Hidden = true,
            Measure = Measure.Minutes, Min = 15, Max = 15, Equipment = "Exercise bike", Icon = "⏱️", Intensity = 0.16,
            Zone = "Hardest pace you can hold for 10 minutes · effort 8–9/10",
            Cue = "3 min easy warm-up, then ride as far as you can in 10 minutes at a steady, hard pace — start a little conservative. 2 min easy cool-down." },
    };

    private static readonly Dictionary<string, ExerciseDef> ById = All.ToDictionary(e => e.Id);
    private static readonly Dictionary<string, ChainInfo> ChainById = ChainInfos.ToDictionary(c => c.Id);

    public static ExerciseDef? Find(string id) => ById.GetValueOrDefault(id);

    public static ExerciseDef Get(string id) => ById[id];

    public static ChainInfo? Chain(string id) => ChainById.GetValueOrDefault(id);

    public static IReadOnlyList<ExerciseDef> ChainOf(string chain) =>
        All.Where(e => e.Chain == chain).OrderBy(e => e.Level).ToList();

    public static ExerciseDef ChainAt(string chain, int level)
    {
        var path = ChainOf(chain);
        return path[Math.Clamp(level, 1, path.Count) - 1];
    }

    /// <summary>The user's level on a path (falls back to the path's default for older saves).</summary>
    public static int LevelOf(Profile profile, string chain) =>
        profile.ChainLevels.TryGetValue(chain, out var level) ? level : Chain(chain)?.DefaultLevel ?? 1;

    /// <summary>Standalone (non-path) accessories for a muscle group.</summary>
    public static IEnumerable<ExerciseDef> Standalone(Muscle group) =>
        All.Where(e => e.Group == group && e.Chain is null && !e.Warmup && !e.Hidden);

    /// <summary>Accessory options for a group: the current rung of each non-main path, plus standalone moves.</summary>
    public static IEnumerable<ExerciseDef> AccessoryOptions(Muscle group, Profile profile, int levelShift = 0)
    {
        foreach (var chain in ChainInfos.Where(c => !c.Main && c.Group == group))
            yield return ChainAt(chain.Id, Math.Max(1, LevelOf(profile, chain.Id) + levelShift));
        foreach (var e in Standalone(group))
            yield return e;
    }

    public static string ChainName(string chain) => Chain(chain)?.Name ?? chain;

    public static string MainChainFor(Muscle group) => group switch
    {
        Muscle.Push => PushChain,
        Muscle.Pull => PullChain,
        _ => SquatChain
    };

    public static bool IsBike(ExerciseDef def) => def.Group == Muscle.Cardio;
}
