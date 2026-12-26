# osaki — Beatmap conversion

## Pipeline

```
Beatmap Import (.osu / .osz, local files only)
    ↓
Source Ruleset Parser (OsuBeatmapParser → BeatmapData)
    ↓
Unified Musical Events (UnifiedEvent: time, kind, duration, hints)
    ↓
Radial Pattern Generator (angles, note types, chains, stream groups)
    ↓
Movement Budget / Difficulty Processing (DifficultyProcessor)
    ↓
Playable osaki Chart (OsakiChart, versioned + content-hashed)
```

- **Deterministic**: the same input bytes always produce the same chart.
  `OsakiChart.ComputeHash()` hashes version + ordered events; tests assert identical
  hashes across repeated conversions.
- **Versioned**: every chart stamps `OsakiChart.ConversionVersion` (currently `1`).
  Bump it when the pipeline changes in a way that alters output.
- **Timestamps are sacred**: difficulty processing never retimes, adds or removes events.

## Unified events

Parsers emit ruleset-agnostic `UnifiedEvent`s with a `UnifiedKind`:
`Tap`, `Accent` (accented/grouped), `Hold` (sustained with trajectory), `Roll` (rapid
sequence), `Spinner` (rotational), `Chain` (tap + repeats). Hints carry spatial angles
(Standard/Catch) or column indices (Mania/Taiko) for the pattern generator.

**Simultaneous notes are never arpeggiated.** Taps within a 5 ms window (0.5 ms for
Mania's exact chords) merge into a single `Accent` → **Burst** note at the circular mean
angle, with strength scaling by group size. This applies to Standard stacks, Catch
overlaps, Taiko simultaneous hits and Mania chords.

## Per-ruleset mapping

### Standard (Mode 0)

| Source | osaki |
|---|---|
| Circle | Pulse — angle from position relative to playfield centre (256,192) |
| Slider, 1 repeat | Ribbon — start angle → end angle over the slider's duration |
| Slider, ≥2 repeats | Echo — primary at start, chain element at each repeat boundary (angles sampled along the path with repeat bouncing) |
| Spinner | Spin — duration from end time; angle continues from the previous event |
| Simultaneous circles | single Burst (circular mean angle, strength by count) |

Slider duration uses the osu! velocity formula:
`pixelLength × repeats × beatLength / (100 × SliderMultiplier × SV)`, with SV from
inherited timing points. Slider paths are approximated as polylines through the control
points (the true bezier/catmull-rom curve is approximated — documented limitation).

### Taiko (Mode 1)

| Source | osaki |
|---|---|
| Don (type 1) / Kat (type 2) | Pulse — alternating anchor angles (don 90°/270°, kat 0°/180°) |
| Big note (type 16) or finish hitsound | Burst at the current anchor, strength 1.5 |
| Drumroll (type 8) | Stream — pulses every 100 ms sweeping a full rotation (smooth continuous movement) |
| Simultaneous hits | single Burst |

Drumroll end times are parsed defensively from the object's extra field (format varies
between beatmap versions); unparseable values fall back to a 1 s duration.

### Catch (Mode 2)

| Source | osaki |
|---|---|
| Fruit (circle) | Pulse — angle mapped from x position (0–512 → 0–360°) |
| Juice stream (slider), short | Stream — droplet pulses every ~130 ms interpolating start→end angle |
| Juice stream, long (≥1.5 s) | Ribbon along the stream path |
| Banana (spinner) | Spin |
| Simultaneous fruits | single Burst |

### Mania (Mode 3)

| Source | osaki |
|---|---|
| Note (circle) | Pulse — angle from column: `-90 + (column + 0.5) × 360/keys` |
| Chord (same timestamp) | single Burst at the circular mean of column angles |
| Hold (type 128) | Ribbon at the column angle for the hold duration |

Key count comes from `CircleSize`; columns from `x / (512/keys)`.

## Streams, chains and groups

`Roll` events expand into grouped `Stream` notes (shared `GroupId` for visual linking).
`Chain` events become an `Echo` primary plus chain elements (absolute times/angles along
the source path). Group ids are assigned deterministically in event order.

## Difficulty processing

After angle assignment, `DifficultyProcessor` clamps demanded angular velocity and
acceleration to the preset's budget by rotating event angles (and ribbon end angles)
toward their neighbours — shortest path, fixed iteration order, fixed pass count.
Timestamps, event count, note types and ordering are preserved (tested). The result is
verified with `MaxDemandedVelocity ≤ preset.MaxAngularVelocity` for every ruleset and
preset.

## What is intentionally not converted

- Slider tick sounds, edge hitsounds, combo colours, stack leniency, SV changes mid-slider.
- Catch hyper-dashes and droplet *visual* variants (all droplets become Stream pulses).
- Mania hold *tail* judgement (holds are single Ribbon coverage judgements).
- Beatmap backgrounds, storyboards, videos (not read at all).

These are documented limitations, not bugs: osaki converts *musical timing and rhythmic
structure*, preferring musically coherent radial patterns over literal coordinate conversion.
