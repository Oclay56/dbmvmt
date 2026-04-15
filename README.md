# DBMVMT

DBMVMT is a Windows double-movement remapper that converts keyboard movement keys into a virtual Xbox left stick.

## What it does

- Hooks global keyboard input.
- Tracks `W`, `A`, `S`, `D` (or custom keys from config).
- Emits analog left-stick values through ViGEm.
- Supports curve modes (`linear`, `power`, `expo`) and live tuning.
- Supports global keyboard suppression while remap is enabled.
- Includes a built-in live tuning window with manual save.

This app does not inject into game memory. It remaps at the OS/device layer.

## Requirements

- Windows 10/11
- .NET SDK 9.0+
- ViGEmBus driver installed

## Run

```powershell
dotnet restore
dotnet run
```

Frontend assets are loaded from `frontend/dist` at runtime and copied into `bin/.../frontend/dist` on build.

If you edit the frontend source, rebuild it first:

```powershell
cd frontend
npm install
npm run build
cd ..
dotnet build
```

## Config (`appsettings.json`)

Top-level:

- `ForwardKey` / `BackwardKey` / `LeftKey` / `RightKey`
- `ToggleKey`
- `InputBackend` (`keyboard|wooting`)
- `PollIntervalMs` (`1..50`)
- `EnableEngineDiagnostics` (`true|false`)
- `DiagnosticsIntervalMs` (`250..10000`)
- `ThemeMode` (`dark|light`)
- `DefaultProfile`
- `Profiles[]`

Profile fields:

- `Name`
- `ForwardDiagonalAngleDeg` (`1..89`)
- `BackwardDiagonalAngleDeg` (`91..179`)
- `Smoothing` (`0..0.99`)
- `Deadzone` (`0..0.95`)
- `OutputEpsilon` (`0..0.25`)
- `OutputEpsilonHysteresis` (`0..0.25`)
- `ResponseCurve` (`linear|power|expo`)
- `CurveStrength` (`0.01..8.0`)
- `AccelerationPerSecond` (`0.10..80.0`)
- `DecelerationPerSecond` (`0.10..80.0`)
- `TurnResponseBoost` (`1.0..10.0`)
- `TurnAngleThresholdDeg` (`0..179`)
- `TurnHysteresisDeg` (`0..45`)
- `LateralResponseMultiplier` (`0.25..4.0`)
- `ForwardResponseMultiplier` (`0.25..4.0`)
- `EngageResponseMultiplier` (`0.25..4.0`)
- `ReleaseResponseMultiplier` (`0.25..4.0`)
- `TurnResponseMultiplier` (`0.25..4.0`)
- `MaxTurnRateDegPerSec` (`90..10000`)
- `AntiDeadzone` (`0.0..0.30`)
- `SnapToZeroWhenIdle`
- `OnlySendAxisOnChange`
- `SuppressKeysWhenActive`

## Engine V2

Runtime uses a fixed-step vector dynamics engine:

- Fixed simulation step: `500 Hz` (`1/500s`)
- Substep cap: `32` per frame
- Turn-rate clamp by `MaxTurnRateDegPerSec`
- Turn-phase hysteresis by `TurnHysteresisDeg` (reduces tiny-angle chatter)
- Pure strafe guard (`A/D`) damps forward drift during lateral movement
- Per-axis target scaling with `LateralResponseMultiplier` and `ForwardResponseMultiplier`
- Phase-aware response (engage/release/turn) using multipliers
- Output shaping order: `Deadzone -> AntiDeadzone -> EpsilonHysteresis`

When diagnostics are enabled, DBMVMT prints periodic stats:

- average frame dt
- average substeps per frame
- dropped-step batches
- max frame jitter

On startup, DBMVMT creates a safety backup:

- `backups/appsettings-before-engine-v2-YYYYMMDD-HHMMSS.json`

## Live Tuning UI

- Opens automatically on launch.
- Primary UI is the React desktop frontend hosted in WebView2.
- If WebView2 runtime is missing, app falls back to the classic WinForms tuner.
- All changes apply immediately.
- Settings persist only when `Save` is clicked.
- Closing with unsaved changes prompts `Save / Discard / Cancel`.

Footer controls (bottom-right):

- `ResponseCurve` dropdown (`power|expo|linear`)
- `Theme` dropdown (`dark|light`)

`Theme` behavior:

- switches instantly in the UI
- persists only on `Save`
- written to `ThemeMode` in `appsettings.json`

## Notes

- Run as Administrator if suppression is inconsistent.
- Remap is system-wide; `F8` toggles on/off.
- `InputBackend: wooting` requires Wooting Analog SDK installed and available on PATH.
- Use at your own risk and follow game/platform rules.
