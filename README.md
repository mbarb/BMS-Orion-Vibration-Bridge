# BMS Orion Vibration Bridge

An independent Windows utility for vibration feedback in Falcon BMS 4.38.2, with a HOTAS device manager and configurable input bindings.

**Current version: v0.5 Beta.** The previous v0.4 Windows build succeeded; v0.5 needs its own build and hardware validation.

## Device support

The HOTAS & Bindings tab discovers available HID joystick, gamepad, multi-axis and flight-simulation controller collections via Windows Raw Input. Input detection does not use a fixed product-ID list. Generic input recognition does **not** imply vibration compatibility.

Verified motor profiles (vendor ID 4098 hexadecimal):

| Device | USB product ID |
| --- | --- |
| Orion Throttle Base II + F-15EX left/right handles | BD64 |
| Orion Joystick Base Metal 2 + F-16 grip | BEA8 |

Unknown devices are input-only. Output is restricted to the verified profiles and compatible report collections. If more than one identical verified motor is connected, explicitly select the intended device. Saved device interface paths are local to the PC and may change after reconnecting to a new USB port or updating firmware.

## Features

- Independent effect and master intensity controls for throttle and joystick.
- Engine RPM, AB, ground roll, gear, touchdown, speed brake, buffet and high-G feedback.
- Simulated gunfire, missile and bomb event feedback via BMS IntelliVibe.
- Generic controller scanning, live binding detection, clear bindings and configuration save.
- Mute/test hotkeys, individual motor test and optional input-driven feedback if IntelliVibe is unavailable.
- Physical throttle detent calibration and optional hold-to-enable mouse movement.
- Standalone WinForms GUI with a multi-resolution application/installer icon.

## Installation

1. Close SimAppPro and previous bridge instances.
2. Install a Setup.exe from the Releases page after the corresponding build is validated (Windows 10/11 64-bit, .NET Framework 4.x).
3. Start the bridge and Falcon BMS; enter a flight. The bridge must remain open.
4. Save your profile after adjusting intensities and bindings. No simulator bindings or firmware are changed.
5. If a motor continues to vibrate unexpectedly, unplug the corresponding USB device.

## HOTAS & Bindings

1. Open **HOTAS & Bindings** and click **Scan devices**. Press **Identify device**, then a controller button to highlight its device.
2. Optionally select your **Throttle input** and **Joystick input** roles. These restrict AB and mouse axis learning to the assigned controller, respectively.
3. For motor outputs, stop the bridge first, select compatible motor(s) and start it again. Auto only opens an unambiguous supported motor interface.
4. Click **Bind**, then press the desired control. Click **Learn axis**, then move the intended axis substantially. The current state appears in the Live column.
5. Assign mute/test controls as wanted. If IntelliVibe is available it remains the source of weapon events; the optional input fallback generates estimates only when it is unavailable. Fallback is off by default.
6. Click **Save bindings**. The app stores local assignments in HotasBindings.ini alongside Profile.ini. It does not import or modify BMS keybindings.

## Afterburner detent

1. In HOTAS & Bindings, learn the physical throttle axis by moving it.
2. Move the throttle to the maximum dry-power stop (the physical AB detent).
3. Click **Capture detent**. Choose **Forward = higher** if the live axis percentage rises toward maximum throttle; otherwise uncheck it.
4. Save bindings and test crossing and returning to the detent in flight. A small dead zone above the stop prevents premature vibration.
5. Detent mode estimates the commanded afterburner state from hardware position plus a minimum running-engine RPM gate. It is not proof of actual afterburner ignition. If a bound axis is disconnected, AB is inhibited.
6. Select **Use telemetry** to return to v0.4 engine-based detection and the existing Capture MIL / Capture AB calibration.

## Optional mouse movement

Learn Mouse X and Mouse Y using a self-centering ministick, bind a dedicated Mouse enable (hold) button, and tick the enable checkbox. The cursor moves only while the button is held. This feature is off by default and changes no BMS assignments. Clear the bindings or uncheck the option to disable it.

## Build

The GitHub Actions workflow builds the WinForms application on Windows and packages it using Inno Setup 6. Run **Build Windows installer** in the Actions tab. Download the BMS-Orion-Vibration-Windows-v0.5 artifact after a successful run. The installer will be under dist/.

The workflow embeds assets/orion.ico directly into the EXE and installer. Existing v0.4 installation profiles are preserved by the same per-user install location. App files, profiles, and telemetry remain local; no cloud telemetry is collected.

## Protocol references and legal status

- BMS 4.38.2 shared-memory and IntelliVibe headers were consulted but are not redistributed.
- WINCTRL HID protocol references: [DCS-Linux_Winwing-bridge](https://github.com/W0lsZcZ4n/DCS-Linux_Winwing-bridge) (GPL-3.0) and [MSFS-Orion-Vibration-Bridge](https://github.com/Apch132/MSFS-Orion-Vibration-Bridge) (MIT).
- A redistribution license has not yet been selected; commercial redistribution and third-party license obligations need review.

This is an unofficial independent project, not affiliated with or endorsed by Benchmark Sims, WINCTRL, WINWING or Microprose.

## Reporting problems

Include BMS version, aircraft, hardware model, bridge version, whether SimAppPro is closed, and a description of the behavior. Redact personal paths and device serial numbers before sharing logs.
