# Blender native navigation

Blender reads the controller directly. Bridge's desktop assignments generate
additional mouse and keyboard events. To change the native response, enable
the included add-on once in each Blender installation (4.2 or newer).

1. Extract the Windows ZIP. In Blender, open **Edit → Preferences → Add-ons**.
   From the top-right menu choose **Install from Disk** and pick
   **OpenNDOF_Blender.py**. Enable **OpenNDOF Bridge**.
2. In Bridge, open **Applications → Blender**. Leave **Enable desktop mouse**
   off to avoid extra mouse events. Check **Sync Blender native navigation**.
3. Try **Pan and zoom** at 1 and **Rotation** at 8. Click **Save Blender profile**.
   Blender shares one sensitivity for pan and zoom. Reverse controls are
   relative to the directions in use before sync started.
4. In Blender, check the 3D mouse preferences, then pan, zoom and orbit in
   the 3D viewport. Change the values and save again. Verify the difference
   with the same cap pressure. Test the zoom axis, reversals and dead zone.
5. Clear sync and save, or revert Blender to General. Verify the original
   preferences return. Do this before uninstalling or upgrading the add-on.

The add-on checks %APPDATA%\OpenNDOF\mouse.json twice a second in graphical
sessions. It applies the saved Blender profile across Blender windows even
when Bridge is closed. It keeps OpenNDOF-original.json in Blender's user
configuration directory during sync to survive preference auto-save.
Background renders skip sync. Changing desktop curves, filters and mappings
does not remap Blender's raw input. Other applications retain their own
native settings.

The graphical integration test uses Blender 4.3.2. Verify other releases
and physical motion on Windows. Run the test in a fresh Blender instance
with the command in tests/blender_navigation.py. The test quits that instance.
