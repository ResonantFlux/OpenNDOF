using OpenNDOF.Core.Input;

namespace OpenNDOF.App.Desktop;

public enum Output { Disabled, MouseX, MouseY, Vertical, Horizontal, Press, Zoom, BrushSize, PanX, PanY, ScrubZoom, CtrlWheel }
public enum Curve { Linear, Quadratic, Cubic }
public enum ButtonTarget { Disabled, Left, Right, Middle }

public sealed record AxisOptions
{
    public Output Output { get; set; }
    [System.Text.Json.Serialization.JsonConverter(typeof(PressTextConverter))]
    public string Negative { get; set; } = "";
    [System.Text.Json.Serialization.JsonConverter(typeof(PressTextConverter))]
    public string Positive { get; set; } = "";
    public bool Invert { get; set; }
    public double DeadZone { get; set; } = .08;
    public double Sensitivity { get; set; } = 1;
    public Curve Curve { get; set; }

    internal double Shape(double value)
    {
        double magnitude = Math.Clamp((Math.Abs(value) - DeadZone) / (1 - DeadZone), 0, 1);
        return Math.CopySign(Math.Pow(magnitude, 1 + (int)Curve), value)
            * Sensitivity * (Invert ? -1 : 1);
    }
}

public sealed record MouseOptions
{
    public bool BlinkOnSave { get; set; }
    public BlenderOptions Blender { get; set; } = new();
    public SystemActions SystemBindings { get; set; } = new();
    internal bool Listening => Enabled || SystemBindings.Any;
    public bool Enabled { get; set; }
    public bool DominantPlane { get; set; }
    public bool Dominant { get; set; }
    public ButtonTarget First { get; set; } = ButtonTarget.Left;
    public string Both { get; set; } = "None";
    public ButtonTarget Second { get; set; } = ButtonTarget.Right;
    public AxisOptions[] Axes { get; set; } =
    [
        new() { Output = Output.MouseX }, new() { Output = Output.Vertical },
        new() { Output = Output.MouseY }, new(), new(), new()
    ];

    public MouseOptions Snapshot() => this with { Blender = Blender with { }, SystemBindings = SystemBindings with { Inputs = new(SystemBindings.Inputs) }, Axes = Axes.Select(a => a with { }).ToArray() };

    public bool Valid => Blender is { Valid: true } && SystemBindings is { Valid: true } && Enum.IsDefined(First) && Enum.IsDefined(Second) && PressBinding.Parse(Both) != null
        && Axes is { Length: 6 } && Axes.All(a => a is not null
            && PressBinding.Parse(a.Negative) != null && PressBinding.Parse(a.Positive) != null
            && Enum.IsDefined(a.Output) && Enum.IsDefined(a.Curve)
            && a.DeadZone is >= 0 and <= .95 && a.Sensitivity is >= 0 and <= 5);
}

internal interface IMouseOutput
{
    bool BeginGesture(bool photoshop);
    bool GestureFocused { get; }
    void RestorePointer();
    void WheelDelta(int delta);
    void Move(int x, int y);
    void Scroll(int ticks, bool horizontal);
    bool Key(int virtualKey, bool down);
    bool Button(ButtonTarget target, bool down);
}

internal sealed class MouseProcessor(IMouseOutput output)
{
    private readonly CanvasGesture _canvas = new(output);
    private readonly double[] _fraction = new double[(int)Output.CtrlWheel + 1];
    private readonly PressBinding?[] _axisPress = new PressBinding?[6];
    private readonly PressBinding?[] _bindings = new PressBinding?[12];
    private readonly List<PressBinding> _pending = [];
    private bool _steering;
    private static readonly PressBinding ZoomIn = new("Zoom in", [[0x11, 0xBB]]);
    private static readonly PressBinding ZoomOut = new("Zoom out", [[0x11, 0xBD]]);
    private static readonly PressBinding Larger = new("Larger brush", [[0xDD]]);
    private static readonly PressBinding Smaller = new("Smaller brush", [[0xDB]]);

    // Keep an independent signed phase per control. Tap immediately on engagement.
    private void Repeat(Output channel, double value, double seconds, double speed,
        PressBinding positive, PressBinding negative)
    {
        ref double phase = ref _fraction[(int)channel];
        if (value == 0) { phase = 0; return; }
        var target = value > 0 ? positive : negative;
        if (Math.Sign(phase) != Math.Sign(value))
        {
            Play(target);
            phase = Math.Sign(value);
        }
        phase += value * seconds * speed;
        while (Math.Abs(phase) >= 2)
        {
            phase -= Math.Sign(value);
            Play(target);
        }
    }
    private readonly Trigger[] _latched = new Trigger[6];
    private int _previousButtons;
    public event Action? Toggled;
    public event Action? RadialRequested;

    private void Fire(MouseOptions options, Trigger trigger)
    {
        var action = options.SystemBindings.Get(trigger);
        if (action == SystemCommand.Radial) { RadialRequested?.Invoke(); return; }
        if (action == SystemCommand.Desktop)
        {
            options.Enabled = !options.Enabled;
            Array.Clear(_fraction);
            Array.Clear(_axisPress);
            _pending.Clear();
            _steering = false;
        }
        else if (action == SystemCommand.Plane) options.DominantPlane = !options.DominantPlane;
        else if (action == SystemCommand.Axis) options.Dominant = !options.Dominant;
        else return;
        Toggled?.Invoke();
    }

    private void ButtonEdges(MouseOptions options)
    {
        int mask = _buttons.Combined != null ? 4 : _buttons.IndividualMask;
        int edges = mask & ~_previousButtons;
        _previousButtons = mask;
        if ((edges & 1) != 0) Fire(options, Trigger.First);
        if ((edges & 2) != 0) Fire(options, Trigger.Second);
        if ((edges & 4) != 0) Fire(options, Trigger.Both);
    }

    // Evaluate before dominance so a control can turn off the filter that hides it.
    private bool SystemAxis(MouseOptions options, int index, double value, double raw)
    {
        bool positive = options.Axes[index].Invert ? raw < 0 : raw > 0;
        var trigger = (Trigger)((int)Trigger.TxMinus + 2 * index + (positive ? 1 : 0));
        bool assigned = options.SystemBindings.Uses(trigger);
        if (_latched[index] != trigger || Math.Abs(value) < .35) _latched[index] = Trigger.None;
        if (assigned && _latched[index] == Trigger.None && Math.Abs(value) >= .5)
        {
            _latched[index] = trigger;
            Fire(options, trigger);
        }
        return assigned;
    }

    private PressBinding Binding(int i, AxisOptions axis, double value)
    {
        string text = value < 0 ? axis.Negative : axis.Positive;
        ref var cached = ref _bindings[2 * i + (value < 0 ? 0 : 1)];
        if (cached?.Text != text) cached = PressBinding.Parse(text) ?? PressBinding.Empty;
        return cached;
    }

    private readonly List<int> _held = [];
    private readonly List<int> _wanted = [];
    private readonly ButtonPair _buttons = new();
    public bool HasHeldButtons => _held.Count != 0 || _canvas.Active;

    public void Reset()
    {
        _steering = false;
        _pending.Clear();
        Array.Clear(_fraction);
        Array.Clear(_axisPress);
        Array.Clear(_latched);
        _previousButtons = 0;
        SetButtons(null, KeyboardState.Empty);
    }

    public void SetButtons(MouseOptions? options, KeyboardState keys)
    {
        var previous = _buttons.Combined;
        if (options is { Listening: true })
        {
            bool pair = options.SystemBindings.Uses(Trigger.Both);
            _buttons.Update(pair || !options.Enabled ? "None" : options.Both, keys, () =>
            {
                ButtonEdges(options);
                SyncPresses(options);
            }, pair);
            ButtonEdges(options);
        }
        else _buttons.Reset();
        SyncPresses(options);
        if (options is { Enabled: true } && previous == null && _buttons.Combined is { Steps.Length: > 1 } macro)
            Play(macro);
    }

    private bool Send(int id, bool down) => id < 0
        ? output.Button((ButtonTarget)(-id), down) : output.Key(id, down);

    private void SyncPresses(MouseOptions? options)
    {
        _wanted.Clear();
        if (options is { Enabled: true })
        {
            if (!options.SystemBindings.Uses(Trigger.First) && (_buttons.IndividualMask & 1) != 0) _wanted.Add(-(int)options.First);
            if (!options.SystemBindings.Uses(Trigger.Second) && (_buttons.IndividualMask & 2) != 0) _wanted.Add(-(int)options.Second);
            if (_buttons.Combined is { Steps.Length: 1 } pair) _wanted.AddRange(pair.Steps[0]);
            foreach (var binding in _axisPress)
                if (binding is { Steps.Length: 1 }) _wanted.AddRange(binding.Steps[0]);
            _wanted.RemoveAll(id => id == 0);
        }

        if (_canvas.Active && (options is not { Enabled: true } || _wanted.Count > 0) && !_canvas.Stop()) return;
        // Union all owners before releasing. Failed transitions retry on the next tick.
        ReleaseUnwanted();
        foreach (int id in _wanted)
            if (!_held.Contains(id) && Send(id, true)) _held.Add(id);
    }

    private bool ReleaseUnwanted()
    {
        bool ok = true;
        for (int i = _held.Count - 1; i >= 0; i--)
        {
            int id = _held[i];
            if (_wanted.Contains(id)) continue;
            if (Send(id, false)) _held.RemoveAt(i);
            else ok = false;
        }
        return ok;
    }

    private void Play(PressBinding binding)
    {
        foreach (int[] chord in binding.Steps)
        {
            foreach (int id in chord)
            {
                if (_held.Contains(id)) continue;
                if (!Send(id, true))
                {
                    ReleaseUnwanted();
                    return;
                }
                _held.Add(id);
            }
            if (!ReleaseUnwanted()) return;
        }
    }

    private static bool CursorAxis(AxisOptions axis) =>
        axis.Output is Output.MouseX or Output.MouseY or Output.PanX or Output.PanY && axis.Sensitivity > 0;

    // Apply the center dead zone along the stick direction. A small correction
    // perpendicular to a large deflection then contributes immediately.
    private static void ShapeStick(MouseOptions options, ReadOnlySpan<double> values, Span<double> shaped)
    {
        double x = values[0], z = values[2];
        double radius = Math.Sqrt(x * x + z * z);
        if (radius == 0) return;
        double dead = (x * x * options.Axes[0].DeadZone + z * z * options.Axes[2].DeadZone)
                      / (radius * radius);
        double gain = Math.Clamp((radius - dead) / (radius * (1 - dead)), 0, 1);
        for (int i = 0; i <= 2; i += 2)
        {
            var axis = options.Axes[i];
            double v = Math.Clamp(values[i] * gain, -1, 1);
            // Shape speed by radius so nonlinear curves preserve small changes in heading.
            double speed = Math.Pow(Math.Min(1, radius * gain), (int)axis.Curve);
            shaped[i] = v * speed * axis.Sensitivity * (axis.Invert ? -1 : 1);
        }
    }

    public void Advance(MouseOptions options, SensorState sensor, double seconds)
    {
        if (!options.Listening || seconds <= 0) return;
        _buttons.Advance(seconds);
        ButtonEdges(options);
        ReadOnlySpan<double> values = [sensor.Tx, sensor.Ty, sensor.Tz, sensor.Rx, sensor.Ry, sensor.Rz];
        Span<double> rates = stackalloc double[(int)Output.CtrlWheel + 1];
        rates.Clear();
        Span<double> shaped = stackalloc double[6];
        int winner = 0;
        bool stick = options.DominantPlane && CursorAxis(options.Axes[0]) && CursorAxis(options.Axes[2]);
        if (stick) ShapeStick(options, values, shaped);
        for (int i = 0; i < values.Length; i++)
        {
            var axis = options.Axes[i];
            double v = axis.Shape(values[i]);
            if (SystemAxis(options, i, v, values[i]) || axis.Output == Output.Disabled ||
                (axis.Output == Output.Press && Binding(i, axis, v).Steps.Length == 0))
                shaped[i] = 0;
            else if (!stick || i is not (0 or 2)) shaped[i] = v;
        }
        if (!options.Enabled)
        {
            SyncPresses(options);
            return;
        }
        for (int i = 1; i < shaped.Length; i++)
        {
            if (Math.Abs(shaped[i]) > Math.Abs(shaped[winner])) winner = i;
        }

        // Tx and Tz are physical left/right and forward/back, regardless of remapping.
        bool leads = winner is 0 or 2 && shaped[winner] != 0;
        _steering = stick && (leads || _steering && (shaped[0] != 0 || shaped[2] != 0));
        bool plane = options.DominantPlane && (leads || _steering);
        for (int i = 0; i < values.Length; i++)
        {
            var axis = options.Axes[i];
            bool allow = plane ? i is 0 or 2 : !options.Dominant || i == winner;
            double v = allow ? shaped[i] : 0;
            if (axis.Output == Output.Press)
            {
                var target = Binding(i, axis, v);
                // Separate engage/release thresholds avoid chatter near the boundary.
                bool held = ReferenceEquals(_axisPress[i], target);
                bool active = target.Steps.Length > 0 && Math.Abs(v) >= (held ? .35 : .50);
                if (active && !held && target.Steps.Length > 1) _pending.Add(target);
                _axisPress[i] = active ? target : null;
            }
            else
            {
                _axisPress[i] = null;
                rates[(int)axis.Output] += v;
            }
        }
        SyncPresses(options);

        if (_held.Count == 0 && _pending.Count == 0 && rates[(int)Output.BrushSize] == 0)
            _canvas.Advance(rates, seconds);
        else if (!_canvas.Stop()) return;
        foreach (var macro in _pending) Play(macro);
        _pending.Clear();

        int x = Take(Output.MouseX, rates[1] * seconds * 1000);
        int y = Take(Output.MouseY, rates[2] * seconds * 1000);
        if (x != 0 || y != 0) output.Move(x, y);
        int vertical = Take(Output.Vertical, rates[3] * seconds * 12);
        int horizontal = Take(Output.Horizontal, rates[4] * seconds * 12);
        if (vertical != 0) output.Scroll(vertical, false);
        if (horizontal != 0) output.Scroll(horizontal, true);
        Repeat(Output.Zoom, rates[(int)Output.Zoom], seconds, 5, ZoomIn, ZoomOut);
        Repeat(Output.BrushSize, rates[(int)Output.BrushSize], seconds, 14, Larger, Smaller);
    }

    private int Take(Output channel, double amount)
    {
        ref double remainder = ref _fraction[(int)channel];
        remainder += amount;
        int whole = (int)remainder;
        remainder -= whole;
        return whole;
    }
}
