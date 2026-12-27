"""Run with blender --factory-startup --python-exit-code 1 --python tests/blender_navigation.py"""
import json
import os
from pathlib import Path
import sys
import tempfile

import bpy

sys.path.insert(0, str(Path(__file__).resolve().parents[1] / "src" / "OpenNDOF.App"))
import OpenNDOF_Blender as addon
assert not bpy.app.background, "Run this test in a graphical Blender session."

with tempfile.TemporaryDirectory() as root:
    os.environ["APPDATA"] = root
    os.environ["BLENDER_USER_CONFIG"] = root
    assert Path(bpy.utils.user_resource("CONFIG", create=True)) == Path(root)
    file = Path(root) / "OpenNDOF" / "mouse.json"
    file.parent.mkdir()
    p = bpy.context.preferences.inputs
    original = {k: getattr(p, k) for k in dir(p) if k.startswith("ndof_")}
    profile = dict(Enabled=True, Translation=1, Rotation=8, DeadZone=.25,
                   VerticalZoom=True, FlipPanX=True, FlipPanY=False, FlipZoom=True,
                   FlipPitch=True, FlipYaw=False, FlipRoll=True)

    def save():
        app = dict(Enabled=False, Blender=profile)
        file.write_text(json.dumps({"Applications": {"blender": app}}))
        addon._poll()
        assert addon._error is None, addon._error

    def restored():
        assert all(getattr(p, k) == v for k, v in original.items())

    addon.register()
    save()
    assert p.ndof_deadzone == .25
    assert p.ndof_panx_invert_axis != original["ndof_panx_invert_axis"]
    assert p.ndof_rotz_invert_axis != original["ndof_rotz_invert_axis"]
    if hasattr(p, "ndof_translation_sensitivity"):
        assert p.ndof_translation_sensitivity == 1 and p.ndof_rotation_sensitivity == 8
    else:
        assert p.ndof_sensitivity == 1 and p.ndof_orbit_sensitivity == 8
    addon._original.clear()  # Simulate restarting after Blender saves preferences.
    profile["DeadZone"] = .125
    save()
    assert p.ndof_deadzone == .125
    assert p.ndof_panx_invert_axis != original["ndof_panx_invert_axis"]
    profile["Enabled"] = False
    save()
    restored()
    profile["Enabled"] = True
    save()
    file.unlink()
    addon._poll()
    restored()
    save()
    addon.unregister()
    restored()
    assert not bpy.app.timers.is_registered(addon._poll)
    print("Native Blender navigation checks passed", flush=True)
def quit_test():
    bpy.ops.wm.quit_blender()


bpy.app.timers.register(quit_test, first_interval=0.2)
