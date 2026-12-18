# BMS Orion Vibration Bridge

A standalone Windows utility that connects **Falcon BMS 4.38.2** telemetry to compatible WINCTRL Orion vibration motors. It is an independent, unofficial project, not affiliated with Falcon BMS or WINCTRL.

**Status:** v0.4 beta. The initial HID pulse and earlier bridge have been tested on the hardware below. The v0.4 release and Windows build workflow require further validation; afterburner detection is calibrated rather than a native BMS switch.

## Hardware

| Device | USB product ID |
| --- | --- |
| Orion Throttle Base II + F-15EX left/right handles | BD64 |
| Orion Joystick Base Metal 2 + F-16 grip | BEA8 |

Vendor ID: 4098 hexadecimal. Only devices with supported vibration motors should receive output. Other hardware is not supported or validated.

## Features

- Independent vibration intensity sliders for throttle and joystick.
- Engine RPM, afterburner, ground roll, gear, touchdown, speed brake, buffet and high-G feedback.
- Simulated gunfire, missile and bomb event feedback via BMS IntelliVibe shared memory.
- Saved local profiles; live telemetry; monitor-only mode; AB test pulse and dry/wet power calibration.
- Separate UI and telemetry worker; output stops when the simulator is paused or flight data is stale.

## Installation and use

1. Close SimAppPro and any earlier version of this bridge to avoid competing HID output.
2. Install a Windows Setup.exe from the Releases page when one is available. The project is for Windows 64-bit and requires .NET Framework 4.x.
3. Start the bridge and Falcon BMS. Enter a simulated flight, and click Start in the bridge.
4. Adjust individual effect sliders and select Save profile.
5. The bridge must remain running during the simulation. If a motor continues to vibrate unexpectedly, unplug the corresponding USB device.

No game bindings or firmware should be changed by this utility. It reads shared-memory telemetry and sends local USB vibration commands. The installer does not require administrator privileges. Installers are unsigned; review the source and build locally if desired.

## Afterburner calibration

BMS exports engine telemetry, not a dedicated afterburner state in the headers used by this project. The default thresholds may produce false positives at military power.

1. With the bridge running, advance the in-game throttle to maximum dry power (MIL), just below the AB detent, and wait for telemetry to stabilize.
2. Select **Capture MIL** in the bridge.
3. Return to the simulator, move slightly beyond the detent to minimum actual afterburner, and wait for telemetry to stabilize.
4. Select **Capture AB**, then verify AB ON/OFF on both sides of the detent.
5. Click **Save profile**.

Do not change the Falcon BMS axis detent simply to compensate for the bridge. If AB detection remains incorrect, provide a redacted snippet of the local AB-Telemetry.csv covering both dry and wet power, along with aircraft type. The current algorithm is an estimate and can be affected by engine conditions. The CSV and profile are not uploaded automatically.

## Build from source

The GitHub Actions workflow in this repository compiles the WinForms application using the Windows .NET Framework C# compiler and packages it with Inno Setup 6. Run **Build Windows installer** in the Actions tab to produce a downloadable workflow artifact.

To build locally on Windows, install Inno Setup 6 and use PowerShell in this repository:

```powershell
New-Item -ItemType Directory -Force bin | Out-Null
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
& $csc /nologo /target:winexe /platform:anycpu /optimize+ /reference:System.dll /reference:System.Core.dll /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /out:bin/BMS-Orion-Vibration.exe src/OrionBridge.cs
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" installer/Setup.iss
```

The installer output is in `dist/`. The source was developed against the BMS 4.38.2 shared-memory layout; original BMS SDK headers are not redistributed. The build workflow and standard installer recipe have not yet been executed on a Windows runner.

## Reporting issues

Please include your BMS version, aircraft, Orion hardware model, bridge version, whether SimAppPro is closed, and a description of the reproducible behavior. Avoid sharing device serial numbers, personal details, or unrelated telemetry.

## License

A redistribution license has not yet been selected. Publication of source alone is not a grant of an open-source license.
