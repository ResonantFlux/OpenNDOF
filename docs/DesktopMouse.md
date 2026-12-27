# Desktop mouse on Windows 10 x64

Install the x64 .NET 10 Desktop Runtime, extract the complete ZIP and run
`OpenNDOF.App.exe`. The portable build includes the TDxInput COM host. Extracting
the archive does not register it or change an existing COM registration.
Desktop mouse operation does not require COM registration.

1. Select **Connect** on the dashboard.
2. Open **Configuration → Desktop mouse**. Axis and button settings are always visible.
3. Choose the outputs and select **Save mouse settings**. Changing any
   checkbox above the axis list also saves and applies all mouse settings.
4. Turn on **Enable desktop mouse**. Turn it off for native-only navigation.
   The mode starts off on a fresh install and remembers your choice in
   `%APPDATA%\OpenNDOF\mouse.json`. Missing or invalid settings default to off.

Configuration edits General. The [Applications page](Applications.md) overrides desktop mappings per executable. Native 3D profiles are separate. Native navigation
and existing button actions remain active, so both can respond at once. Closing
to the tray keeps the app running. Choose **Exit** in the tray to stop it.

| Input | Default output |
| --- | --- |
| Tz | Mouse Y |
| Tx | Mouse X |
| Ty | Vertical scrolling |
| Rx, Ry, Rz | Disabled |
| Buttons 1 and 2 | Left and right |
| Both buttons | Disabled |

The dead zone removes center drift and rescales the remaining travel to 0–1.
Quadratic and cubic curves reduce speed near center. At sensitivity 1, full
travel requests 1,000 relative mouse units or 12 wheel ticks per second. Windows
pointer acceleration and application scroll settings affect the result. Axes
assigned to the same output add together. **Dominant axis** keeps the largest
absolute response after shaping. Ties use Tx, Ty, Tz, Rx, Ry, Rz order.

**Dominant plane** keeps both highlighted axes when forward/back (Tz) or
left/right (Tx) leads. With both assigned to cursor movement, steer continuously
by changing the angle of the cap. The two dead zones form a shared center region.
Once moving, small sideways corrections work even below the usual individual
dead zone. The response curves act on speed along the current heading.
Other axes stay suppressed until Tx and Tz return to the center region, even
with Dominant axis on. For other mappings the leading axis is checked each frame.

### Both buttons

Choose a mouse button from **Both buttons** or select **Press** and type a shortcut or macro using
the same syntax as the axis fields. Save the settings. With **Disabled**, each
physical button acts immediately and independently.

When a combined action is set, press both buttons within about 60 ms. Either
order works. A held action releases when either button comes up. A macro runs
once. Release both buttons before starting another action. This prevents
unwanted individual clicks. A quick single tap still clicks on release.
Single holds start after the short recognition window. Pressing the second
button during an established drag leaves the two actions independent.

The white crossed rings appear in the Windows notification area when Bridge
starts. Windows may put the icon under **Show hidden icons** (the up arrow
beside the clock). On Windows 10, drag it from there onto the taskbar to keep
it visible. Double-click to restore it or right-click for the tray menu.

### Keys, shortcuts and macros

Select **Press** and type a binding in the Negative or Positive field. Leave
a direction blank to ignore it. Invert swaps directions. Existing numeric
assignments from Preview 1 load as names.

| Example | Action |
| --- | --- |
| `Space`, `Left`, `F5` | Hold the named key |
| `Mouse left`, `Mouse right`, `Mouse middle` | Hold a mouse button |
| `Ctrl+Shift+S` | Hold a shortcut until release |
| `Ctrl+A, Ctrl+C` | Select all and copy once per deflection |

Type key names directly. Use + for simultaneous keys and a comma between
steps. Use Comma or Plus for the literal keys. Names are case insensitive.
Macros send up to 32 steps immediately, with up to 8 keys per step and 512
characters per field. They send input to the focused window. Test in a scratch
document first. An invalid entry leaves saved mappings intact and identifies
the axis and direction beside the Save button.

The press engages at 0.50 of the shaped response and releases below 0.35 to
avoid repeated presses from small fluctuations. Sensitivity below 0.50 cannot
reach the threshold. Filtering a direction out releases its action. Shared
keys and buttons stay down until the last source releases them.

The app integrates elapsed time, carrying fractions separately for both movement
and both wheel channels. It limits catch-up to 100 ms after a stall. Reconfiguring
or disconnecting clears residual movement and releases simulated buttons and keys.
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
- Enable both filters. Move diagonally while tilting gently and verify that
  only the highlighted pair acts. Hold forward and gently steer left and right
  without returning to center. Increase tilt and confirm scrolling or other
  actions stay suppressed until the pair centers. Repeat with Dominant axis off.
- In a scratch document test a held shortcut and a two-step macro. Hold the
  deflection and confirm the macro runs once. Center and deflect to repeat.
- Assign opposite arrows to a rotation axis. Verify direction changes, inversion,
  and release on centering, unplugging, disabling and exiting. Repeat with
  a mouse button shared with a physical button.
- Set Both buttons to Mouse middle. Press both in either order and confirm
  one middle click without stray left or right clicks. Check single taps,
  dragging, shortcuts, macros and disconnect while holding both.
- Minimize to the tray and check the white wireframe rings at your Windows
  display scaling. Verify that double-click and the context menu still work.
- Restart with the mode enabled and disabled. Verify settings survive, then
  check native navigation again after disabling desktop output.
