# v0.5.0 beta

- New HOTAS & Bindings tab.
- Windows Raw Input detection for available HID flight/game controllers (no PID allowlist for input).
- Learn physical buttons and axes, scan connected controllers, assign input roles, choose verified motor outputs, and see live input states.
- Physical AB detent calibration with dead zone and configurable direction; requires a learned axis and live engine telemetry.
- Mute and vibration test hotkeys; optional button-driven feedback only when IntelliVibe is unavailable, clearly labelled as an estimate.
- Optional mouse movement using two learned axes and a held enable button.
- Multi-resolution application and installer icon.
- Existing intensity settings preserved; separate HotasBindings.ini stores local device assignments.

Known limitations:
- Unknown controllers are input-only until their motor protocol is independently verified. Existing two vibration output profiles remain the only validated protocols.
- Saved local interface paths may change after moving a device or updating firmware. Rebind a disconnected or ambiguous controller.
- Detent mode estimates commanded afterburner, not actual burner ignition. Set the direction correctly and verify the dry/wet transition.
- The previous Windows build succeeded; this version requires its own Windows build and hardware testing.
- Unsigned installer.
