# <img src="ColorContrastAnalyzer/Assets/icon-256.png" width="28" alt=""> WCAG Color Contrast Analyzer

A Windows color-contrast analyzer in the spirit of TPGi's Colour Contrast Analyser
(CCA) - but with an eyedropper that actually reads the pixel under your cursor on
multi-monitor, mixed-DPI setups.

## Install

Grab the latest from the **Releases** page:

- `ColorContrastAnalyzer-X.Y.Z-setup.exe` - installer (per-user, no admin needed)
- `ColorContrastAnalyzer-X.Y.Z-win-x64-portable.zip` - portable, no install

Both are self-contained: no .NET runtime required.

## Why this exists - the CCA picker bug, fixed

CCA's eyedropper misreads pixels when you have multiple monitors at different
resolutions combined with Windows display scaling. The cause is DPI virtualization:
a process that isn't **Per-Monitor-v2 (PMv2) DPI aware** gets *lied to* by Windows
about cursor coordinates and screen dimensions on any monitor whose scale factor
differs from the primary. The picked coordinate then doesn't map to the real pixel.

This app fixes it structurally:

1. The process is declared **PerMonitorV2 aware** - via the `ApplicationHighDpiMode`
   project property and an explicit `SetProcessDpiAwarenessContext(PMv2)` at the very
   top of `Main()`, before any window exists.
2. Cursor position comes from `GetCursorPos` in **true physical virtual-desktop
   coordinates** (`Core/ScreenColorReader.cs`), and pixels are captured with `BitBlt`
   off the screen DC into a bitmap that's then sampled directly
   (`Core/DesktopSnapshot.cs`) - never through DPI-virtualized WinForms coordinates.
3. Color correctness is **decoupled from the UI**: the committed color is read straight
   from the physical pixel, independent of WinForms' own coordinate/scaling system. The
   magnifier loupe is only a visual aid, so even if it renders a hair off, the reading
   is exact.

### No hover contamination

Moving the cursor over a button normally triggers its `:hover` / focus state and
changes the color - so a naive picker measures the *hover* color, not the real one.
To avoid this, starting a pick **freezes a snapshot of the entire desktop** (the main
window is hidden first so it isn't captured), and every reading comes from that frozen
bitmap. Hover states still fire on the live screen, but they're not in the snapshot, so
you always measure the element's resting color. See `Core/DesktopSnapshot.cs`.

> Because the snapshot is frozen, animated/changing content won't update mid-pick -
> cancel (Esc) and re-pick to grab a fresh snapshot.

## Requirements

- Windows 10 (1607+) or Windows 11
- .NET 8 SDK (to build) - https://dotnet.microsoft.com/download

## Build & run

```powershell
# from the repo root, on Windows
dotnet run --project ColorContrastAnalyzer
```

Portable single-file build:

```powershell
dotnet publish ColorContrastAnalyzer -c Release -r win-x64 `
  -p:PublishSingleFile=true --self-contained false
# output: ColorContrastAnalyzer/bin/Release/net8.0-windows/win-x64/publish/
```

Use `--self-contained true` if target machines may not have the .NET 8 runtime.

## Features (CCA parity)

- Foreground and background color slots with swatch, **hex**, **RGB**, and **HSL**
  fields that stay in sync as you edit any one of them.
- **Foreground alpha** slider - the ratio is computed on the composited color, matching
  CCA's opacity behavior.
- Live **contrast ratio** plus pass/fail badges for WCAG 2.1:
  - AA normal text (≥ 4.5), AA large text (≥ 3.0)
  - AAA normal text (≥ 7.0), AAA large text (≥ 4.5)
  - Non-text / UI components, SC 1.4.11 (≥ 3.0)
- Live **preview** of foreground-on-background text (normal + large).
- **Screen eyedropper** with a circular zoomed magnifier loupe that reads from a frozen
  desktop snapshot (immune to hover states).
- **⇄ Swap** foreground/background, click the **swatch** to use the standard color
  dialog, and **Copy report** puts a pasteable pass/fail summary on the clipboard.

## Using the eyedropper

Click **🎯 Pick** on either slot. The main window hides and a circular magnifier
appears. Then:

| Action | Result |
| --- | --- |
| Move mouse | Loupe follows; the center pixel is the reading |
| Arrow keys | Nudge the sample point 1 physical pixel for precision |
| Left-click / Enter | Commit the color (the click is swallowed, not sent to the app underneath) |
| Right-click / Esc | Cancel |
| Scroll wheel | Disabled while picking - the desktop is frozen, so scrolling would desync the live page from the loupe |

## Tests

```powershell
dotnet test    # on Windows
```

`ColorContrastAnalyzer.Tests` covers the WCAG math and color conversions against
published reference pairs (e.g. `#767676` on white = 4.54:1, black on white = 21:1).

> The math was independently validated against the WCAG reference formula. The test
> project targets `net8.0-windows`, so it must be run on Windows (it can be *compiled*
> on other OSes with `-p:EnableWindowsTargeting=true`, but not executed).

## Verifying the DPI fix (the whole point)

On a machine with two monitors at different scale factors (e.g. primary at 150%,
secondary at 100%):

1. Display a known solid color (e.g. `#FF0000`) on the **scaled secondary** monitor.
2. Pick it - the reported hex must match exactly.
3. Repeat with a monitor positioned to the **left of / above** the primary (negative
   virtual coordinates).
4. Cross-check against PowerToys Color Picker, which is also PMv2-correct.

## Releases

Pushing a tag like `v1.2.3` triggers `.github/workflows/release.yml`, which tests,
builds the installer + portable zip, and attaches them to a GitHub Release
automatically. CI (`ci.yml`) builds and tests every push and PR. See
[CONTRIBUTING.md](CONTRIBUTING.md) for details.

### Building the installer locally

Requires [Inno Setup 6](https://jrsoftware.org/isinfo.php)
(`winget install -e --id JRSoftware.InnoSetup`), then:

```powershell
.\scripts\build-installer.ps1 -Version 1.0.0        # add -Zip for the portable zip too
```

Output lands in `installer\Output\`. The script runs the tests first
(`-SkipTests` to skip), publishes a self-contained exe to `publish\`, and
compiles `installer\setup.iss` - the same steps the release workflow runs.

## License

[GPL-3.0-or-later](LICENSE). Free software: use, study, share, improve.

## Project layout

```
ColorContrastAnalyzer/
  Program.cs                     # asserts PerMonitorV2, then runs MainForm
  app.manifest                   # Win10/11 compatibility (DPI set via project prop + code)
  Assets/                        # generated app.ico + icon-256.png
  Assets/icons/                  # embedded button/badge glyphs (pick, swap, check, cross)
  Native/Win32.cs                # P/Invoke: cursor, GDI, hooks, window positioning
  Core/ContrastMath.cs           # WCAG luminance, ratio, thresholds, alpha blend
  Core/ColorModels.cs            # hex / RGB / HSL conversions + parsing
  Core/ScreenColorReader.cs      # cursor + virtual-desktop geometry (DPI-safe)
  Core/DesktopSnapshot.cs        # frozen full-desktop capture (hover-proof reads)
  UI/MainForm.cs                 # window, header, results, preview, swap/copy
  UI/ColorEditorPanel.cs         # one synced color slot
  UI/LoupeOverlay.cs             # topmost non-activating circular magnifier
  UI/EyedropperController.cs     # pick lifecycle, low-level hooks, commit/cancel
  UI/Theme.cs                    # shared palette, fonts, button styling
  UI/Controls.cs                 # flat Card surface + rounded PillBadge
ColorContrastAnalyzer.Tests/     # xUnit tests for Core
installer/setup.iss              # Inno Setup script (built by the release workflow)
scripts/build-installer.ps1      # build the installer locally
.github/workflows/               # CI + tag-triggered release automation
```

All icon artwork is generated from code by `scripts/generate-icons.py` (requires
`pip install pillow`) - edit that script rather than hand-editing the PNGs.
