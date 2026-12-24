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
