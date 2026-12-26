# Applications and system actions

Bridge switches desktop mappings when the foreground Windows process changes.
It matches the executable name case-insensitively, without the path or .exe.
Different versions with the same executable name share a profile. No window
titles or document names are needed for application matching.

## Configure an application

1. Connect the controller and open **Applications** in the sidebar. The last
   detected app remains visible when you return to Bridge.
2. Select Blender, Photoshop or InDesign. For another program, switch to it,
   return to Bridge and click **Use last app**, or click **Browse for .exe**.
   Browsing does not launch the executable.
3. Edit the desktop mouse, filters, axes, button mappings and system actions.
   Save before selecting another app. **Save mouse settings** and the three
   checkboxes at the top of the editor each save the entire selected profile.
4. Switch to the target app. The profile activates automatically. Editing a
   profile does not force that profile to be active in other programs.
5. **Revert to General** deletes that app's override after confirmation.

General is the same editor as the one in Configuration. Preview 7 settings
become General automatically. Apps inherit it until you save an override.
An override is an independent copy. Lighting and native 3D settings remain
separate. Desktop profiles are stored in %APPDATA%\OpenNDOF\mouse.json.

For Blender pan, zoom and rotation, follow [Blender setup](Blender.md).
In Photoshop, enable desktop mouse and map roll to zoom shortcuts. In InDesign,
assign the same axis to scrolling. General handles other programs.

## System

Choose system actions directly in any axis or button dropdown. For an axis,
choose the signed direction and set the opposite direction in the row below. Assign Button 1, Button 2, both together,
or either direction of any axis. Each input can serve one system action.
It takes priority over that direction or button's normal desktop mapping.
Native application actions remain independent.

- **Toggle desktop mouse** releases simulated buttons and keys when switched off.
  System controls remain available while normal desktop output is disabled.
- **Toggle dominant plane** and **Toggle dominant axis** change the active
  profile's filters. Toggles survive switching away and back for this session.
  Save the profile to make the current values the startup defaults.
- **Open Radial menu** sends the existing SC029 + R shortcut to the running
  [GoldenRatio Radial](https://github.com/ResonantFlux/Radial) script.

Axis triggers use the axis dead zone, curve, sensitivity and inversion before
dominant filtering. They activate at 0.50 and rearm below 0.35. They work even
when that axis has no regular output. A combined assignment allows about 60 ms
for the second switch and suppresses both individual actions during the chord.

## Radial setup

Run Radial.ahk with AutoHotkey v1.1.33+ Unicode as described in the Radial
repository, with Flight.dat and Radial.ini in place. The GoldenRatio.ahk
include setup also works with the original shortcut. Use the same Windows
privilege level for both programs. Check the physical shortcut first.
Bridge checks for a standard hidden AutoHotkey window named Radial.ahk or
GoldenRatio.ahk before sending the shortcut. Renamed or compiled scripts,
custom titles, paused hotkeys or a missing include can prevent activation.
The Applications page reports the last shortcut attempt. Bridge does not
install or launch scripts. A sent shortcut cannot confirm the wheel opened.

## Windows verification

- Switch among the three example apps and an unmapped program. Check the
  detected executable and test distinct mappings, then restart and repeat.
- Switch profiles during a drag or a held shortcut and check release. Test a
  quick individual tap and a two-button system assignment in both orders.
- Hold an axis past threshold. Check a single toggle until released and verify
  toggling desktop mouse back on while disabled.
- With Radial running, verify the wheel opens over the original app, uses that
  app's commands, and cancels with Escape. With the script stopped, confirm
  Bridge reports it missing and sends no text.
