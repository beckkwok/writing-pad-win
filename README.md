# Writing Pad for Windows

A Windows desktop rebuild of the Wacom Inkspace / Bamboo Spark experience, focused on
talking directly to Wacom writing pads over BLE and keeping notes local.

This is an interoperability and research project. It is not affiliated with Wacom,
and it does not include Wacom firmware, proprietary assets, or the Wacom cloud
access key.

## Status

POC sequence **0001-0011 is implemented**. The app is usable for local import,
preview, basic editing, export, and live drawing, but it is still a POC rather
than a production release.

- Windows 10 1809+ / Windows 11
- .NET 10
- WinUI 3 + Win2D
- 172 passing Core unit tests
- Tested with a Bamboo Slate A4 (`COLUMBIA_CONSUMER` / `UG-CLR.sa`)
- Enhancement work is tracked in [GitHub Issues](https://github.com/beckkwok/writing-pad-win/issues)

## Features

- Wacom BLE advertisement detection and device-family identification.
- App-ID authorization and user-confirmation flow.
- Recorded-file import:
  - file count/info/download/delete loop
  - CRC32 verification
  - custom decompression
  - recorded point decoding
- Live mode:
  - real-time point stream decoding
  - incremental Win2D rendering
  - last-session persistence
  - periodic auto-save and crash-safe last-session writes
  - unsaved-drawing prompts before leave/close/new session; Cancel keeps live mode active
  - automatic reconnect with bounded exponential backoff
  - save live session as a page
- Local page library:
  - thumbnail cache
  - preview
  - metadata title/tags
  - title/tag search
  - duplicate/delete
  - multi-page merge
  - batch PNG export
- **Sync button**: connect to the Slate and import all recorded pages
- Page editing v1:
  - rectangle/click stroke selection
  - delete selected strokes
  - undo/redo
  - save as a new page
- Export:
  - PNG
  - JPEG
  - SVG
  - PDF
- Connection status and failure guidance:
  - global Slate status bar
  - authorization/connection progress
  - unsaved live-point protection on disconnect

## Not implemented

These are tracked as enhancements or follow-up work:

- Tag manager, sorting, and drag-and-drop page ordering.
- Notebook grouping.
- Live replay and continue-last-session.
- Advanced editing: lasso, eraser, layers, in-place save, cut/copy/paste,
  selection transforms.
- WILL export and vector PDF output.
- Cloud sync and handwriting recognition. These are optional and not required
  for the current project; any future provider is undecided (for example,
  Google Drive).

## Projects

| Project | Purpose |
|---|---|
| `src/WritingPad.Core` | Portable protocol, device, decoding, page-store, editing, and export logic |
| `src/WritingPad.BleSpike` | Console BLE diagnostic/import tool |
| `src/WritingPad.Windows` | WinUI 3 desktop app |
| `tests/WritingPad.Core.Tests` | Core unit tests |

## Requirements

- Windows 11 recommended, Windows 10 1809 or later supported.
- .NET 10 SDK.
- Bluetooth LE adapter.
- A supported Wacom pad, currently tested with Bamboo Slate A4.

The WinUI project targets `net10.0-windows10.0.26100.0` and uses the Windows App
SDK. A Visual Studio WinUI workload is not required for command-line builds, but
it can be useful for debugging.

## Build

Use the .NET 10 SDK. If `dotnet` on PATH points to an older installation, use its
full path or prepend the SDK directory.

```powershell
dotnet build src/WritingPad.Core/WritingPad.Core.csproj
dotnet build src/WritingPad.Windows/WritingPad.Windows.csproj -p:Platform=x64
```

Build the WinUI project with an explicit platform. A solution-wide build with the
wrong platform can fail because the WinUI project is configured for x86/x64/ARM64.

## Run

Build the WinUI project, then launch the executable:

```powershell
dotnet build src/WritingPad.Windows/WritingPad.Windows.csproj -p:Platform=x64
.\src\WritingPad.Windows\bin\x64\Debug\net10.0-windows10.0.26100.0\win-x64\WritingPad.Windows.exe
```

Useful flags:

```text
--live              Start on the live-mode page
--export-previews   Export merged/separate previews on startup
```

## Sync recorded pages

In the app, open the library and use **Sync**. Enter the Slate address if needed,
wake the pad, and keep it nearby. The app scans, connects, authorizes, downloads
all recorded files oldest-first, verifies CRC, saves raw files locally, creates
library pages, and deletes each pad file only after local success. The newest
file is kept on the pad.

The BleSpike CLI remains available for diagnostics:

```powershell
dotnet run --project src/WritingPad.BleSpike/WritingPad.BleSpike.csproj -- connect FC0194D94160 random delete
```

Use `scan` to inspect advertisements and `decode` to inspect a local raw file.

## Tests

```powershell
dotnet test tests/WritingPad.Core.Tests/WritingPad.Core.Tests.csproj --nologo
```

Core tests cover protocol framing, commands/responses, CRC32, decompression,
recorded/live point decoding, device profiles, page storage, editing extraction,
SVG/PDF export, and connection failure states.

Hardware BLE behavior still needs a physical pad and is tracked in
[`docs/test-backlog.md`](docs/test-backlog.md).

## Local data

Application data is stored under:

```text
%LOCALAPPDATA%\WritingPad\
  appid.hex
  pages.json
  raw-imports\
  live-segments\
  live\last-session.json
  exports\
  cache\page-thumbs\
  logs\
```

Raw pad transfers are archived separately so parser changes can be replayed.
Real notes and raw captures are not committed to this repository.

## Documentation

- [`AGENTS.md`](AGENTS.md) â€” protocol/rebuild reference and working notes
- [`docs/design/0001-writing-pad-windows-design.md`](docs/design/0001-writing-pad-windows-design.md) â€” design
- [`docs/dev-setup.md`](docs/dev-setup.md) â€” development setup
- [`docs/poc/`](docs/poc/) â€” POC notes
- [`docs/adr/`](docs/adr/) â€” architecture decisions
- [`docs/enhancements.md`](docs/enhancements.md) â€” enhancement backlog
- [`docs/test-backlog.md`](docs/test-backlog.md) â€” missing test coverage
- [`docs/sim/`](docs/sim/) â€” self-improvement memory

## Legal and privacy

- This project is for lawful interoperability, migration, repair, and research.
- Do not copy Wacom firmware binaries, proprietary UI assets, or the Wacom cloud
  access key into this project.
- Notes and raw captures stay local unless a user explicitly configures an
  external provider.
- The Wacom cloud API is private and unstable; the current project does not
  depend on it.

## License

MIT. See [`LICENSE`](LICENSE).























