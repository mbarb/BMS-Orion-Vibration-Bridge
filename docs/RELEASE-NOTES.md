# v0.6.1 beta

- Fixed C# compiler error CS0136 in the device vibration test.

- Replaced complex HOTAS & Bindings page with two motor selectors, independent Test vibration buttons, explicit physical confirmation and Save & Start.
- No fixed USB PID rules; model-family and HID sanity checks, confirmed local hardware identity, no guessing unknown protocols.
- Preserved BMS 4.38.2 telemetry and sliders and optional physical AB detent. Removed button-driven effect estimates and mouse emulation.
- Retained application icon and previous intensity profile.
- Native test EXE compiles the bundled application on the user's Windows PC. Standard GitHub Actions build remains available for a conventional precompiled installer.
- Requires Windows compilation and physical verification before public release; unsupported families remain input-only.
