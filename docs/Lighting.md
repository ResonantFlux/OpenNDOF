# SpaceNavigator for Notebooks lighting

Open **Configuration → Lighting** below the axis and button controls. Choose an
LED ring mode and select **Save lighting**. Settings apply to the SpaceNavigator
for Notebooks (046D:C628) independently of desktop mouse emulation.

| LED ring mode | Normal behaviour |
| --- | --- |
| Off (default) | Ring stays dark between alerts |
| On | Ring stays lit between alerts |
| Slow blink | One blink per second |
| Fast blink | Two blinks per second |

Bridge saves the ring mode, local alert preference and alert speed in
`%APPDATA%\OpenNDOF\lighting.json`. You can save while disconnected.
Bridge applies the saved settings when you connect or reconnect, even without
opening Configuration. Exiting Bridge or disconnecting from the dashboard
turns the ring off when the device is reachable. Closing to the tray keeps it
running. If flashing lights cause discomfort, leave blinking and alerts off.

## Local alerts

Enable **Local alerts**, choose Slow blink or Fast blink and click **Save lighting**.
Click **Test alert** to check the result. The ring blinks for six seconds and
returns to its normal mode. For a visible difference, choose a speed different
from the normal ring mode. Additional signals during an alert are ignored.

To keep the ring dark at all times, select Off, clear Local alerts and save.
Saving also stops any active alert.

Double-click **Test-LED-Alert.cmd** in the extracted folder to test an external
signal. Any application or automation rule in the same Windows session can run
the following command from that folder or use the full executable path.

```powershell
.\OpenNDOF.App.exe --led-alert
```

The sender returns 0 when it signals the listener and 1 if it cannot reach it.
The listener is available while Bridge is running with a supported device
connected and alerts enabled. No email account, message content or network
connection is needed. A mail client still needs a rule or extension to invoke
the command when new mail arrives.

## Hardware checks

Try each mode for more than six seconds. Test a fast alert over slow blinking,
then test an alert with the ring normally off. Restart Bridge and reconnect on
the dashboard. Check that the selected mode and local alerts work before
opening Configuration. Verify the ring turns off when exiting from the tray.
