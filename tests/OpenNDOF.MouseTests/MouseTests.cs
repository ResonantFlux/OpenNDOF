using OpenNDOF.App.Desktop;
using OpenNDOF.Core.Input;
using System.Text.Json;

public class MouseTests
{
    private sealed class Recorder : IMouseOutput
    {
        public int X, Y, Vertical, Horizontal;
        public List<(ButtonTarget, bool)> Events = [];
        public void Move(int x, int y) { X += x; Y += y; }
        public void Scroll(int ticks, bool horizontal)
        {
            if (horizontal) Horizontal += ticks;
            else Vertical += ticks;
        }
        public bool Button(ButtonTarget target, bool down)
        {
            Events.Add((target, down));
            return true;
        }
    }

    private readonly Recorder _sink = new();
    private readonly MouseProcessor _mouse;
    private readonly MouseOptions _settings = new();
    private static readonly SensorState Full = new(1, 1, 1, 1, 1, 1);

    public MouseTests()
    {
        _mouse = new(_sink);
        foreach (var axis in _settings.Axes) axis.DeadZone = 0;
    }

    [Fact]
    public void DisabledByDefault()
    {
        _mouse.Advance(_settings, Full, 1);
        _mouse.SetButtons(_settings, new([0, 1]));
        Assert.Empty(_sink.Events);
        Assert.Equal((0, 0, 0, 0), (_sink.X, _sink.Y, _sink.Vertical, _sink.Horizontal));
    }

    [Theory]
    [InlineData(Curve.Linear, 1)]
    [InlineData(Curve.Quadratic, .5)]
    [InlineData(Curve.Cubic, .25)]
    public void CurvePreservesDirectionAndRescalesDeadZone(Curve curve, double expected)
    {
        var axis = new AxisOptions { DeadZone = .25, Invert = true, Sensitivity = 2, Curve = curve };
        Assert.Equal(0, axis.Shape(.25));
        Assert.Equal(expected, axis.Shape(-.625));
        Assert.Equal(-expected, axis.Shape(.625));
        Assert.Equal(-2, axis.Shape(1.2));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(1024)]
    public void IntegratesSignedFractionsAtDifferentRates(int frames)
    {
        _settings.Enabled = true;
        for (int i = 0; i < frames; i++)
            _mouse.Advance(_settings, new(-.125, .5, .25, 1, 1, 1), 1d / frames);
        Assert.Equal((-125, 250, 6), (_sink.X, _sink.Y, _sink.Vertical));
    }

    [Fact]
    public void SixAxesCombineAndFilterAfterMapping()
    {
        _settings.Enabled = true;
        _settings.Axes[3].Output = Output.Horizontal;
        _settings.Axes[4].Output = Output.MouseX;
        _settings.Axes[5].Output = Output.MouseY;
        _settings.Axes[5].Sensitivity = 2;
        _mouse.Advance(_settings, new(1, -1, .5, -.5, .5, .25), 1);
        Assert.Equal((1500, 1000, -12, -6), (_sink.X, _sink.Y, _sink.Vertical, _sink.Horizontal));
        _settings.Dominant = true;
        _mouse.Advance(_settings, Full, 1);
        Assert.Equal((1500, 3000, -12, -6), (_sink.X, _sink.Y, _sink.Vertical, _sink.Horizontal));
    }

    [Fact]
    public void SharedDragReleasesOnlyAfterLastButton()
    {
        _settings.Enabled = true;
        _settings.First = _settings.Second = ButtonTarget.Middle;
        foreach (int[] keys in new int[][] { [0], [0, 1], [1], [] })
            _mouse.SetButtons(_settings, new(keys));
        Assert.Equal([(ButtonTarget.Middle, true), (ButtonTarget.Middle, false)], _sink.Events);
    }

    [Fact]
    public void ResetReleasesBothOnceAndClearsFractions()
    {
        _settings.Enabled = true;
        _mouse.SetButtons(_settings, new([0, 1]));
        _mouse.Advance(_settings, Full, .00075);
        _mouse.Reset();
        _mouse.Reset();
        _mouse.Advance(_settings, Full, .00075);
        Assert.Equal(0, _sink.X);
        Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Right, true),
                      (ButtonTarget.Left, false), (ButtonTarget.Right, false)], _sink.Events);
    }

    [Fact]
    public void SettingsRoundTripAndRejectInvalidData()
    {
        var copy = _settings.Snapshot();
        copy.Axes[5].Output = Output.Horizontal;
        copy.Enabled = true;
        var saved = JsonSerializer.Deserialize<MouseOptions>(JsonSerializer.Serialize(copy))!;
        Assert.True(saved.Valid && saved.Enabled);
        Assert.Equal(Output.Horizontal, saved.Axes[5].Output);
        Assert.Equal(Output.Disabled, _settings.Axes[5].Output);
        saved.Axes[3].DeadZone = 1;
        Assert.False(saved.Valid);
    }

    private sealed class Device : IDeviceInput
    {
        public bool IsConnected { get; private set; } = true;
        public event EventHandler<SensorState>? UnscaledSensorUpdated;
        public event EventHandler<KeyboardState>? KeyboardUpdated;
        public event EventHandler? ConnectionChanged;

        public void Hold()
        {
            UnscaledSensorUpdated?.Invoke(this, SensorState.Zero);
            KeyboardUpdated?.Invoke(this, new([0]));
        }

        public void Disconnect()
        {
            IsConnected = false;
            ConnectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    [Theory]
    [InlineData("disable")]
    [InlineData("unplug")]
    [InlineData("exit")]
    public void LifecycleReleasesHeldButton(string action)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var device = new Device();
        try
        {
            using var service = new DesktopMouse(device, _sink, path);
            device.Hold();
            Assert.Empty(_sink.Events);
            service.Save(new() { Enabled = true });
            device.Hold();
            switch (action)
            {
                case "disable": service.Save(new()); break;
                case "unplug": device.Disconnect(); break;
                case "exit": service.Dispose(); break;
            }
            device.Hold();
            Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Left, false)], _sink.Events);
            using var next = new DesktopMouse(new Device(), new Recorder(), path);
            Assert.Equal(action != "disable", next.Edit().Enabled);
        }
        finally { File.Delete(path); }
    }
}
