# Contributing to Color Contrast Analyzer

Thanks for helping make accessibility tooling better! Contributions of all kinds are
welcome - bug reports, fixes, features, and docs.

## License

This project is licensed under **GPL-3.0-or-later** (see [LICENSE](LICENSE)). By
submitting a contribution you agree that it is licensed under the same terms.

## Getting started

Requirements:

- Windows 10 (1607+) or Windows 11 to **run** the app
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
git clone <repo-url>
cd <repo>
dotnet run --project ColorContrastAnalyzer   # build & launch
dotnet test                                  # run the test suite
```

On Linux/macOS you can compile (but not run) everything, which is useful for quick
checks: `dotnet build -c Release -p:EnableWindowsTargeting=true`.

## Project layout

| Path | What lives there |
| --- | --- |
| `ColorContrastAnalyzer/Core/` | WCAG math, color models, desktop snapshot - **pure logic, no UI**. Keep it that way; it's what the tests cover. |
| `ColorContrastAnalyzer/UI/` | WinForms windows and controls, theme, eyedropper session |
| `ColorContrastAnalyzer/Native/` | Win32 P/Invoke declarations |
| `ColorContrastAnalyzer.Tests/` | xUnit tests for `Core` |
| `installer/` | Inno Setup script used by the release workflow |
| `scripts/build-installer.ps1` | Build the installer locally (same steps as CI) |
| `scripts/generate-icons.py` | Regenerate app + UI icon artwork (Pillow); edit this, not the PNGs |

## The two invariants - please don't break them

The whole reason this app exists is that other pickers get these wrong:

1. **DPI correctness.** The process is Per-Monitor-v2 DPI aware, and *all* cursor and
   pixel work happens in true physical virtual-desktop coordinates via Win32
   (`Core/ScreenColorReader.cs`, `Core/DesktopSnapshot.cs`). Never route sampling
   through WinForms coordinates, `Screen`-scaled units, or anything that Windows might
   DPI-virtualize.
2. **Hover immunity.** Colors are read from the frozen `DesktopSnapshot` taken at
   pick-start - never from the live screen - so `:hover`/focus states can't contaminate
   readings.

### Manual DPI test (required for changes touching the eyedropper)

On a machine with two monitors at *different* scale factors (e.g. 150% / 100%):

1. Show a known solid color (e.g. `#FF0000`) on the scaled secondary monitor; pick it -
   the hex must match exactly.
2. Repeat with a monitor positioned left of / above the primary (negative coordinates).
3. Hover a webpage button and pick it - you must get the resting color, not hover.
4. Cross-check values against PowerToys Color Picker.

## Making changes

- Fork, create a topic branch, keep PRs focused on one thing.
- Match the existing code style (file-scoped namespaces, `var` sparingly, XML doc
  comments on public/complex members).
- Contrast math changes must come with tests against published WCAG reference values
  (e.g. `#767676` on white = 4.54:1). See `ContrastMathTests.cs`.
- UI text uses **American spelling** ("Color", not "Colour").
- The app must remain screen-reader friendly: owner-drawn controls need
  `AccessibleName`/`AccessibleRole`, and every input needs an accessible name.
- CI (build + tests on Windows) must pass.

## Releases (maintainers)

Releases are automated by `.github/workflows/release.yml`:

```bash
git tag v1.2.3
git push origin v1.2.3
```

That builds and tests, publishes a self-contained single-file exe, packages the Inno
Setup installer and a portable zip, and attaches both to an auto-drafted GitHub
Release. The version number is taken from the tag.
