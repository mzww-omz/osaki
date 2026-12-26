# osaki — Architecture

## Overview

osaki is a standalone rhythm game on osu!framework `2026.1222.0` (.NET 10). The codebase
is split into a **pure C# core** (`osaki.Game/Core`) with no framework runtime dependency,
and a **framework layer** (drawables, screens, audio) that stays thin. All game-rules
logic — judgement, scoring, conversion, difficulty — lives in the core so it is
deterministic and unit-testable without a game host.

```
┌─────────────────────────────────────────────────────────────┐
│ osaki.Desktop            launcher (Host.GetSuitableDesktopHost) │
├─────────────────────────────────────────────────────────────┤
│ osaki.Game                                                     │
│  Screens        MainMenu · SongSelect · Import · Player ·      │
│                 Results · Settings · pause overlay             │
│  Gameplay       CircularPlayfield · NoteDrawable · Paddle ·    │
│                 HudOverlay · SpectrumRing · RippleLayer ·      │
│                 ParticleLayer                                  │
│  Core (pure)    Angular · Notes · OsakiChart · Difficulty ·    │
│                 Judgement · Scoring · Conversion · Import      │
├─────────────────────────────────────────────────────────────┤
│ osu!framework 2026.1222.0 (net10.0)                            │
└─────────────────────────────────────────────────────────────┘
```

## Authoritative clock

The **audio playback clock is the single source of truth** for gameplay time:

- `PlayerScreen` owns a `Track` (real audio via `StorageBackedResourceStore`, or a
  `TrackVirtual` for silent charts).
- Every frame, `PlayerScreen.Update` reads `track.CurrentTime` and writes it into a
  `ManualClock`; the playfield's `Clock` is a `FramedClock` over that manual clock, so
  every child drawable (notes, effects, animations) sees audio time as its `Time`.
- The judgement engine is fed `(audioTime, paddleAngle)` samples once per frame.
  `PaddleTimeline` interpolates angles shortest-path, so judgement at an exact hit
  timestamp is independent of the frame rate at which samples were captured.
- Sustained notes (Ribbon/Spin) are judged by sampling the interpolated timeline at a
  **fixed 10 ms step**, not at frame boundaries — judgement does not depend on frame rate.

Consequences (tested): identical judgements at 60/120/240/1000 Hz; irate frame delivery
and simulated clock drift do not change results; a song always completes regardless of
mistakes (unplayed notes flush as misses).

## Input

- **Mouse**: absolute angle — `atan2` of the cursor position relative to the playfield
  centre, polled per frame in `CircularPlayfield.update_input`. A dead zone near the
  centre avoids jitter.
- **Keyboard**: `←/→` or `A/D` integrate angular velocity (`deg/s × Time.Elapsed`),
  frame-rate independent. Keyboard input overrides the mouse while held.
- All angle arithmetic goes through `Core.Angular` (`Wrap360`, shortest-path `Delta`,
  `MoveTowards`, `Lerp`) — wrapping at 0/360 is handled in exactly one place.
- `Esc` (polled) toggles the pause overlay; pausing stops the track, which freezes the
  authoritative clock.

## Judgement model

`JudgementEngine` (core) is a pure function of `(chart, preset, paddle timeline)`:

- **Instantaneous notes** (Pulse, Stream, Burst, Echo elements): judged at the event's
  timestamp from the interpolated paddle angle. `Perfect` if angular distance ≤
  `PerfectWindow + paddleHalfWidth (+ BurstWindowBonus × strength)`, `Good` if ≤
  `GoodWindow + ...`, else `Miss`. Paddle width is direct forgiveness.
- **Ribbon**: coverage = fraction of fixed 10 ms samples within `RibbonTolerance` of the
  interpolated trajectory `Angle → EndAngle`.
- **Spin**: coverage = accumulated paddle travel ÷ `360 × SpinTurnsRequired`.
- **Echo**: the primary plus every chain element is judged individually; chain elements
  are flagged for the cascading visual response.

`ScoreProcessor` accumulates combo (multiplier up to 2× at 100 combo), max combo,
accuracy (Perfect 1.0 / Good 0.5 / Miss 0), score (300/100 base × strength × multiplier)
and grade (SS/S/A/B/C/D). Full combo = zero misses.

## Difficulty

`DifficultyPreset` (Easy/Normal/Expert) parameterises: max angular velocity, max angular
acceleration, perfect/good windows, paddle half-width, approach duration, ribbon
tolerance and coverage thresholds, spin turns required, burst window bonus.

`DifficultyProcessor.Apply` enforces the **movement budget** on a converted chart by
adjusting *angles only* — timestamps, event count and note types are never modified, so
the musical identity is preserved. It iterates a fixed number of passes (deterministic):
velocity limiting between consecutive events, then acceleration damping at boundaries.
`MaxDemandedVelocity` verifies the result (tested for every ruleset × preset).

## Rendering

All ring geometry is built on `CircularProgress` (`Gameplay/ArcHelper`), whose shader
behaviour was verified against the framework source: progress starts at 12 o'clock and
sweeps clockwise; the ring hugs the sprite's outer edge; thickness = outerRadius ×
InnerRadius. osaki angles (clockwise from +X) map to `Rotation = angle + 90`.

- Notes are distinguished by **geometry and animation**, not only colour (see README
  table). `NoteDrawable` recomputes geometry from audio time every frame.
- The playfield scales proportionally with the viewport (`side = min(w,h) × 0.92`,
  ring radius = `side × 0.36`).
- Music-reactive effects (outside the ring, never obscuring notes): FFT spectrum ring
  (`Track.CurrentAmplitudes`), bass ripples, beat-synchronised ring flashes (from the
  chart's timing points), hit particles, burst shockwaves, echo cascades, paddle trail,
  combo-milestone shockwaves. **Reduced effects** and **reduced flashing** settings
  (persisted in INI config) scale these down live.

## Screens and flow

`ScreenStack` navigation: MainMenu → SongSelect → Player → Results, plus Import and
Settings. Retry flows through `OsakiSession` (retry flag + last beatmap/preset): the
finished player is `ValidForResume = false`, so exiting results chain-pops back to song
select, which relaunches a fresh player when the retry flag is set.

Personal bests are stored per (beatmap id, preset) in `scores.json` via `ScoreStore`.
Visualizer mode reuses `PlayerScreen` with judgement disabled and never submits scores.

## Import and storage

`BeatmapImporter` (core, `System.IO` only) imports `.osu` (copying the referenced audio
file when present) and `.osz` (zip extraction, flattened and name-sanitised) into
`beatmaps/<content-hash>/` inside game storage. `BeatmapLibrary` scans that directory.
The game layer wraps this in `OsakiBeatmapLibrary`, which also caches converted charts
per (beatmap, preset). Drag-drop onto the window imports via `IWindow.DragDrop`.

## Testing strategy

Core logic is plain C# — tests construct charts and sample timelines directly and assert
on judgement/score/conversion outputs. No game host, no rendering, no audio device needed.
Native execution is verified separately via the scripted demo harness (`OSAKI_DEMO=1`),
which runs the real application end-to-end (import → menus → autopilot playthrough →
results) and captures screenshots.
