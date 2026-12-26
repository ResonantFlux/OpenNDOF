using OpenNDOF.App.Desktop;
using OpenNDOF.Core.Input;
using System.Text.Json;

public class MouseTests
{
    private sealed class Recorder : IMouseOutput
    {
        public int X, Y, Vertical, Horizontal, Delta, Restores;
        public bool GestureFocused { get; set; } = true;
        public bool BeginGesture(bool photoshop) => true;
        public void RestorePointer() => Restores++;
        public void WheelDelta(int delta) => Delta += delta;
        public List<(int, bool)> KeyEvents = [];
        public bool Key(int virtualKey, bool down)
        {
            KeyEvents.Add((virtualKey, down));
            return true;
        }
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

    [Fact]
    public void PhotoshopHandPansDiagonallyAndReleasesAtCenter()
    {
        var app = Photoshop.Defaults();
        Assert.True(app.Valid && app.Enabled && app.BlinkOnSave);
        Assert.Equal(ButtonTarget.Disabled, app.First);
        Assert.Equal(ButtonTarget.Disabled, app.Second);
        Assert.Equal("None", app.Both);
        _mouse.Advance(app, new(1, .2, -1, 1, .2, 1), .1);
        Assert.True(_sink.X > 0 && _sink.Y < 0);
        Assert.Equal((0, 0), (_sink.Vertical, _sink.Horizontal));
        _mouse.Advance(app, new(0, 0, 0, 1, 0, 1), .1);
        Assert.Equal([(32, true), (32, false)], _sink.KeyEvents);
        Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Left, false)], _sink.Events);
        Assert.Equal(1, _sink.Restores);
    }

    [Fact]
    public void ScrubReversesWithoutReclickingAndReleasesBeforeBrush()
    {
        var app = Photoshop.Defaults();
        _mouse.Advance(app, new(0, 1, 0, 0, 0, 0), .008);
        Assert.Empty(_sink.Events);
        _mouse.Advance(app, new(0, 1, 0, 0, 0, 0), .1);
        Assert.True(_sink.X > 0);
        _mouse.Advance(app, new(0, -1, 0, 0, 0, 0), .1);
        Assert.Equal(0, _sink.X);
        Assert.Single(_sink.Events);
        _mouse.Advance(app, new(0, 0, 0, 0, 1, 0), .1);
        _mouse.Advance(app, new(0, 0, 0, 0, -1, 0), .01);
        Assert.Equal(new[] {17, 32, 0xDD, 0xDD, 0xDB},
            _sink.KeyEvents.Where(k => k.Item2).Select(k => k.Item1));
        foreach (var group in _sink.KeyEvents.GroupBy(k => k.Item1))
            Assert.Equal(group.Count(k => k.Item2), group.Count(k => !k.Item2));
        Assert.False(_mouse.HasHeldButtons);
    }

    [Fact]
    public void HighResolutionCtrlWheelAccumulatesSmallDeltas()
    {
        var app = Photoshop.Defaults();
        app.Axes[1].Output = Output.CtrlWheel;
        for (int i = 0; i < 10; i++)
            _mouse.Advance(app, new(0, 1, 0, 0, 0, 0), .008);
        Assert.Equal(57, _sink.Delta);
        Assert.Empty(_sink.Events);
        _mouse.Reset();
        Assert.Equal([(17, true), (17, false)], _sink.KeyEvents);
    }

    [Fact]
    public void FocusLossDuringToolActivationCancelsBeforeClick()
    {
        var app = Photoshop.Defaults();
        var motion = new SensorState(0, 1, 0, 0, 0, 0);
        _mouse.Advance(app, motion, .008);
        _sink.GestureFocused = false;
        _mouse.Advance(app, motion, .1);
        Assert.Empty(_sink.Events);
        Assert.False(_mouse.HasHeldButtons);
    }

    [Fact]
    public void ResetDuringScrubReleasesDragAndModifiers()
    {
        _mouse.Advance(Photoshop.Defaults(), new(0, 1, 0, 0, 0, 0), .1);
        _mouse.Reset();
        Assert.Equal([(17, true), (32, true), (32, false), (17, false)], _sink.KeyEvents);
        Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Left, false)], _sink.Events);
        Assert.False(_mouse.HasHeldButtons);
    }

    [Theory]
    [InlineData("photo.psd @ 100% (RGB/8) - Saving 35%", true)]
    [InlineData("Saving: 9 %", true)]
    [InlineData("Saving.psd @ 100%", false)]
    [InlineData("Save As", false)]
    [InlineData("photo.psd @ 100%", false)]
    public void SaveProgressRequiresVisiblePercentage(string title, bool expected) =>
        Assert.Equal(expected, Photoshop.IsProgress(title));

    [Fact]
    public void PhotoshopMonitoringFollowsSavedProfileAndFocus()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var device = new Device();
        try
        {
            using var service = new DesktopMouse(device, _sink, path);
            device.Focus("Photoshop.exe");
            Assert.False(service.MonitorSave);
            Assert.Null(service.SaveDraft(Photoshop.Defaults(), "Photoshop"));
            Assert.True(service.MonitorSave);
            device.Focus("Blender");
            Assert.False(service.MonitorSave);
            device.Focus("PHOTOSHOP");
            Assert.True(service.MonitorSave);
            service.Remove("Photoshop");
            Assert.False(service.MonitorSave);
        }
        finally { File.Delete(path); }
    }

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
                      (ButtonTarget.Right, false), (ButtonTarget.Left, false)], _sink.Events);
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

    private sealed class Device : IDeviceInput, IForegroundSource
    {
        public bool IsConnected { get; private set; } = true;
        public string CurrentApp { get; private set; } = "";
        public event EventHandler<string>? ForegroundAppChanged;
        public void Focus(string name)
        {
            CurrentApp = name;
            ForegroundAppChanged?.Invoke(this, name);
        }
        public void Keys(params int[] keys) => KeyboardUpdated?.Invoke(this, new(keys));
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

    [Theory]
    [InlineData(1, .5, false)]
    [InlineData(.5, 1, true)]
    [InlineData(1, .5, true)]
    public void PlaneAllowsDiagonalAndSuppressesOtherAxes(double tx, double tz, bool dominant)
    {
        _settings.Enabled = _settings.DominantPlane = true;
        _settings.Dominant = dominant;
        _settings.Axes[3].Output = Output.Horizontal;
        _mouse.Advance(_settings, new(tx, .75, tz, .5, 0, 0), 1);
        Assert.Equal(((int)(tx * 1000), (int)(tz * 1000), 0, 0),
            (_sink.X, _sink.Y, _sink.Vertical, _sink.Horizontal));
    }

    [Theory]
    [InlineData(false, 500)]
    [InlineData(true, 0)]
    public void OutsidePlaneUsesAxisPreference(bool dominant, int x)
    {
        _settings.Enabled = _settings.DominantPlane = true;
        _settings.Dominant = dominant;
        _mouse.Advance(_settings, new(.5, 1, 0, 0, 0, 0), 1);
        Assert.Equal((x, 12), (_sink.X, _sink.Vertical));
    }

    [Fact]
    public void DirectionChangeSuppressionAndResetReleaseKeys()
    {
        _settings.Enabled = _settings.DominantPlane = true;
        _settings.Axes[3] = new() { Output = Output.Press, Negative = "A", Positive = "B", DeadZone = 0 };
        void Sample(double rx, double tx = 0) =>
            _mouse.Advance(_settings, new(tx, 0, 0, rx, 0, 0), .01);
        Sample(.49);
        Assert.Empty(_sink.KeyEvents);
        Sample(.51);
        Sample(.40);
        Sample(.45);
        Assert.Single(_sink.KeyEvents);
        Sample(-.7);
        Sample(-.7, 1);
        Assert.Equal([(66, true), (66, false), (65, true), (65, false)], _sink.KeyEvents);
        Sample(.8);
        Sample(.3);
        Sample(.8);
        _mouse.Reset();
        Assert.Equal([(66, true), (66, false), (66, true), (66, false)], _sink.KeyEvents.GetRange(4, 4));
    }

    [Fact]
    public void AxisAndPhysicalButtonShareDrag()
    {
        _settings.Enabled = true;
        _settings.Axes[0] = new() { Output = Output.Press, Negative = "Mouse left", Invert = true };
        _mouse.Advance(_settings, Full, .01);
        Assert.Single(_sink.Events);
        _mouse.SetButtons(_settings, new([0]));
        _mouse.Advance(_settings, SensorState.Zero, .01);
        Assert.Single(_sink.Events);
        _mouse.SetButtons(_settings, KeyboardState.Empty);
        Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Left, false)], _sink.Events);
    }

    [Fact]
    public void PlaneAndPressSettingsSurviveReload()
    {
        _settings.DominantPlane = true;
        _settings.Axes[2] = new() { Output = Output.Press, Negative = "Space", Positive = "Mouse middle" };
        var copy = JsonSerializer.Deserialize<MouseOptions>(JsonSerializer.Serialize(_settings))!;
        Assert.True(copy.Valid && copy.DominantPlane);
        Assert.Equal(_settings.Axes[2], copy.Axes[2]);
    }

    [Theory]
    [InlineData(Curve.Linear)]
    [InlineData(Curve.Quadratic)]
    [InlineData(Curve.Cubic)]
    public void SteerThroughSmallCorrectionsWithoutRecentering(Curve curve)
    {
        _settings.Enabled = _settings.DominantPlane = _settings.Dominant = true;
        _settings.Axes[0].DeadZone = _settings.Axes[2].DeadZone = .15;
        _settings.Axes[0].Curve = _settings.Axes[2].Curve = curve;
        _mouse.Advance(_settings, new(.05, 0, .05, 0, 0, 0), 1);
        Assert.Equal((0, 0), (_sink.X, _sink.Y));
        _mouse.Advance(_settings, new(0, 0, .8, 0, 0, 0), 1);
        _mouse.Advance(_settings, new(.05, 1, .8, 0, 0, 0), 1);
        Assert.True(_sink.X > 0);
        int y = _sink.Y;
        _mouse.Advance(_settings, new(-.1, 1, .8, 0, 0, 0), 1);
        Assert.True(_sink.X < 0 && _sink.Y > y);
        Assert.Equal(0, _sink.Vertical);
        _mouse.Advance(_settings, new(0, 1, 0, 0, 0, 0), 1);
        Assert.Equal(12, _sink.Vertical);
    }

    [Fact]
    public void HoldChordAndPlaySequenceOnceWithoutReleasingSharedModifier()
    {
        _settings.Enabled = true;
        _settings.Axes[3] = new() { Output = Output.Press, Positive = "Ctrl+Shift" };
        _settings.Axes[4] = new() { Output = Output.Press, Positive = "ctrl+a, Ctrl+C" };
        _mouse.Advance(_settings, Full, .01);
        _mouse.Advance(_settings, Full, .01);
        Assert.Equal([(17, true), (16, true), (65, true), (65, false), (67, true), (67, false)], _sink.KeyEvents);
        _mouse.Reset();
        Assert.Equal([(16, false), (17, false)], _sink.KeyEvents.TakeLast(2));
        _mouse.Advance(_settings, Full, .01);
        Assert.Equal(14, _sink.KeyEvents.Count);
    }

    [Fact]
    public void LegacyBindingsAndMacroRoundTrip()
    {
        var axis = JsonSerializer.Deserialize<AxisOptions>("""{"Negative":-1,"Positive":32}""")!;
        Assert.Equal("Mouse left", axis.Negative);
        Assert.Equal("Space", axis.Positive);
        axis.Positive = "Ctrl+S, Enter";
        Assert.Equal(axis, JsonSerializer.Deserialize<AxisOptions>(JsonSerializer.Serialize(axis)));
    }

    [Theory]
    [InlineData("Ctrl+")]
    [InlineData("unknown")]
    [InlineData("A,,B")]
    [InlineData("Shift+Shift")]
    public void InvalidMacroCannotBlockDisableOrOverwriteSavedSettings(string invalid)
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var device = new Device();
        try
        {
            using var service = new DesktopMouse(device, _sink, path);
            service.Save(new() { Enabled = true });
            device.Hold();
            var draft = service.Edit();
            draft.Enabled = false;
            draft.Axes[2].Negative = invalid;
            Assert.Contains("Tz negative", service.SaveDraft(draft));
            Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Left, false)], _sink.Events);
            using var next = new DesktopMouse(new Device(), new Recorder(), path);
            Assert.False(next.Edit().Enabled);
            Assert.Empty(next.Edit().Axes[2].Negative);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void PairSuppressesIndividualClicksInEitherOrder(int first)
    {
        _settings.Enabled = true;
        _settings.Both = "Mouse middle";
        _mouse.SetButtons(_settings, new([first]));
        _mouse.Advance(_settings, SensorState.Zero, .04);
        Assert.Empty(_sink.Events);
        _mouse.SetButtons(_settings, new([0, 1]));
        _mouse.Advance(_settings, SensorState.Zero, .1);
        Assert.Equal([(ButtonTarget.Middle, true)], _sink.Events);
        _mouse.SetButtons(_settings, new([1 - first]));
        _mouse.Advance(_settings, SensorState.Zero, .1);
        _mouse.SetButtons(_settings, KeyboardState.Empty);
        Assert.Equal([(ButtonTarget.Middle, true), (ButtonTarget.Middle, false)], _sink.Events);
    }

    [Fact]
    public void PairOptionPreservesQuickTapAndExistingDrag()
    {
        _settings.Enabled = true;
        _settings.Both = "Mouse middle";
        _mouse.SetButtons(_settings, new([0]));
        _mouse.SetButtons(_settings, KeyboardState.Empty);
        Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Left, false)], _sink.Events);
        _sink.Events.Clear();
        _mouse.SetButtons(_settings, new([0]));
        _mouse.Advance(_settings, SensorState.Zero, .06);
        Assert.Equal([(ButtonTarget.Left, true)], _sink.Events);
        _mouse.SetButtons(_settings, new([0, 1]));
        _mouse.SetButtons(_settings, new([0]));
        _mouse.Reset();
        Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Right, true),
                      (ButtonTarget.Right, false), (ButtonTarget.Left, false)], _sink.Events);
    }

    [Fact]
    public void PairShortcutHoldsUntilResetAndPendingTapIsCancelled()
    {
        _settings.Enabled = true;
        _settings.Both = "Ctrl+S";
        _mouse.SetButtons(_settings, new([0]));
        _mouse.Reset();
        Assert.Empty(_sink.Events);
        _mouse.SetButtons(_settings, new([0, 1]));
        Assert.Equal([(17, true), (83, true)], _sink.KeyEvents);
        _mouse.Reset();
        Assert.Equal([(17, true), (83, true), (83, false), (17, false)], _sink.KeyEvents);
    }

    [Fact]
    public void PairMacroFiresOnceAndSettingsRoundTrip()
    {
        _settings.Enabled = true;
        _settings.Both = "A, B";
        var saved = JsonSerializer.Deserialize<MouseOptions>(JsonSerializer.Serialize(_settings))!;
        _mouse.SetButtons(saved, new([0, 1]));
        _mouse.SetButtons(saved, new([0, 1, 2]));
        _mouse.Advance(saved, Full, .1);
        Assert.Equal([(65, true), (65, false), (66, true), (66, false)], _sink.KeyEvents);
        Assert.Equal("None", JsonSerializer.Deserialize<MouseOptions>("{}")!.Both);
        saved.Both = "Ctrl+";
        Assert.False(saved.Valid);
    }

    [Fact]
    public void ForegroundChangesReleaseDragsAndRestoreSavedMappings()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var device = new Device();
        try
        {
            File.WriteAllText(path, """{"Enabled":true,"First":1}""");
            using (var service = new DesktopMouse(device, _sink, path))
            {
                var app = service.Edit("Blender");
                app.First = ButtonTarget.Middle;
                app.Axes[0].Sensitivity = 3;
                Assert.Null(service.SaveDraft(app, "Blender"));
                Assert.Equal(1, service.Edit().Axes[0].Sensitivity);
                device.Keys(0);
                device.Focus(@"C:\Apps\BLENDER.EXE");
                Assert.Equal([(ButtonTarget.Left, true), (ButtonTarget.Left, false)], _sink.Events);
                device.Keys();
                device.Keys(0);
                device.Focus("photoshop");
                Assert.Equal("General", service.ActiveName);
                Assert.Equal([(ButtonTarget.Middle, true), (ButtonTarget.Middle, false)], _sink.Events.TakeLast(2));
            }
            device.Focus("blender");
            using var next = new DesktopMouse(device, _sink, path);
            Assert.Equal("blender", next.ActiveName);
            Assert.Equal(3, next.Edit("BLENDER").Axes[0].Sensitivity);
            next.Remove("Blender");
            Assert.Equal("General", next.ActiveName);
            Assert.Equal(ButtonTarget.Left, next.Edit("Blender").First);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SystemButtonsOverrideClicksAndWorkWhileMouseIsDisabled()
    {
        _settings.SystemBindings.Desktop = Trigger.First;
        _settings.SystemBindings.Axis = Trigger.Second;
        _mouse.SetButtons(_settings, new([0]));
        Assert.True(_settings.Enabled);
        _mouse.SetButtons(_settings, new([0, 1]));
        _mouse.Advance(_settings, SensorState.Zero, .2);
        Assert.True(_settings.Enabled && _settings.Dominant);
        _mouse.SetButtons(_settings, KeyboardState.Empty);
        _mouse.SetButtons(_settings, new([0]));
        Assert.False(_settings.Enabled);
        Assert.Empty(_sink.Events);
    }

    [Fact]
    public void SystemAxisLatchesUntilReleaseAndSuppressesNormalOutput()
    {
        _settings.SystemBindings.Desktop = Trigger.TxPlus;
        _settings.SystemBindings.Plane = Trigger.RzMinus;
        for (int i = 0; i < 10; i++)
            _mouse.Advance(_settings, new(.7, 0, 0, 0, 0, -.8), .01);
        Assert.True(_settings.Enabled && _settings.DominantPlane);
        Assert.Equal(0, _sink.X);
        _mouse.Advance(_settings, new(-.8, 0, 0, 0, 0, 0), .01);
        Assert.Equal(-8, _sink.X);
        _mouse.Advance(_settings, Full, .01);
        Assert.False(_settings.Enabled);
    }

    [Fact]
    public void CombinedRadialHasPriorityAndTriggersOnce()
    {
        int count = 0;
        _mouse.RadialRequested += () => count++;
        _settings.Enabled = true;
        _settings.SystemBindings.Radial = Trigger.Both;
        _settings.SystemBindings.Plane = Trigger.First;
        _settings.Both = "Mouse middle";
        _mouse.SetButtons(_settings, new([0]));
        _mouse.SetButtons(_settings, new([0, 1]));
        _mouse.Advance(_settings, SensorState.Zero, .1);
        _mouse.SetButtons(_settings, new([1]));
        _mouse.SetButtons(_settings, KeyboardState.Empty);
        Assert.Equal(1, count);
        Assert.False(_settings.DominantPlane);
        Assert.Empty(_sink.Events);
        _mouse.SetButtons(_settings, new([0]));
        _mouse.SetButtons(_settings, KeyboardState.Empty);
        Assert.True(_settings.DominantPlane);
        _settings.SystemBindings.Axis = Trigger.First;
        Assert.False(_settings.Valid);
    }

    [Theory]
    [InlineData(@"C:\AHK\Radial.ahk - AutoHotkey v1.1.37.02", true)]
    [InlineData(@"C:\GoldenRatio.ahk - AutoHotkey v1.1.33", true)]
    [InlineData(@"C:\OtherRadial.ahk - AutoHotkey v1.1.33", false)]
    public void RadialScriptDetection(string title, bool matches) =>
        Assert.Equal(matches, RadialMenu.Matches(title));

    [Fact]
    public void RuntimeTogglesStayInTheirOwnProfileAndDoNotChangeSavedDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        var device = new Device();
        try
        {
            using (var service = new DesktopMouse(device, _sink, path))
            {
                var app = service.Edit();
                app.SystemBindings.Desktop = Trigger.First;
                Assert.Null(service.SaveDraft(app, "InDesign"));
                device.Focus("InDesign.exe");
                device.Keys(0);
                device.Keys();
                Assert.True(service.Edit("InDesign").Enabled);
                device.Focus("Photoshop");
                Assert.False(service.Edit().Enabled);
                service.Save(new() { Dominant = true });
                device.Focus("INDESIGN");
                Assert.True(service.Edit("InDesign").Enabled);
                Assert.False(service.Edit("InDesign").Dominant);
            }
            using var next = new DesktopMouse(device, _sink, path);
            Assert.False(next.Edit("InDesign").Enabled);
            Assert.Equal(Trigger.First, next.Edit("InDesign").SystemBindings.Desktop);
            Assert.True(next.Edit().Dominant);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SystemToggleReleasesHeldShortcutAndDoesNotRepeat()
    {
        _settings.Enabled = true;
        _settings.SystemBindings.Desktop = Trigger.Second;
        _settings.Axes[3] = new() { Output = Output.Press, Positive = "Ctrl+S" };
        _mouse.Advance(_settings, Full, .01);
        _mouse.SetButtons(_settings, new([1]));
        _mouse.Advance(_settings, Full, .01);
        Assert.False(_settings.Enabled);
        Assert.Equal([(17, true), (83, true), (83, false), (17, false)], _sink.KeyEvents);
        Assert.Empty(_sink.Events);
    }
}

public class AssignmentTests
{
    [Fact]
    public void RowsExposeSystemActionsAndReplaceLegacyAssignments()
    {
        var settings = new MouseOptions();
        settings.SystemBindings.Desktop = Trigger.First;
        foreach (var button in new[] { Trigger.First, Trigger.Second, Trigger.Both })
        {
            var row = new AssignmentRow(settings, button, "");
            if (button == Trigger.First) Assert.Equal("Toggle desktop mouse", row.Choices[row.Selected]);
            row.Selected = Array.IndexOf(row.Choices, "Toggle dominant plane");
            Assert.Equal(SystemCommand.Plane, settings.SystemBindings.Get(button));
        }
        Assert.Equal(Trigger.None, settings.SystemBindings.Desktop);
        Assert.True(settings.Valid);
        for (int i = 0; i < 6; i++)
        {
            var row = new AssignmentRow(settings, i, "");
            row.Selected = Array.IndexOf(row.Choices, "Toggle dominant axis (−)");
            row.Other = Array.IndexOf(row.OtherChoices, "Open Radial menu");
            var minus = (Trigger)((int)Trigger.TxMinus + 2 * i);
            Assert.Equal(SystemCommand.Axis, settings.SystemBindings.Get(minus));
            Assert.Equal(SystemCommand.Radial, settings.SystemBindings.Get(minus + 1));
            row.Selected = 0;
            Assert.False(row.HasOther);
        }
    }

    [Fact]
    public void NativeBlenderProfilePersistsWithDesktopOff()
    {
        using var dir = new TemporaryDirectoryForProfile();
        var profiles = new ApplicationProfiles(dir.File);
        var settings = new MouseOptions();
        settings.Blender.Enabled = true;
        settings.Blender.Rotation = 8;
        settings.SystemBindings.Set(Trigger.Second, SystemCommand.Axis);
        profiles.Store("Blender", settings);
        settings.Blender.Rotation = 1;
        Assert.Equal(8, profiles.Runtime("Blender").Blender.Rotation);
        var reload = new ApplicationProfiles(dir.File);
        reload.Load();
        var active = reload.Runtime("blender");
        Assert.True(active.Blender.Enabled);
        Assert.False(active.Enabled);
        Assert.Equal(8, active.Blender.Rotation);
        Assert.Equal(SystemCommand.Axis, active.SystemBindings.Get(Trigger.Second));
        Assert.False(reload.Runtime("").Blender.Enabled);
    }

    private sealed class TemporaryDirectoryForProfile : IDisposable
    {
        private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory();
        public string File => Path.Combine(_root.FullName, "mouse.json");
        public void Dispose() => _root.Delete(true);
    }
}
