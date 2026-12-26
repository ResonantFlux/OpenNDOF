# Desktop mouse on Windows 10 x64

Install the x64 .NET 10 Desktop Runtime, extract the complete ZIP and run
`OpenNDOF.App.exe`. The portable build includes the TDxInput COM host. Extracting
the archive does not register it or change an existing COM registration.
Desktop mouse operation does not require COM registration.

1. Select **Connect** on the dashboard.
2. Open **Configuration → Desktop mouse → Axis and button settings**.
3. Choose the outputs and select **Save mouse settings**. Changing either
   checkbox above the expander also saves and applies all mouse settings.
4. Turn on **Enable desktop mouse**. Turn it off for native-only navigation.
   The mode starts off on a fresh install and remembers your choice in
   `%APPDATA%\OpenNDOF\mouse.json`. Missing or invalid settings default to off.

Mouse settings are global and independent of named 3D profiles. Native navigation
and existing button actions remain active, so both can respond at once. Closing
to the tray keeps the app running. Choose **Exit** in the tray to stop it.

| Input | Default output |
| --- | --- |
| Tx | Mouse X |
| Ty | Vertical scrolling |
| Tz | Mouse Y |
| Rx, Ry, Rz | Disabled |
| Buttons 1 and 2 | Left and right |

The dead zone removes center drift and rescales the remaining travel to 0–1.
Quadratic and cubic curves reduce speed near center. At sensitivity 1, full
travel requests 1,000 relative mouse units or 12 wheel ticks per second. Windows
pointer acceleration and application scroll settings affect the result. Axes
assigned to the same output add together. Dominant mode keeps the largest
absolute response after shaping, breaking ties in the table's axis order.

The app integrates elapsed time, carrying fractions separately for both movement
and both wheel channels. It limits catch-up to 100 ms after a stall. Reconfiguring
or disconnecting clears residual movement and releases simulated buttons.
Windows can block SendInput across privilege boundaries or on a secure desktop.
A forced process kill cannot run exit cleanup.

## Verification

Run `dotnet test tests/OpenNDOF.MouseTests -c Release` with the .NET 10 SDK.
These tests use simulated input and a recording output. On Windows, also run
the existing solution tests and perform the following checks with the physical
SpaceNavigator for Notebooks (046D:C628).

- With a fresh configuration, check all six axes and both buttons on the dashboard.
  Verify native 3D navigation in a registered application with no desktop events.
- Enable the mouse. Route each axis in turn to both cursor directions and both
  wheel directions, then disable it. Check polarity, inversion, slow motion,
  center drift, all curves and sensitivity. Test horizontal scrolling in an app
  that accepts horizontal wheel events.
- Move two axes together with dominant mode off and on. Hold steady deflection
  under different UI loads and check speed and stopping at center.
- Assign each button to left, middle and right. Check clicks, long holds and
  dragging. Map both to left and release one while holding the other.
- During separate drags, disable emulation, unplug USB, disconnect from the
  dashboard and exit from the tray. Check that dragging ends each time.
  Reconnect quickly and confirm no stale motion or button state. Attach another
  USB device during a drag and verify the active controller stays connected.
- Restart with the mode enabled and disabled. Verify settings survive, then
  check native navigation again after disabling desktop output.
