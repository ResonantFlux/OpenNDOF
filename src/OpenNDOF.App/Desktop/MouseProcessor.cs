using OpenNDOF.Core.Input;

namespace OpenNDOF.App.Desktop;

public enum Output { Disabled, MouseX, MouseY, Vertical, Horizontal }
public enum Curve { Linear, Quadratic, Cubic }
public enum ButtonTarget { Disabled, Left, Right, Middle }

public sealed record AxisOptions
{
    public Output Output { get; set; }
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
            && Enum.IsDefined(a.Output) && Enum.IsDefined(a.Curve)
            && a.DeadZone is >= 0 and <= .95 && a.Sensitivity is >= 0 and <= 5);
}

internal interface IMouseOutput
{
    void Move(int x, int y);
    void Scroll(int ticks, bool horizontal);
    bool Button(ButtonTarget target, bool down);
}

internal sealed class MouseProcessor(IMouseOutput output)
{
    private readonly double[] _fraction = new double[5];
    private readonly bool[] _held = new bool[4];
    public bool HasHeldButtons => Array.IndexOf(_held, true) >= 0;

    public void Reset()
    {
        Array.Clear(_fraction);
        SetButtons(null, KeyboardState.Empty);
    }

    public void SetButtons(MouseOptions? options, KeyboardState keys)
    {
        for (int i = 1; i < _held.Length; i++)
        {
            var target = (ButtonTarget)i;
            bool down = options is { Enabled: true } &&
                ((options.First == target && keys.IsPressed(0)) ||
                 (options.Second == target && keys.IsPressed(1)));
            if (down != _held[i] && output.Button(target, down))
                _held[i] = down;
        }
    }

    public void Advance(MouseOptions options, SensorState sensor, double seconds)
    {
        if (!options.Enabled || seconds <= 0) return;
        ReadOnlySpan<double> values = [sensor.Tx, sensor.Ty, sensor.Tz, sensor.Rx, sensor.Ry, sensor.Rz];
        Span<double> rates = stackalloc double[5];
        rates.Clear();
        double strongest = 0;
        int winner = 0;
        for (int i = 0; i < values.Length; i++)
        {
            var axis = options.Axes[i];
            if (axis.Output == Output.Disabled) continue;
            double v = axis.Shape(values[i]);
            if (!options.Dominant) rates[(int)axis.Output] += v;
            else if (Math.Abs(v) > Math.Abs(strongest))
            {
                strongest = v;
                winner = (int)axis.Output;
            }
        }
        if (options.Dominant) rates[winner] = strongest;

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
