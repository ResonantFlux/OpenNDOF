# SpaceNavigator for Notebooks (046D:C628)

A user confirmed that OpenNDOF Bridge recognizes the physical Notebook device. Individual axes, button behavior and COM activation still need hardware verification.

## Run on Windows 10 x64

Use Windows 10 22H2 x64 with the [Microsoft .NET 10 Desktop Runtime for x64](https://dotnet.microsoft.com/download/dotnet/10.0). Extract the entire ZIP into a stable directory and launch OpenNDOF.App.exe. The ZIP is framework-dependent. Keep the DLLs and JSON files together.

Only clients using TDxInput COM need registration. The included Register-ComServer.ps1 changes machine-wide registry entries and can replace another driver's registration. If needed, run it from the extracted directory in elevated 64-bit PowerShell. Run it with -Unregister before moving or deleting the folder. Removing entries may require repairing the previous driver to restore its registration.

## Changes and evidence

- KnownDevices.cs adds 046D:C628 as SpaceNavigator for Notebooks. It reuses the C626 family, OpenNDOF type code 6 and two programmable keys. README.md lists the model. SpaceDevice selects the first matching HID device.
- HidReadThread forwards the bytes read. SpaceDevice already dispatches 01 and 02 reports of at least seven bytes to HidReportParser. Each has three signed little-endian 16-bit values at offsets 1, 3 and 5. The existing parser divides by 350, applies profile scales and merges translation (X, −Z, Y) with rotation (Rx, Ry, Rz). No axis or UI changes were needed.
- Report 03 carries a low-bit-first button bitmap. Masks 01 and 02 represent keys 0 and 1. SpaceDevice.cs now also accepts a two-byte report (ID plus bitmap) only for 046D:C628 in case padding is absent. This is a precaution. Actual Windows report lengths remain unknown. The existing three-byte minimum for other devices is unchanged.
- [Blender's device mapping](https://github.com/blender/blender/blob/main/intern/ghost/intern/GHOST_NDOFManager.cc) groups C626 and C628 under a shared two-button SpaceNavigator map. FreeSpacenav uses [identical axis flags](https://github.com/FreeSpacenav/spacenavd/blob/3cba90fae275b63f2b2cf1b1ba4ad30e57764ec2/src/dev.c#L70-L72) and a [common USB decoder](https://github.com/FreeSpacenav/spacenavd/blob/3cba90fae275b63f2b2cf1b1ba4ad30e57764ec2/src/dev_usb_freebsd.c#L150-L175) for the split motion and button reports. These sources support reusing the input layout but do not establish identical HID descriptors.

## Build and validation

On Windows x64, install the .NET 10 SDK with NuGet access. Run from the repository root.

```powershell
dotnet test OpenNDOF.slnx -c Release
dotnet publish src/OpenNDOF.App -c Release -r win-x64 --self-contained false -o artifacts/OpenNDOF
Copy-Item LICENSE,NOTICE,Register-ComServer.ps1,docs/spacenavigator-notebooks.md artifacts/OpenNDOF
Compress-Archive -Path artifacts/OpenNDOF/* -DestinationPath artifacts/OpenNDOF-win-x64.zip
```

This ZIP was cross-published on Linux with SDK 10.0.405. A solution build with EnableWindowsTargeting=true and EnableComHosting=false compiled the tests. For the actual release, COM hosting remained enabled. After restoring for win-x64, the publish command above used these additional MSBuild options (adjust the package cache path as needed).

```sh
-p:EnableWindowsTargeting=true -p:ComHostSourcePath="$HOME/.nuget/packages/microsoft.netcore.app.host.win-x64/10.0.16/runtimes/win-x64/native/comhost.dll" -p:_ComHostLibraryExtension=.dll
```

The build produced existing MVVMTK0034 view-model warnings. Static checks covered the x64 Windows GUI executable, COM host with embedded class map, runtime configurations and ZIP integrity. The user subsequently confirmed Bridge detection on hardware. COM activation remains unverified.

CoreModelBehaviorTests updates the catalogue count and checks the new ID. SpaceDeviceTests injects signed values for all six axes and exercises independent, simultaneous and released buttons on both models, plus compact Notebook reports. Four catalogue tests and eight parser tests passed with the Windows Desktop framework removed from temporary test runtime configurations. Linux blocked SpaceDevice construction at COM apartment setup. In a separate test copy with only foreground monitor startup and disposal omitted, 15 of 17 SpaceDevice tests passed, including all three new cases. Two existing SpacePilot LCD tests could not load System.Drawing.Common. The release includes the original monitor. The full Windows suite remains pending.

## Physical verification checklist

1. Connect only the Notebook device. Check VID/PID and the displayed name. Capture raw input lengths and IDs, including button padding.
2. With default scales, translate and rotate each axis separately in both directions. Check direction, range, return to zero and combined motion against C626 if available.
3. Press each button alone, then together. Check physical order, single press events while held, independent releases and full release.
4. Reconnect and verify detection. For COM clients, check activation, type code, key count and motion in the target application. Repeat the smoke test with the original Navigator.
