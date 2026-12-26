# osaki on macOS (Apple Silicon)

osaki runs **natively on Apple Silicon** — no Wine and no Rosetta. The build produces a
self-contained `osx-arm64` publish plus a macOS application bundle.

## Prerequisites (one time, on the Mac)

- macOS 11 or later on an M-series Mac.
- .NET 10 SDK: <https://dot.net/1> (or `brew install dotnet-sdk`).
- Git, to clone/update the repository.

## Build and launch

```bash
git clone <repository-url> osaki
cd osaki
./scripts/build-macos-arm64.sh     # publish + create dist/osaki.app (ad-hoc signed)
./scripts/launch-macos.sh          # opens dist/osaki.app
```

Or open the bundle directly: `open dist/osaki.app`.

First launch may show a Gatekeeper warning because the build is ad-hoc signed.
Either right-click the app → **Open**, or run:

```bash
xattr -cr dist/osaki.app
```

To update later: `git pull` then re-run `./scripts/build-macos-arm64.sh`.

## Verification status (honest)

| Check | Status |
|---|---|
| `dotnet publish -r osx-arm64 --self-contained` succeeds | **Verified** (cross-published from Linux) |
| Apphost, CoreCLR, SDL2/SDL3, .NET native libs are ARM64 Mach-O | **Verified statically** — 18 ARM64 binaries, 0 x86-64 in the publish output |
| BASS audio libraries contain an arm64 slice | **Verified statically** — universal binaries (x86_64 + arm64), so audio needs no Rosetta |
| App bundle structure, Info.plist, ad-hoc signing script | Provided; **executed only on the Mac** (the signing/icon steps require macOS tools) |
| Actual launch, rendering, audio output on Apple Silicon | **Not verified** — no Apple Silicon machine available to the development environment. Please report via the in-game diagnostic exporter (F4) if anything misbehaves. |

The equivalent Linux workflow (`./scripts/build-linux.sh` → run the self-contained
binary) **was executed end-to-end**, including a full scripted playthrough with
screenshots, which exercises the same publish/run path the macOS script uses.

## Importing beatmaps on the Mac

1. Locate `.osu` / `.osz` files you own (e.g. in `~/Downloads`).
2. Launch osaki → **Import beatmaps**:
   - drag the file onto the osaki window, or
   - paste the full path into the text field and press **Import from path**.
3. For a loose `.osu`, the audio file (and background image) referenced by the beatmap
   must sit in the same folder; `.osz` archives carry everything inside.
4. Return to **Play**, select the beatmap and a difficulty, press **Play**.

Nothing is downloaded; only local files you provide are read.

## Where application data lives

- **macOS**: `~/Library/Application Support/osaki/` — imported beatmaps (`beatmaps/`),
  settings (`osaki.ini`), personal bests (`scores.json`), diagnostic reports
  (`diagnostics/`), logs (`logs/`).
- **Linux**: the .NET/XDG default (typically `~/.config/osaki/`).
- **Windows**: the .NET default (`%APPDATA%/osaki/`).

To reset everything on the Mac: quit osaki and delete
`~/Library/Application Support/osaki`.

## Reporting issues

Press **F4** during gameplay (or use *Export diagnostic report* in the pause menu).
A single `osaki-diagnostic-<timestamp>.txt` is written to `diagnostics/` inside the data
directory above. It contains runtime/version info, configuration, chart statistics and
timing measurements — **no song titles, artists, or audio contents**. Share that file.
