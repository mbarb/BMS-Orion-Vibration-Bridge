# v0.6.4 Beta — one application for everyone

- Replaces the separate ViperAce Test application of v0.6.2 and v0.6.3. All devices use the regular BMS Orion Vibration Bridge again.
- Upgrades v0.4 and v0.6.1 in place and keeps their settings.
- Imports the profile, confirmed motors and AB calibration of the ViperAce Test application, then removes it. The most recently saved copy of each file is used, and its old folder is left as a backup.
- The published installer now contains the finished application, instead of compiling it on your PC.
- Every build runs the self-test and an install and upgrade test on Windows.
- Vibration effects, motor commands and telemetry are unchanged. ViperAce vibration is still experimental and awaits confirmation on a real device.

# v0.6.3 Beta — ViperAce motor output update (experimental)

- Addresses the reported issue: the ViperAce Metal 2 throttle was detected in v0.6.2, but the original Orion output did not cause vibration.
- Introduces a separate 14-byte HID motor report for the ViperAce Metal 2 grip: report ID 0x02, component 0xB965, motor index 17 (0x11). The same address is used for zero-output stop.
- Protocol parameters referenced from the experimental [EDUP-NHOE v0.18.1 ViperAce profile](https://github.com/Fenris159/EDUP-NHOE/commit/15b455a4d12851a1f987c28839a37c49c2e1b896); implemented independently in the existing bridge.
- Retains the ViperAce 80/255 raw output cap, original timing, explicit physical vibration/stop confirmation, and unsupported-device checks. Invalidates only previous ViperAce approvals to require a new test.
- Original F-15E/EX throttle and F-16/EX joystick reports, identities, telemetry, effects and settings are unchanged.
- Upgrades the existing ViperAce test installation (not the regular bridge) and keeps its settings. Close SimApp Pro and the bridge, install, reselect the ViperAce throttle and click Test vibration. Choose Yes only if vibration is felt and stops.
- Extended no-hardware self-test checks exact new and legacy pulse/stop reports and re-approval behavior. Windows compilation and physical verification of the new ViperAce profile remain pending. Pre-release only.

# v0.6.2 Beta — private ViperAce compatibility test

- Based on public v0.6.1 GitHub commit 5319d26e71b1f139a2fde26ed7a12796cca48b04.
- Adds only the ViperAce Throttle Grip Metal 2 on Orion Throttle Base II as an experimental candidate. Retains vendor and HID checks, no fixed PID rules; BF65 was reported by the tester.
- The existing Orion throttle output profile is unverified on this grip. Explicit opt-in, brief vibration test and physical confirmation that vibration stopped are mandatory; no automatic activation on a new identity. Output capped at the test pulse level (80/255 raw).
- Existing F-15E/EX throttle, F-16/EX joystick, telemetry and AB calibration behavior retained.
- Uses separate per-user installation, settings, shortcuts and uninstall identifier. Existing regular bridge installation remains untouched. Both installations share a single-instance lock.
- Adds no-hardware self-test for detection, report layout, identity and intensity limits. Native setup compiles and runs it on the target Windows PC before installing; Windows compilation and physical verification pending.

# v0.6.1 beta

- Fixed C# compiler error CS0136 in the device vibration test.

- Replaced complex HOTAS & Bindings page with two motor selectors, independent Test vibration buttons, explicit physical confirmation and Save & Start.
- No fixed USB PID rules; model-family and HID sanity checks, confirmed local hardware identity, no guessing unknown protocols.
- Preserved BMS 4.38.2 telemetry and sliders and optional physical AB detent. Removed button-driven effect estimates and mouse emulation.
- Retained application icon and previous intensity profile.
- Native test EXE compiles the bundled application on the user's Windows PC. Standard GitHub Actions build remains available for a conventional precompiled installer.
- Requires Windows compilation and physical verification before public release; unsupported families remain input-only.
