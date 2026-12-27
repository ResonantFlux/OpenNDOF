namespace OpenNDOF.App.Desktop;

// Photoshop reads modifiers at mouse-down. End the old drag before changing tools.
internal sealed class CanvasGesture(IMouseOutput output)
{
    private enum Tool { None, Hand, Scrub, Wheel }
    private Tool _tool;
    private bool _ctrl, _space, _drag, _releasing;
    private double _delay, _x, _y, _wheel;
    public bool Active => _tool != Tool.None;

    public bool Stop()
    {
        _releasing = true;
        if (_drag && !output.Button(ButtonTarget.Left, false)) return false;
        if (_drag) output.RestorePointer();
        _drag = false;
        if (_space && !output.Key(32, false)) return false;
        _space = false;
        if (_ctrl && !output.Key(17, false)) return false;
        _ctrl = false;
        _releasing = false;
        _tool = Tool.None;
        _delay = _x = _y = _wheel = 0;
        return true;
    }

    private static int Take(ref double fraction, double distance)
    {
        fraction += distance;
        int whole = (int)fraction;
        fraction -= whole;
        return whole;
    }

    public void Advance(ReadOnlySpan<double> rates, double seconds)
    {
        double x = rates[(int)Output.PanX], y = rates[(int)Output.PanY];
        double zoom = rates[(int)Output.ScrubZoom], wheel = rates[(int)Output.CtrlWheel];
        var tool = zoom != 0 ? Tool.Scrub : wheel != 0 ? Tool.Wheel :
            x != 0 || y != 0 ? Tool.Hand : Tool.None;
        if (Active && !output.GestureFocused) { Stop(); return; }
        if ((_releasing || tool != _tool) && !Stop()) return;
        if (tool == Tool.None) return;
        if (!Active)
        {
            if (!output.BeginGesture(tool != Tool.Wheel)) return;
            _tool = tool;
            if (tool != Tool.Hand && !(_ctrl = output.Key(17, true))) { Stop(); return; }
            if (tool != Tool.Wheel && !(_space = output.Key(32, true))) { Stop(); return; }
        }
        if (tool == Tool.Wheel)
        {
            int delta = Take(ref _wheel, wheel * seconds * 720);
            if (delta != 0) output.WheelDelta(delta);
            return;
        }
        // Give Photoshop time to activate the temporary tool before clicking.
        _delay += seconds;
        if (_delay < .025) return;
        int dx = Take(ref _x, (tool == Tool.Scrub ? zoom * 300 : x * 900) * seconds);
        int dy = tool == Tool.Hand ? Take(ref _y, y * 900 * seconds) : 0;
        if (dx == 0 && dy == 0) return;
        if (!_drag && !(_drag = output.Button(ButtonTarget.Left, true))) { Stop(); return; }
        output.Move(dx, dy);
    }
}
