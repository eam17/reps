namespace RepCity.Models;

/// <summary>Muscle groups used for recovery tracking and stats.</summary>
public enum Muscle { Push, Pull, Legs, Core, Cardio }

/// <summary>How an exercise is measured.</summary>
public enum Measure { Reps, Seconds, Minutes }

/// <summary>Daily body check-in.</summary>
public enum Feel { Fresh, Normal, Sore, Wiped }

/// <summary>Post-workout difficulty rating.</summary>
public enum Effort { Easy, JustRight, TooHard }

public enum PlanKind { FirstDay, FullBody, Focus, CardioCore, Recovery, Done, Freestyle, Test }

/// <summary>Individual muscles shown on the body map.</summary>
public enum BodyPart
{
    Chest, FrontDelts, SideDelts, RearDelts, Triceps, Biceps, Forearms,
    UpperBack, Lats, LowerBack, Abs, Obliques, Glutes, Quads, Hamstrings, Calves
}
