# osaki — manual playtesting checklist (for the owner, on the Mac)

Build and launch first (see `docs/MACOS.md`):

```bash
./scripts/build-macos-arm64.sh
./scripts/launch-macos.sh
```

Import a beatmap you own (drag a `.osz` onto the window, or *Import beatmaps* →
paste path). Then work through this checklist. For anything that feels wrong,
press **F4** during gameplay (or pause → *Export diagnostic report*) and send the
generated `osaki-diagnostic-*.txt` (in `~/Library/Application Support/osaki/diagnostics/`)
plus a short note about what you expected.

## 1. Boot & menus
- [ ] App launches natively (no Rosetta prompt). Activity Monitor shows `osaki` as "Apple" kind.
- [ ] Main menu renders; buttons respond to hover/click.
- [ ] Song select lists the imported beatmap; search filters it.
- [ ] Difficulty buttons (Easy/Normal/Expert) switch and persist across restarts.

## 2. Core feel (the most important part)
- [ ] **Mouse**: paddle follows the cursor angle 1:1 around the ring, no lag, no jitter near the centre.
- [ ] **Keyboard**: `←`/`→` (or `A`/`D`) rotate smoothly; speed setting feels right (try 360 vs 720 deg/s in Settings).
- [ ] Switching between mouse and keyboard mid-song doesn't cause jumps or fights.
- [ ] Notes are readable: you can see them coming and plan movement (approach time).
- [ ] Hits feel responsive: the flash/particles appear *with* the music, not after it.
- [ ] Misses are obvious but not punishing; the song always finishes.

## 3. Note types — each should feel different
- [ ] **Pulse**: clean, satisfying single hits.
- [ ] **Stream**: consecutive dots read as a flow; tracking them feels continuous.
- [ ] **Ribbon**: the arc tints as you follow it (cyan = on track); following feels good.
- [ ] **Burst**: clearly emphasized; shockwave feels impactful but not obscuring.
- [ ] **Spin**: chevrons + progress arc communicate "keep rotating"; requirement feels fair.
- [ ] **Echo**: chain hits cascade visually without confusing what to hit next.

## 4. Difficulty & conversion
- [ ] **Easy** feels Relax-like: forgiving windows, slow required movement.
- [ ] **Normal** (default) is approachable for a rhythm-game-curious player.
- [ ] **Expert** demands noticeably more speed/precision without feeling impossible.
- [ ] No arbitrary angle jumps or ping-pong movement in converted charts.
- [ ] Dense sections have a moment to recover afterwards.
- [ ] Try all four rulesets if you have maps for them (std/taiko/catch/mania).

## 5. Visuals & presets
- [ ] Settings → Visual preset: Minimal / Reactive / Immersive all look coherent;
      gameplay readability is identical across them.
- [ ] Reduced effects + reduced flashing options work and persist.
- [ ] Quiet passages look calm; intense passages escalate (with real music).
- [ ] Results screen: ring sweeps to accuracy, grade reveals, stats animate in;
      artwork (if the map has one) appears dimmed behind; Retry works.

## 6. Diagnostics & sync
- [ ] **F3** overlay shows live fps, clock deviation near 0.0 ms, paddle/target angles.
- [ ] Audio and visuals stay in sync through a full song (no drift by the end).
- [ ] **F4** exports a report; pause menu shows the export action too.
- [ ] Pause (Esc) freezes audio+visuals; Resume continues in sync; Restart works.

## 7. Robustness
- [ ] Window resize during gameplay keeps the playfield circular and centred.
- [ ] Drag-drop import of a second map works while sitting in song select.
- [ ] Quit and relaunch: settings, imported maps and personal bests persist
      (`~/Library/Application Support/osaki/`).

## Known things *not* to report (already documented)
- Slider end positions are polyline approximations of osu!'s curves.
- Visual-preset differences are subtle with silent/test audio; use real music.
- First launch may show a Gatekeeper warning (ad-hoc signed build) — right-click → Open.
