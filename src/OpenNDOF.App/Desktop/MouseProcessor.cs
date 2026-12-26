using OpenNDOF.Core.Input;

namespace OpenNDOF.App.Desktop;

public enum Output { Disabled, MouseX, MouseY, Vertical, Horizontal, Press }
public enum Curve { Linear, Quadratic, Cubic }
public enum ButtonTarget { Disabled, Left, Right, Middle }

public sealed record AxisOptions
{
    public Output Output { get; set; }
    public int Negative { get; set; }
    public int Positive { get; set; }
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
    public bool Enabled { get; set; }
    public bool DominantPlane { get; set; }
    public bool Dominant { get; set; }
    public ButtonTarget First { get; set; } = ButtonTarget.Left;
    public ButtonTarget Second { get; set; } = ButtonTarget.Right;
    public AxisOptions[] Axes { get; set; } =
    [
        new() { Output = Output.MouseX }, new() { Output = Output.Vertical },
        new() { Output = Output.MouseY }, new(), new(), new()
    ];

    public MouseOptions Snapshot() => this with { Axes = Axes.Select(a => a with { }).ToArray() };

    public bool Valid => Enum.IsDefined(First) && Enum.IsDefined(Second)
        && Axes is { Length: 6 } && Axes.All(a => a is not null
            && PressTargets.Names.ContainsKey(a.Negative) && PressTargets.Names.ContainsKey(a.Positive)
            && Enum.IsDefined(a.Output) && Enum.IsDefined(a.Curve)
            && a.DeadZone is >= 0 and <= .95 && a.Sensitivity is >= 0 and <= 5);
}

internal interface IMouseOutput
{
    void Move(int x, int y);
    void Scroll(int ticks, bool horizontal);
    bool Key(int virtualKey, bool down);
    bool Button(ButtonTarget target, bool down);
}

internal sealed class MouseProcessor(IMouseOutput output)
{
    private readonly double[] _fraction = new double[5];
    private readonly int[] _axisPress = new int[6];
    private readonly HashSet<int> _held = [];
    private readonly HashSet<int> _wanted = [];
    private KeyboardState _physical = KeyboardState.Empty;
    public bool HasHeldButtons => _held.Count != 0;

    public void Reset()
    {
        Array.Clear(_fraction);
        Array.Clear(_axisPress);
        SetButtons(null, KeyboardState.Empty);
    }

    public void SetButtons(MouseOptions? options, KeyboardState keys)
    {
        _physical = keys;
        SyncPresses(options);
    }

    private bool Send(int id, bool down) => id < 0
        ? output.Button((ButtonTarget)(-id), down) : output.Key(id, down);

    private void SyncPresses(MouseOptions? options)
    {
        _wanted.Clear();
        if (options is { Enabled: true })
        {
            if (_physical.IsPressed(0)) _wanted.Add(-(int)options.First);
            if (_physical.IsPressed(1)) _wanted.Add(-(int)options.Second);
            foreach (int id in _axisPress) _wanted.Add(id);
            _wanted.Remove(0);
        }

        // Union all owners before releasing. Failed transitions retry on the next tick.
        foreach (int id in _held)
            if (!_wanted.Contains(id) && Send(id, false)) _held.Remove(id);
        foreach (int id in _wanted)
            if (!_held.Contains(id) && Send(id, true)) _held.Add(id);
    }

    public void Advance(MouseOptions options, SensorState sensor, double seconds)
    {
        if (!options.Enabled || seconds <= 0) return;
        ReadOnlySpan<double> values = [sensor.Tx, sensor.Ty, sensor.Tz, sensor.Rx, sensor.Ry, sensor.Rz];
        Span<double> rates = stackalloc double[5];
        rates.Clear();
        Span<double> shaped = stackalloc double[6];
        int winner = 0;
        for (int i = 0; i < values.Length; i++)
        {
            var axis = options.Axes[i];
            double v = axis.Output == Output.Disabled ? 0 : axis.Shape(values[i]);
            if (axis.Output == Output.Press && (v < 0 ? axis.Negative : axis.Positive) == 0)
                v = 0;
            shaped[i] = v;
            if (Math.Abs(v) > Math.Abs(shaped[winner])) winner = i;
        }

        // Tx and Tz are physical left/right and forward/back, regardless of remapping.
        bool plane = options.DominantPlane && winner is 0 or 2 && shaped[winner] != 0;
        for (int i = 0; i < values.Length; i++)
        {
            var axis = options.Axes[i];
            bool allow = plane ? i is 0 or 2 : !options.Dominant || i == winner;
            double v = allow ? shaped[i] : 0;
            if (axis.Output == Output.Press)
            {
                int target = v < 0 ? axis.Negative : axis.Positive;
                // Separate engage/release thresholds avoid chatter near the boundary.
                double threshold = _axisPress[i] == target ? .35 : .50;
                _axisPress[i] = Math.Abs(v) >= threshold ? target : 0;
            }
            else
            {
                _axisPress[i] = 0;
                rates[(int)axis.Output] += v;
            }
        }
        SyncPresses(options);

        int x = Take(Output.MouseX, rates[1] * seconds * 1000);
        int y = Take(Output.MouseY, rates[2] * seconds * 1000);
        if (x != 0 || y != 0) output.Move(x, y);
        int vertical = Take(Output.Vertical, rates[3] * seconds * 12);
        int horizontal = Take(Output.Horizontal, rates[4] * seconds * 12);
        if (vertical != 0) output.Scroll(vertical, false);
        if (horizontal != 0) output.Scroll(horizontal, true);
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
