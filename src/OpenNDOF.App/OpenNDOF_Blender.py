bl_info = {
    "name": "OpenNDOF Bridge",
    "author": "OpenNDOF",
    "version": (1, 0, 0),
    "blender": (4, 2, 0),
    "category": "Input",
    "description": "Use the native navigation settings saved in Bridge's Blender profile",
}

import json
import os
from pathlib import Path

import bpy

_original = {}
_last = None
_error = None


def _profile():
    path = Path(os.environ["APPDATA"]) / "OpenNDOF" / "mouse.json"
    try:
        apps = json.loads(path.read_text(encoding="utf-8-sig")).get("Applications", {})
    except FileNotFoundError:
        return None
    for name, app in apps.items():
        if name.casefold() == "blender":
            profile = app.get("Blender", {})
            if profile.get("Enabled") is True:
                return profile
    return None


def _targets(p, profile):
    values = {"ndof_deadzone": profile["DeadZone"]}
    for field, names in (
        ("Translation", ("ndof_translation_sensitivity", "ndof_sensitivity")),
        ("Rotation", ("ndof_rotation_sensitivity", "ndof_orbit_sensitivity")),
    ):
        key = next((name for name in names if hasattr(p, name)), None)
        if not key:
            raise ValueError("Unsupported Blender NDOF sensitivity settings")
        values[key] = profile[field]
    vertical = profile["VerticalZoom"]
    if hasattr(p, "ndof_zoom_direction"):
        values["ndof_zoom_direction"] = "NDOF_ZOOM_UP" if vertical else "NDOF_ZOOM_FORWARD"
    elif hasattr(p, "ndof_pan_yz_swap_axis"):
        values["ndof_pan_yz_swap_axis"] = vertical
    for key, field in (
        ("ndof_panx_invert_axis", "FlipPanX"),
        ("ndof_pany_invert_axis", "FlipPanY"),
        ("ndof_panz_invert_axis", "FlipZoom"),
        ("ndof_zoom_invert", "FlipZoom"),
        ("ndof_rotx_invert_axis", "FlipPitch"),
        ("ndof_roty_invert_axis", "FlipYaw"),
        ("ndof_rotz_invert_axis", "FlipRoll"),
    ):
        if hasattr(p, key):
            values[key] = bool(_original.get(key, getattr(p, key))) ^ profile[field]
    return values


def _sync(profile):
    global _last
    p = bpy.context.preferences.inputs
    # Blender may auto-save preferences while the override is active.
    backup = Path(bpy.utils.user_resource("CONFIG", create=True)) / "OpenNDOF-original.json"
    if not _original and backup.exists():
        saved = json.loads(backup.read_text(encoding="utf-8"))
        _original.update({k: v for k, v in saved.items() if k.startswith("ndof_") and hasattr(p, k)})
    if profile is None:
        for key, value in _original.items():
            setattr(p, key, value)
        if _original:
            backup.unlink(missing_ok=True)
            _original.clear()
    else:
        values = _targets(p, profile)
        if not _original:
            original = {key: getattr(p, key) for key in values}
            temp = backup.with_suffix(".tmp")
            temp.write_text(json.dumps(original), encoding="utf-8")
            temp.replace(backup)
            _original.update(original)
        for key, value in values.items():
            setattr(p, key, value)
    _last = profile


def _poll():
    global _error
    try:
        profile = _profile()
        if profile != _last:
            _sync(profile)
        _error = None
    except Exception as exc:
        if str(exc) != _error:
            _error = str(exc)
            print("OpenNDOF Bridge:", _error)
    return 0.5


def register():
    if bpy.app.background:
        return  # No window manager to receive NDOF preference updates.
    global _last
    _last = object()
    bpy.app.timers.register(_poll, first_interval=0.1, persistent=True)


def unregister():
    if bpy.app.timers.is_registered(_poll):
        bpy.app.timers.unregister(_poll)
    if _original:
        _sync(None)
