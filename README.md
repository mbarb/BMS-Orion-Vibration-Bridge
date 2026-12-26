# BMS Orion Vibration Bridge — v0.6.4 beta

[![Download for Windows](assets/download.svg)](https://github.com/mbarb/BMS-Orion-Vibration-Bridge/releases)

Click the button, open **Assets** under the newest version and download the file that starts with `BMS-Orion-Vibration-Setup`.

One application for all supported devices. ViperAce support is still experimental: physical vibration and stop must be verified on the actual device.

An independent Windows vibration utility for Falcon BMS 4.38.2 and compatible WINWING / WINCTRL Orion hardware. No simulator button bindings required.

## Quick start — first-time setup

### 1. Configure your HOTAS

1. Close SimApp Pro and any previous instance of the bridge, then install and launch the application.
2. Open the **Devices** tab. Select your throttle and joystick from the two dropdowns. Select **None / disabled** if you only have one compatible vibration device.
3. Click **Test vibration** for each selected device. Choose **Yes** only if you physically felt the vibration and it stopped.
4. Click **Save & Start**. Your confirmed motor selections are saved locally. No Falcon BMS button bindings are required.

<img width="990" height="781" alt="image" src="https://github.com/user-attachments/assets/c9846800-3fec-41cc-9652-aa430f141879" />


### 2. Calibrate afterburner (MIL / AB)

1. Start Falcon BMS and enter a running, unpaused 3D cockpit in a suitable simulator training flight. Keep the bridge open in the background.
2. Open the **Vibration effects** tab and check that the status shows **LIVE** and engine telemetry is updating. If a physical AB detent was previously configured, choose **Use telemetry** in the Devices tab to use the following telemetry-based calibration.
3. Move the throttle to maximum dry power (**MIL**), just before the afterburner detent. Wait until engine telemetry stabilizes, then click **Capture MIL**.
4. Advance the throttle just past the detent until afterburner (**AB**) is engaged in the simulator. Wait for the engine telemetry to stabilize, then click **Capture AB**.
5. Check that the application displays **AB calibrated**. If the readings are too similar or invalid, repeat the two captures at clearly different power settings.
6. Click **Save profile** to retain the calibration and vibration intensity settings.
7. Test the transition: at MIL, AB should be OFF; after engaging AB, it should be ON. Adjust the throttle and joystick effect sliders to your preference and save the profile again.

The app learns the engine telemetry at dry power and afterburner; it does not change the simulator's throttle axis or the BMS detent settings. Keep the bridge running during flight. Stop the bridge before changing motor selections.

<img width="991" height="883" alt="image" src="https://github.com/user-attachments/assets/04b74049-f0cf-47da-b0a6-610c808d826d" />


## Compatibility

Detection uses the connected WINWING / WINCTRL USB vendor ID (0x4098), reported product family name and HID capabilities (joystick collection and 14-byte output report). No hardcoded USB product IDs. The reported PID and revision are included only in the local identity check, so a change of device/firmware requires another test. A matching descriptor is a candidate, not proof of motor compatibility.

- Orion throttle with F-15E / F-15EX handles, using the existing Orion throttle output profile.
- Orion joystick with F-16 / F-16EX grip, using the existing Orion joystick output profile.
- Experimental ViperAce Throttle Grip Metal 2 on Orion Throttle Base II: detected by the reported model and HID capabilities (observed PID BF65, not hardcoded). Uses a dedicated 14-byte motor profile for component 0xB965, motor index 17, based on the publicly documented experimental EDUP-NHOE v0.18.1 protocol parameters. The v0.6.2 Orion command did not produce vibration; this replacement has not yet been physically verified. Explicit opt-in and physical vibration/stop confirmation are required. Select the throttle again and repeat Test vibration after upgrading; any old ViperAce confirmation is invalidated. The experimental grip is capped at the test level (80/255 raw; 40% of the v0.6.1 calibrated range). If the test fails, do not enable it; contact the developer for device-specific USB capture.

Other families are listed without allowing output, including devices with no matching name or HID capabilities. A physical motor is required. Does not support all WINWING hardware, especially URSA MINOR and force-feedback bases, whose protocols are different. The previous hardware test covered only the original F-15EX throttle and F-16 joystick configuration; new variants require validation.

Test pulses are short and capped below maximum. Stop commands are sent before and after the test. If a motor continues to vibrate unexpectedly, unplug the corresponding USB device. No firmware or simulator settings are changed.

## Effects and optional physical AB detent

The telemetry and independent effect sliders are retained. The app uses shared memory and IntelliVibe, not simulated key presses. Button mappings and optional mouse emulation from v0.5 are removed for simpler vibration-only operation.

If the MIL / AB telemetry calibration above does not reliably distinguish afterburner, optionally use **Learn axis** in the Devices tab, move the main throttle axis, return to its max-dry physical detent, and **Capture detent**. Check **Forward = higher** according to the axis percentage. Save AB. Use telemetry returns to engine-based detection.

## Build and installation

The Windows GitHub Actions workflow compiles the sources in `src`, runs the no-hardware self-test, creates a per-user Inno Setup installer and tests installing and upgrading with it. Pushing a version tag attaches that installer and its SHA-256 checksum to the release of that tag, or to a new draft release. The version number is set once, in `src/OrionBridge.cs`. The installer is unsigned.

Setup upgrades an existing installation in place and keeps its settings. If the separate **ViperAce Test** application (v0.6.2 or v0.6.3) is installed, Setup imports its settings and removes it. When both applications have a settings file, the most recently saved one is used and the other is kept with the ending `.before-import`. The old settings folder is left as a backup. Close the bridge before running Setup.

Devices.ini and ABDetent.ini are local hardware settings; never distribute them. Profile.ini stores effect intensities. No cloud telemetry.

## References

The application is unofficial and not affiliated with Benchmark Sims or WINWING/WINCTRL. The original source references were [DCS-Linux_Winwing-bridge](https://github.com/W0lsZcZ4n/DCS-Linux_Winwing-bridge) and [MSFS-Orion-Vibration-Bridge](https://github.com/Apch132/MSFS-Orion-Vibration-Bridge). The [Linux HID driver](https://github.com/torvalds/linux/blob/master/drivers/hid/hid-winwing.c) confirms Orion F-15E and F-15EX rumble-capable family differences. For the ViperAce motor address and motor index, see [EDUP-NHOE v0.18.1 change (17 December 2026)](https://github.com/Fenris159/EDUP-NHOE/commit/15b455a4d12851a1f987c28839a37c49c2e1b896). Only the protocol parameters are referenced; no source files from that project are reused. The profile remains experimental and requires direct hardware validation. Official SimApp Pro manuals describe the compatible F-16 grip vibration option. No third-party source files or Falcon BMS headers are included. Review license obligations before commercial redistribution.
