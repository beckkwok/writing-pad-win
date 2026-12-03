# Development setup

## Current machine state

- Windows 11
- .NET 10 SDK installed user-local at `C:\Users\beckk\.dotnet`
- The system `dotnet` on PATH still points at the older runtime-only install
- Official WinUI 3 C# templates installed via:
  ```text
  dotnet new install Microsoft.WindowsAppSDK.WinUI.CSharp.Templates
  ```
- Visual Studio 2022 with the WinUI workload is still pending; Visual Studio 2019 Build Tools is present but not sufficient for the WinUI 3 app shell.

## Commands

Use the user-local SDK until PATH is updated:

```powershell
$dotnet = 'C:\Users\beckk\.dotnet\dotnet.exe'

& $dotnet build WritingPad.slnx --nologo
& $dotnet test WritingPad.slnx --nologo
& $dotnet run --project src/WritingPad.BleSpike/WritingPad.BleSpike.csproj
```

Or prepend the SDK directory for the current shell:

```powershell
$env:PATH = 'C:\Users\beckk\.dotnet;' + $env:PATH
dotnet --version
```

## Projects

```text
src/WritingPad.Core/       portable protocol/model core
src/WritingPad.BleSpike/   console BLE/import diagnostic
tests/WritingPad.Core.Tests/
```

`WritingPad.Windows` will be added after the BLE/import slice works.

## Hardware notes

- Target test device: Bamboo Slate A4.
- Observed Slate:
  ```text
  Address: FC:01:94:D9:41:60
  Type:    Random
  Name:    Bamboo Slate
  Data:    UG-CLR.sa
  Match:   COLUMBIA_CONSUMER / DataSessionReady
  ```
- Turn the Slate on and keep it near the PC before running the BLE spike.
- The console spike prints all manufacturer data and marks matches as `WACOM <family>/<state>`.
- The Slate is a Columbia Consumer device, so the POC command/parser path must support `Fw122Impl` behavior.
- Observed geometry: `NOTE_WIDTH=29700`, `NOTE_HEIGHT=21600`.
- Observed recorded-file version: `0x74623862`.
- Successful raw import is saved under `%LOCALAPPDATA%\WritingPad\raw-imports\`.

