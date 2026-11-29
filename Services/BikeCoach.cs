namespace RepCity.Services;

public enum RideZone { Easy, Steady, Climb, Hard, Test }

public sealed record RideSegment(string Label, int Seconds, RideZone Zone, string Effort, string Hint);

/// <summary>
/// Guided rides without a heart-rate monitor. Effort is set by feel (1–10) and the talk test:
///   Easy 3–4: full sentences · Steady 6: short sentences · Climb 7: heavy, slow pedaling · Hard 8+: can't talk.
/// </summary>
public static class BikeCoach
{
    public static readonly (RideZone Zone, string Name, string Effort, string Talk)[] Zones =
    [
        (RideZone.Easy, "Easy", "3–4/10", "Full sentences. Could ride like this for an hour."),
        (RideZone.Steady, "Steady", "6/10", "Short sentences only. Comfortably hard."),
        (RideZone.Climb, "Climb", "7/10", "Resistance way up, slow ~60 rpm, legs burning, breathing hard."),
        (RideZone.Hard, "Hard", "8–9/10", "Can't talk. Fast legs and/or high resistance. Short bursts only."),
    ];

    public static bool HasGuide(string exerciseId) => exerciseId.StartsWith("bike-", StringComparison.Ordinal);

    public static List<RideSegment> Build(string exerciseId, int minutes)
    {
        int total = Math.Max(3, minutes) * 60;
        var s = new List<RideSegment>();

        switch (exerciseId)
        {
            case "bike-warmup":
                s.Add(Easy("Warm up", total, "Light resistance, smooth circles. Just get warm."));
                break;

            case "bike-easy":
                s.Add(Easy("Settle in", 180, "Light resistance. Let your breathing settle."));
                s.Add(new RideSegment("Cruise", Math.Max(60, total - 180), RideZone.Easy, "3–4/10",
                    "Talk test: you could chat in full sentences. Too easy is fine. Bump resistance 1 level if you're barely breathing."));
                break;

            case "bike-tempo":
            {
                int block = minutes >= 24 ? 6 * 60 : minutes >= 18 ? 5 * 60 : 4 * 60;
                int rounds = Math.Max(2, (total - 300) / (block + 120));
                s.Add(Easy("Warm up", 180, "Easy spin, then add a level or two."));
                for (int i = 1; i <= rounds; i++)
                {
                    s.Add(new RideSegment($"Tempo {i}/{rounds}", block, RideZone.Steady, "6/10",
                        "Comfortably hard. Short sentences only. Hold the same pace start to finish."));
                    if (i < rounds) s.Add(Easy("Easy spin", 120, "Drop resistance, keep legs moving."));
                }
                s.Add(Easy("Cool down", Math.Max(120, total - Sum(s)), "Easy. Let your breathing come down."));
                break;
            }

            case "bike-intervals":
            {
                int rounds = Math.Max(4, (total - 300) / 120);
                s.Add(Easy("Warm up", 180, "Easy spin. Finish with 2–3 quick 5-second spin-ups."));
                for (int i = 1; i <= rounds; i++)
                {
                    s.Add(new RideSegment($"SPRINT {i}/{rounds}", 30, RideZone.Hard, "8–9/10",
                        "Go! You shouldn't be able to talk. Fast legs and add resistance if you're spinning out."));
                    s.Add(Easy("Recover", 90, "Very easy. Get your breath back fully before the next one."));
                }
                s.Add(Easy("Cool down", Math.Max(120, total - Sum(s)), "Easy spin."));
                break;
            }

            case "bike-hills":
            {
                int rounds = Math.Max(3, (total - 300) / 240);
                s.Add(Easy("Warm up", 180, "Easy spin."));
                for (int i = 1; i <= rounds; i++)
                {
                    s.Add(new RideSegment($"CLIMB {i}/{rounds}", 120, RideZone.Climb, "7/10",
                        "Crank resistance up until pedaling slows to ~60 rpm. Stay seated, push through the whole stroke."));
                    s.Add(Easy("Descend", 120, "Resistance back down, spin easy."));
                }
                s.Add(Easy("Cool down", Math.Max(60, total - Sum(s)), "Easy spin."));
                break;
            }

            case "bike-test":
                s.Add(Easy("Warm up", 180, "Easy, then a couple of short pushes. Pick your test resistance level now."));
                s.Add(new RideSegment("TEST · 10:00", 600, RideZone.Test, "8–9/10",
                    "Hardest pace you can hold for 10 minutes. Start slightly conservative, empty the tank in the last 2 minutes."));
                s.Add(Easy("Cool down", 120, "Easy. Note your distance before the display resets!"));
                break;

            default:
                s.Add(Easy("Ride", total, "Steady and comfortable."));
                break;
        }

        return s;
    }

    public static int Sum(List<RideSegment> segments) => segments.Sum(x => x.Seconds);

    public static string Css(RideZone zone) => zone switch
    {
        RideZone.Steady => "z-steady",
        RideZone.Climb => "z-climb",
        RideZone.Hard => "z-hard",
        RideZone.Test => "z-test",
        _ => "z-easy"
    };

    public static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

    private static RideSegment Easy(string label, int seconds, string hint) =>
        new(label, seconds, RideZone.Easy, "3/10", hint);
}
