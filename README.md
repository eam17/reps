# Rep City 🌆💪

A gamified home-workout coach built with Blazor WebAssembly and hosted on GitHub Pages.
It tracks your workouts, decides what you should do **today**, and turns it into missions,
XP, stat bars and skill unlocks, in the spirit of a GTA-style stats screen.

Built around this gear: **30 lb dumbbells, 1-gallon jugs, a pullup bar, floor/wall/counter, and an exercise bike.**

## What it does

**Today tab: suggested workout**
- Applies a 48-hour rule: push, pull and legs each get about 2 days before they're trained hard again, and core gets 1. The plan uses only what has recovered:
  - everything recovered → **The Big Score** (full body)
  - some groups recovered → a focus day (**Upper Hand**, **Leg It**, …)
  - nothing recovered → **Getaway Driver** (bike + core)
- Strength style: low rep ranges. When you hit the top of a range, it moves you to a harder variation (heavier, one-sided, slower, or a tougher bodyweight version) rather than adding endless reps.
- Comebacks: time off trims the plan. A daily check-in (Fresh / Normal / Sore / Wiped) also adjusts it.
- A **⚡ Express** button gives a ~12-minute version for low-energy days, with full XP for showing up.
- A **body map** colors each muscle by how recently you trained it: green = recent, through yellow and orange, to red = it's been a while.

**Skill paths** (9 ladders): pushup (wall → … → full → feet-up → archer), pullup (hang → … → pullup → weighted), squat (… → Bulgarian → pistol negatives), hinge (bridge → RDL → single-leg RDL → Nordic negatives), row, overhead (jug press → pike pushups → one-arm DB press → elevated pike → handstand hold), core (dead bug → hollow → hanging knee/leg raises → toes to bar), biceps and triceps.

**Proving Ground test** (about every 4 weeks): pushups, dead hang, negative pullup, squats, plank and a 10-minute bike test. The results place you on the right rung of each ladder and set 4-week goals, which you track on the Missions tab.

**Challenges** (100 pushups style, one at a time): a max test, then 5 sets that climb each session, every other day, with the last set as max effort. You retest every 6 sessions, and if you miss a day's targets you repeat that day.
- *100 Pushups*: incline to 40, then knees to 50, then full pushups to 100
- *100 Squats*, *2-Minute Hang*, *3-Minute Plank*

**Bike coach without a heart-rate monitor**
- Effort zones use a 1–10 scale and the talk test: Easy (full sentences), Steady (short sentences), Climb (heavy, about 60 rpm), Hard (can't talk).
- Ride types: easy rides, tempo blocks, sprint intervals and hill climbs. The coach rotates them and gives you about one hard ride every couple of days.
- A guided ride timer shows big colored segments, counts down with beeps and vibrates on each change.
- You can log distance, resistance level and effort for each ride. The idea is that the same effort covering more distance means you're getting fitter.

**Game layer without streaks**
- XP, levels and ranks. HUD bars for **Strength / Cardio / Focus**, plus a stat for each muscle group.
- **Rested bonus**: each rest day adds +25% XP to your next workout, up to +100%.
- Goal weeks are counted in total, not in a row. Nothing in the app can break.
- Muscle memory: a stat that has faded regains at 2× speed.
- Missions, weekly contracts, a MISSION PASSED screen, record toasts and a rest timer.

**Progress tab**: charts of your best set per workout for each exercise (with the "next rung" line), challenge max sets, fitness-test results against your goals, bike speed by ride type, total XP, plus workouts per week and bike minutes per week. The workout log is underneath.

**Works offline**: after the first visit the whole app is cached by a service worker, so it opens and logs workouts with no signal. When you push a new version, a banner appears with an **Update** button.

## Sync across devices (GitHub)

Settings → **Sync & cloud backup** saves your data as a JSON file in a **private** GitHub repo. Every device you connect gets the same progress, and you always have a copy off your phone.

1. Create a new **private** repo, e.g. `repcity-data`, and leave it empty.
2. Create a fine-grained token at <https://github.com/settings/personal-access-tokens/new>. Set **Repository access** to *Only select repositories* and pick that repo. Under permissions, set **Contents** to *Read and write*. Don't grant anything else.
3. Paste `yourname/repcity-data` and the token into the app.

The app syncs when it opens and a few seconds after every change. Copies are merged, not overwritten: workouts and tests from every device are combined, deletions carry over, and the most recently changed profile wins. The token stays on the device and is never included in backups or exports. On a new phone, use **"Already playing on another device?"** on the first screen.

## Your data & changing the app

- Everything is saved in the browser's localStorage for this site. **Pushing new versions of the app keeps the data**, because it's the same web address. Clearing site data, switching browsers or getting a new phone does not keep it.
- **Settings → Back up now** opens the phone's share sheet, so you can save the JSON to Files, Drive or email. **Restore from backup** loads it back. There's also a CSV export of every set for spreadsheets.
- The Today tab nudges you when your last backup is more than a week old.
- Save loading is forgiving: unknown fields are ignored, unknown enum values fall back to defaults, and older save versions are snapshotted before migrating. Unreadable data is set aside and kept, never overwritten.
- If you edit the code, the rules are at the top of `Models/SaveData.cs`. Only *add* properties. Never rename exercise ids or enum values. Bump `CurrentVersion` and add a step in `StorageService.Migrate` if the data needs reshaping.

## Deploy to GitHub Pages

1. Create a new GitHub repo (e.g. `RepCity`) and push this folder to the `main` branch.
2. In the repo, go to **Settings → Pages → Build and deployment → Source** and choose **GitHub Actions**.
3. The workflow in `.github/workflows/deploy.yml` builds, publishes, sets `<base href>` to `/<repo-name>/`, and deploys.
   It runs on every push to `main`. You can also start it by hand from the Actions tab.
4. Open `https://<your-username>.github.io/<repo-name>/` on your phone and choose **Add to Home Screen** to get an app icon.

## Run locally

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

```bash
dotnet watch
```

## Project layout

```
Services/ExerciseLibrary.cs   every exercise, cue, rep range and skill path
Services/Planner.cs           the coach: recovery, comeback scaling, progression, bike rotation
Services/Progression.cs       XP, rested bonus, levels, ranks, stat bars + muscle memory
Services/MissionBook.cs       missions + weekly contracts
Services/TestBook.cs          Proving Ground test, placements, 4-week goals
Services/ChallengeBook.cs     100-pushups-style challenges
Services/BikeCoach.cs         guided ride segments + effort zones (no HR needed)
Services/BodyMap.cs           which muscles each exercise hits + recency for the body map
Services/BodyShapes.cs        SVG body drawing (generated by tools/body.py)
Services/StorageService.cs    save/load, migrations, backups, CSV
Services/SyncService.cs       GitHub private-repo sync + merge
Services/ProgressData.cs      chart series (exercises, tests, bike, XP, weekly bars)
wwwroot/service-worker*.js    offline support
Services/GameState.cs         save data, workout start/finish, level-ups
Pages/                        Today, Workout, Test, Missions, Stats, Progress, Settings
Components/                   HUD, body map, charts, ride coach, goals, challenges, sync, toasts, Mission Passed
wwwroot/css/app.css           neon theme + animations
wwwroot/js/app.js             sound, vibration, wake lock, backup download
```

To add an exercise, add one entry to `ExerciseLibrary.All`. The coach and the picker pick it up automatically.
