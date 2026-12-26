using OpenNDOF.Core.Input;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace OpenNDOF.App.Desktop;

public sealed class DesktopMouse : IDisposable
{
    private readonly ApplicationProfiles _profiles;
    private readonly IForegroundSource? _foreground;
    private string _process = "";
    private string _active = "";
    public string LastExternal { get; private set; } = "";
    public string ActiveName => _active.Length == 0 ? "General" : _active;
    public string LastProfile
    {
        get
        {
            lock (_gate)
            {
                string key = _profiles.Resolve(LastExternal);
                var settings = _profiles.Runtime(key);
                string name = key == "" ? "General" : key;
                return $"{name} · Desktop mouse {(settings.Enabled ? "on" : "off")}";
            }
        }
    }
    internal bool MonitorSave { get { lock (_gate) return !_disposed && Photoshop.Matches(_active) && _options.BlinkOnSave; } }
    public string ActionStatus { get; private set; } = "";
    public event Action? Changed;
    public event Action<string, MouseOptions>? Toggled;
    public string[] Applications { get { lock (_gate) return _profiles.Names; } }
    public bool HasProfile(string name) { lock (_gate) return _profiles.Contains(name); }


    private readonly IDeviceInput _device;
    private readonly MouseProcessor _processor;
    private readonly Lock _gate = new();
    private readonly Timer _timer;
    private MouseOptions _options = new();
    private SensorState _sensor = SensorState.Zero;
    private long _last;
    private bool _disposed;

    public DesktopMouse(IDeviceInput device) : this(device, new WindowsMouse(), Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenNDOF", "mouse.json")) { }

    internal DesktopMouse(IDeviceInput device, IMouseOutput output, string fileName)
    {
        _profiles = new(fileName);
        _foreground = device as IForegroundSource;
        _processor = new(output);
        _device = device;
        _timer = new Timer(Tick);
        device.ConnectionChanged += Connection;
        try { _profiles.Load(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning(ex.Message);
        }
        _processor.Toggled += () =>
        {
            Toggled?.Invoke(_active, _options.Snapshot());
            Changed?.Invoke();
        };
        _processor.RadialRequested += () =>
        {
            ActionStatus = RadialMenu.Open();
            Changed?.Invoke();
        };
        lock (_gate)
        {
            if (_foreground != null) _foreground.ForegroundAppChanged += ForegroundChanged;
            Select(ApplicationProfiles.Normalize(_foreground?.CurrentApp ?? ""));
        }
    }

    private void ForegroundChanged(object? sender, string process)
    {
        lock (_gate) { if (!_disposed) Select(ApplicationProfiles.Normalize(process)); }
    }

    private void Select(string process)
    {
        _process = process;
        if (_process.Length > 0 && !_process.Equals("OpenNDOF.App", StringComparison.OrdinalIgnoreCase))
            LastExternal = _process;
        _active = _profiles.Resolve(_process);
        var next = _profiles.Runtime(_active);
        if (!ReferenceEquals(next, _options)) Apply(next);
        Changed?.Invoke();
    }

    public MouseOptions Edit(string name = "")
    {
        lock (_gate) return _profiles.Runtime(_profiles.Resolve(name)).Snapshot();
    }

    public void Remove(string name) => Store(name, null);

    public string? SaveDraft(MouseOptions draft, string name = "")
    {
        string Reject(string reason)
        {
            // Invalid edits must never prevent stopping an already active mapping.
            if (!draft.Enabled && HasProfile(name) && Edit(name).Enabled)
                Store(name, Edit(name) with { Enabled = false });
            return reason;
        }
        if (!draft.SystemBindings.Valid) return Reject("Choose a different input for each system action.");
        if (PressBinding.Parse(draft.Both) == null)
            return Reject("Check Both buttons. Try Mouse middle or Ctrl+S.");
        string[] names = ["Tx", "Ty", "Tz", "Rx", "Ry", "Rz"];
        for (int i = 0; i < draft.Axes.Length; i++)
        {
            var axis = draft.Axes[i];
            string? invalid = PressBinding.Parse(axis.Negative) == null ? "negative" :
                              PressBinding.Parse(axis.Positive) == null ? "positive" : null;
            if (invalid == null) continue;
            return Reject($"Check {names[i]} {invalid}. Use Ctrl+S or Ctrl+A, Ctrl+C.");
        }
        Store(name, draft);
        return null;
    }

    public void Save(MouseOptions options) => Store("", options);

    private void Store(string name, MouseOptions? options)
    {
        lock (_gate)
        {
            try { _profiles.Store(name, options); }
            finally { Select(_process); }
        }
    }

    private void Apply(MouseOptions options)
    {
        lock (_gate)
        {
            if (_options.Listening != options.Listening)
            {
                if (options.Listening)
                {
                    _device.UnscaledSensorUpdated += Sensor;
                    _device.KeyboardUpdated += Buttons;
                }
                else
                {
                    _device.UnscaledSensorUpdated -= Sensor;
                    _device.KeyboardUpdated -= Buttons;
                }
            }
            _options = options;
            Restart();
        }
    }

    private void Connection(object? sender, EventArgs e)
    {
        lock (_gate) { if (!_disposed) Restart(); }
    }

    private void Restart()
    {
        _processor.Reset();
        _sensor = SensorState.Zero;
        _last = Stopwatch.GetTimestamp();
        bool active = _options.Listening && _device.IsConnected;
        if (active) _timer.Change(8, 8);
        else ScheduleReleaseRetry();
    }

    // SendInput may fail while the secure desktop is active.
    private void ScheduleReleaseRetry() =>
        _timer.Change(_processor.HasHeldButtons ? 100 : Timeout.Infinite, Timeout.Infinite);

    private void Sensor(object? sender, SensorState sample)
    {
        lock (_gate)
        {
            if (!_disposed && _options.Listening && _device.IsConnected)
                _sensor = sample;
        }
    }

    private void Buttons(object? sender, KeyboardState keys)
    {
        lock (_gate)
        {
            if (!_disposed && _options.Listening && _device.IsConnected)
                _processor.SetButtons(_options, keys);
        }
    }

    private void Tick(object? state)
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (!_options.Listening || !_device.IsConnected)
            {
                _processor.Reset();
                ScheduleReleaseRetry();
                return;
            }
            long now = Stopwatch.GetTimestamp();
            double elapsed = Stopwatch.GetElapsedTime(_last, now).TotalSeconds;
            _last = now;
            // Bound catch-up after sleep or debugger pauses.
            _processor.Advance(_options, _sensor, Math.Min(elapsed, .1));
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _timer.Dispose();
            if (_foreground != null) _foreground.ForegroundAppChanged -= ForegroundChanged;
            _device.UnscaledSensorUpdated -= Sensor;
            _device.KeyboardUpdated -= Buttons;
            _device.ConnectionChanged -= Connection;
            _processor.Reset();
        }
    }
}
