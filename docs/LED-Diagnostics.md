# SpaceNavigator for Notebooks LED diagnostic

Windows 10 x64 · OpenNDOF Bridge 1.1.0 Preview 5 · USB 046D:C628

Exit the old Bridge from its tray menu. Extract the entire ZIP into a new folder
and run OpenNDOF.App.exe with the .NET 10 Desktop Runtime x64 installed.
Connect on the dashboard and open **Configuration → LED diagnostics**.
Desktop mouse emulation can stay off. No LED commands run at startup.
Only the connected 046D:C628 with a 2–64 byte HID output report is eligible.

## What to try

1. Note the initial state of the blue ring. Press **On**, then **Stop / Off**.
   If neither changes the ring, stop here and copy the status line or send
   a screenshot. The app cannot read back the physical light.
2. On and both blink tests now use code 1. Check for alternating 04 01
   and 04 00 in the status line while blinking. With the light off, try **Slow blink** (once per second) and **Fast blink**
   (twice per second). Each runs for six seconds and restores the previous
   steady setting. Skip flashing effects if sensitive to flashing lights.
3. Move the slider to **1**, **7**, then **15**. Press **Test level** after
   each change. These are experimental output codes, not percentages.
   Note whether the whole ring changes intensity, separate areas light up,
   or everything looks identical.
4. Try **Pulse**. This varies the odd codes from 15 down to 1 and back over
   two seconds, three times. If only code 1 illuminates the ring, the pulse
   can appear as a short flash rather than a smooth change in brightness.
   No rapid software PWM is used.
5. Check that the cursor and buttons still work during an effect. **Stop / Off**
   cancels the effect, switches off the ring and disables local triggers.
   The app attempts to turn off a light it has activated on normal exit or
   dashboard disconnect. Unplugging can interrupt that last write.

## Optional application-independent alert test

Check **Allow local alert signals this session** and leave Bridge running.
Press **Test alert** to check the local signal without PowerShell. Wait for
the six-second blink to finish, then double-click **Test-LED-Alert.cmd** in
the extracted folder to check signaling from a second process. It locates
the EXE beside itself even when the working directory is elsewhere.

For a manual command, open the extracted folder containing OpenNDOF.App.exe
in File Explorer. Type powershell in its address bar, press Enter, then run

```powershell
.\OpenNDOF.App.exe --led-alert
```

The second process signals the running Bridge and exits. A new alert starts
a six-second slow blink and restores the steady setting. Signals during an
active test are coalesced or ignored. A sender exit code of 0 means the signal
was sent, not that the LED lit. Exit code 1 means no accessible listener.
Any program in the same Windows session with access to the named event can
request this effect. No network listener, message contents or credentials
are involved. Disconnecting or exiting disarms it.

This tests the receiving end of a notification integration. A mail client,
extension or automation rule would still need to invoke the command when new
mail arrives. This build does not monitor Thunderbird or Windows notifications.

## What to report

- Status line after On and Off, including the output length and B/V counts
- Whether on/off and each blink speed worked
- Appearance at 1, 7 and 15 and whether Pulse faded smoothly
- Optional alert result and any change in pointing or button response

B and V count the HID output button and value capability records. They cover
the interface, not necessarily this light. A successful write means Windows
accepted the report. Brightness needs visual confirmation. The on/off test
uses [FreeSpacenav's output report convention](https://github.com/FreeSpacenav/spacenavd/blob/3cba90fae275b63f2b2cf1b1ba4ad30e57764ec2/src/dev_usb_freebsd.c#L52-L76).
