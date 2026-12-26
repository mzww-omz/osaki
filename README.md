# osaki — music, made playable.

**osaki** is an original, cross-platform rhythm game built with C# and the open-source
[osu!framework](https://github.com/ppy/osu-framework). It imports beatmaps from all four
osu! rulesets (Standard, Taiko, Catch, Mania) and converts them into a unified, original
circular gameplay experience: notes travel outward toward a central judgement ring and are
collected automatically when your paddle intersects their angular region at the right time.
No clicking required.

This is not an osu! clone or a custom osu! ruleset — it is a standalone rhythm game
powered by osu!framework, with its own gameplay, visual identity and note language.

![Gameplay](docs/screenshots/05-gameplay-mid.png)

## Requirements

- .NET 10 SDK (the repo pins `10.0.100` with `rollForward: latestFeature` in `global.json`)
- osu!framework `2026.1222.0` (restored from NuGet; targets `net10.0`)
- A desktop OS with OpenGL 3.3+ (macOS ARM64, Windows, Linux)

## Build and run

```bash
dotnet build osaki.Desktop -c Release
dotnet run --project osaki.Desktop -c Release
```

Or run the built binary directly:

```bash
dotnet osaki.Desktop/bin/Release/net10.0/osaki.dll
```

## Test

```bash
dotnet test osaki.Tests
```

57 NUnit tests cover angular wrapping, paddle/judgement boundaries, judgement timing at
60/120/240/1000 Hz, ribbon tracking, spin progress, echo chains, deterministic conversion
for all four source rulesets, movement-budget enforcement, beatmap import (`.osu`/`.osz`)
and audio-clock synchronisation logic. All fixtures are original synthetic files; no
copyrighted songs, beatmaps or artwork are used anywhere in the repo or tests.

## How to play

1. **Import** a local `.osu` or `.osz` file: drag it onto the window, or use
   *Import beatmaps* and paste a path. Nothing is downloaded; only files you provide
   are read. The audio file referenced by the `.osu` must sit next to it (`.osz`
   archives carry it inside).
2. **Song select**: search, pick the beatmap, pick a difficulty preset
   (Easy / Normal / Expert), press **Play** (or **Visualizer mode** from the main menu
   to just watch).
3. **Gameplay**: move the paddle along the ring.
   - **Mouse**: absolute angle relative to the playfield centre.
   - **Keyboard**: `←`/`→` or `A`/`D` rotate at the configurable speed
     (Settings → Keyboard rotation speed).
   - **Esc**: pause (resume / restart / quit).
4. Notes are collected automatically when the paddle overlaps their angle at their
   hit timestamp. Sustained notes (Ribbon, Spin) are judged on tracking coverage.

## Note types

| Type | Geometry | Judgement |
|---|---|---|
| Pulse | filled dot travelling outward | angular alignment at hit time |
| Stream | small dot + inward trail dot, grouped runs | angular alignment at hit time |
| Ribbon | arc on the ring + travelling head marker | tracking coverage over duration |
| Burst | rotated diamond + outer ring, scaled by strength | wider angular window, more score |
| Spin | orbiting chevrons around the ring | accumulated rotation vs. required turns |
| Echo | dot + concentric ring; smaller chain dots | primary + each chain element judged individually |

## Screens

Main menu · Song select (search + difficulty) · Import · Gameplay · Pause overlay ·
Results (animated circular accuracy ring, grade reveal, stats, personal best, retry) ·
Settings · Visualizer mode (same playfield and effects, no score submission).

| | |
|---|---|
| ![Song select](docs/screenshots/01-song-select.png) | ![Results](docs/screenshots/07-results.png) |

More screenshots in [`docs/screenshots/`](docs/screenshots).

## Project layout

```
osaki.Game/               game library (osu!framework)
  Core/                   pure C# game logic (no framework runtime dependency)
    Angular.cs            angle math with correct 0/360 wrapping
    Notes.cs              note model, unified musical events
    OsakiChart.cs         playable chart + deterministic content hash
    Difficulty.cs         presets + movement-budget processor
    Judgement.cs          paddle timeline + deterministic judgement engine
    Scoring.cs            combo / accuracy / score / grade
    Conversion/           .osu parser, .osz reader, four-ruleset converters
    Import/               beatmap importer + library scanner
  Gameplay/               circular playfield, notes, paddle, HUD, effects
  Screens/                menu, song select, import, player, results, settings
  Configuration/          INI-backed settings
  Debug/                  original demo content + scripted native run
osaki.Desktop/            desktop launcher (Windows/macOS/Linux)
osaki.Tests/              NUnit test suite (pure logic, no game host needed)
docs/                     architecture, conversion and report documentation
```

## Documentation

- [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) — system design, clocks, input, rendering
- [`docs/CONVERSION.md`](docs/CONVERSION.md) — the beatmap conversion pipeline per ruleset
- [`docs/REPORT.md`](docs/REPORT.md) — implemented features, known limitations, verification status

## Scripted demo run (verification harness)

`OSAKI_DEMO=1` runs a scripted session — import an original demo chart, tour the menus,
play it with an autopilot paddle, capture screenshots of every screen, and exit.
`OSAKI_DEMO=visualizer` does the same for visualizer mode. `OSAKI_SHOTS` sets the
screenshot output directory. This harness was used to verify native execution and
produce the screenshots in `docs/screenshots/`.

## License

Original code. osu!framework is MIT-licensed (ppy Pty Ltd). "osu!" is a trademark of
ppy Pty Ltd; osaki is not affiliated with or endorsed by ppy.
