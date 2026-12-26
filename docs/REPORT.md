# osaki Phase A — Report

## Verification status

**Verified natively on the development machine** (Linux x86_64, .NET 10.0.405,
osu!framework 2026.1222.0, Mesa llvmpipe OpenGL 4.5 under Xvfb):

- Full scripted run (`OSAKI_DEMO=1`): import of an original `.osu` + silent WAV → song
  select → settings → import screen → real-time autopilot playthrough → natural song
  completion → animated results screen → clean exit. Screenshots of every screen in
  `docs/screenshots/` were captured from the real running application
  (`Host.TakeScreenshotAsync`).
- Visualizer mode run (`OSAKI_DEMO=visualizer`): same playfield and effects, no paddle,
  no scoring, exits cleanly.
- Audio clock verified real-time in-run (diagnostic snapshots: track time advances 1:1
  with wall time; 22 judgements registered; score accumulated; results grade S at
  95.45% accuracy with 21 perfect / 1 miss — the miss being the spin, which the simple
  autopilot does not rotate through).
- `dotnet test`: **57/57 passing** (angular wrapping, judgement timing at
  60/120/240/1000 Hz, ribbon tracking, spin progress, echo chains, paddle-width assist,
  burst windows, deterministic conversion ×4 rulesets, movement budget enforcement,
  `.osu`/`.osz` import with generated silent fixtures, audio-clock sync under jitter and
  simulated drift).

**Not verified:** macOS ARM64 and Windows builds/runs (no such machines available here).
The code uses no platform-specific APIs beyond osu!framework's own abstraction, and the
desktop launcher uses `Host.GetSuitableDesktopHost`, but these platforms are reported as
**unverified**. Real audio output was not heard in this environment (no working audio
device; BASS fell back to its real-time "No sound" device) — audio *playback* on a real
device is unverified, while audio *clock behaviour* is verified. Interactive human
playtesting (game feel) was not possible in this headless environment; the autopilot
harness verifies mechanics, not feel.

Environment note discovered during verification: if the OS audio default is a
non-real-time device, BASS free-runs the track clock. On this machine, pointing ALSA's
default at a real-time device (`~/.asoundrc` → `plughw card 0`, falling back to BASS
"No sound") restored correct 1:1 clock behaviour. Real desktop systems with working
audio devices are unaffected.

## Implemented features

### Gameplay
- Circular playfield, judgement ring centred, notes travelling outward, proportional
  viewport scaling.
- Paddle on the circumference: absolute mouse angle + keyboard rotation (configurable
  speed), correct 0/360 wrapping, frame-rate-independent integration.
- Audio-clock-authoritative, deterministic timestamp judgement: Perfect / Good / Miss,
  combo, max combo, accuracy, score, grade, full combo.
- All six note types with geometry+animation distinction: Pulse, Stream, Ribbon
  (trajectory tracking coverage), Burst (wider window, shockwave), Spin (rotation
  progress), Echo (primary + individually judged chain with cascade visuals).
- Player can always finish a song regardless of mistakes.

### Conversion
- Local `.osu` and `.osz` import (drag-drop or path), library in game storage.
- All four rulesets converted per `docs/CONVERSION.md`; simultaneous notes merge into
  Bursts (never arpeggiated); deterministic, versioned, content-hashed charts.
- Movement-budget difficulty processing (velocity + acceleration), timestamps preserved;
  Easy / Normal / Expert presets adjusting movement demands and judgement tolerance.

### Presentation
- Dark, cool-toned, minimal identity; thin geometric lines; concentric circles.
- HUD per spec: combo + recent judgement inside the circle; title/artist/difficulty
  upper left; score/accuracy upper right; progress + times at the bottom; visualization
  outside the ring.
- Music-reactive effects from real FFT data + chart timing: circular spectrum, bass
  ripples, beat-synced ring flash, hit particles, paddle trail, burst shockwaves, echo
  cascades, combo milestones; reduced-effects and reduced-flashing options (live).
- Animated circular results screen: playfield ring → accuracy ring sweep → grade reveal
  → staggered stats → retry/song-select actions; personal bests persisted (JSON).
- Screens: main menu, song select (search, difficulty selection), import, gameplay,
  pause overlay (resume/restart/quit), results, settings, visualizer mode (no scores).

### Quality
- 57 automated tests (list above); pure-logic core testable without a game host.
- Scripted native demo harness for end-to-end verification and screenshots.
- Clean disposal: tracks stopped on exit, particles/rings removed and disposed,
  screens popped via the screen stack.

## Known limitations

1. **Slider curves are polyline approximations** of osu!'s bezier/catmull-rom paths;
   slider end positions and repeat-boundary angles are approximate (documented in
   `docs/CONVERSION.md`).
2. **Taiko drumroll end times** are parsed defensively; some beatmap versions store them
   differently, falling back to a default duration.
3. **No slider-tick / edge-hitsound conversion**, no catch hyper-dash visuals, no mania
   hold-tail judgements (single coverage judgement per hold).
4. **Spin live feedback** is visual only (orbiting chevrons + paddle trail); coverage is
   computed at judgement time, not shown as a live meter.
5. **Autopilot harness is crude** (points at the next event's angle; does not rotate for
   spins or track ribbons) — it verifies mechanics end-to-end, not perfect play.
6. **Basic framework UI controls** (text box, checkbox) keep some default framework
   styling; sliders/buttons are themed to the osaki palette.
7. **Pause overlay, drag-drop import and keyboard input** were exercised by code path and
   unit-level logic but not by simulated human input in the headless environment.
8. **Frame pacing under load** (very dense charts, hundreds of simultaneous drawables)
   was not stress-tested; note drawables are created per event within the approach
   window and disposed after judgement.
9. macOS ARM64 / Windows: **unverified** (see above).

## Phase A scope notes

Per the phase plan, this deliverable covers A0–A4: playable prototype with all six note
types, four-ruleset import, difficulty presets, full screen flow, visualizer mode,
music-reactive effects, animated results, automated tests and documentation. Accounts,
multiplayer, online rankings and server infrastructure are intentionally out of scope.
