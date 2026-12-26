using OpenNDOF.Core.Input;
using System.Diagnostics;
using System.IO;
using System.Text.Json;

namespace OpenNDOF.App.Desktop;

public sealed class DesktopMouse : IDisposable
{
    private readonly string _fileName;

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
        _fileName = fileName;
        _processor = new(output);
        _device = device;
        _timer = new Timer(Tick);
        device.ConnectionChanged += Connection;
        try
        {
            if (File.Exists(_fileName) &&
                JsonSerializer.Deserialize<MouseOptions>(File.ReadAllText(_fileName)) is { Valid: true } saved)
                Apply(saved);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            Trace.TraceWarning(ex.Message);
        }
    }

    public MouseOptions Edit() => _options.Snapshot();

    public string? SaveDraft(MouseOptions draft)
    {
        if (PressBinding.Parse(draft.Both) == null)
        {
            if (!draft.Enabled && _options.Enabled) Save(_options with { Enabled = false });
            return "Check Both buttons. Try Mouse middle or Ctrl+S.";
        }
        string[] names = ["Tx", "Ty", "Tz", "Rx", "Ry", "Rz"];
        for (int i = 0; i < draft.Axes.Length; i++)
        {
            var axis = draft.Axes[i];
            string? invalid = PressBinding.Parse(axis.Negative) == null ? "negative" :
                              PressBinding.Parse(axis.Positive) == null ? "positive" : null;
            if (invalid == null) continue;
            // Keep the last valid mappings, but always honor a request to stop.
            if (!draft.Enabled && _options.Enabled) Save(_options with { Enabled = false });
            return $"Check {names[i]} {invalid}. Use Ctrl+S or Ctrl+A, Ctrl+C.";
        }
        Save(draft);
        return null;
    }

    public void Save(MouseOptions options)
    {
        if (!options.Valid) throw new ArgumentException("Invalid mouse settings.");
        Apply(options.Snapshot());
        Directory.CreateDirectory(Path.GetDirectoryName(_fileName)!);
        File.WriteAllText(_fileName + ".tmp", JsonSerializer.Serialize(_options));
        File.Move(_fileName + ".tmp", _fileName, true);
    }

    private void Apply(MouseOptions options)
    {
        lock (_gate)
        {
            if (_options.Enabled != options.Enabled)
            {
                if (options.Enabled)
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
        bool active = _options.Enabled && _device.IsConnected;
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
            if (!_disposed && _options.Enabled && _device.IsConnected)
                _sensor = sample;
        }
    }

    private void Buttons(object? sender, KeyboardState keys)
    {
        lock (_gate)
        {
            if (!_disposed && _options.Enabled && _device.IsConnected)
                _processor.SetButtons(_options, keys);
        }
    }

    private void Tick(object? state)
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (!_options.Enabled || !_device.IsConnected)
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
            _device.UnscaledSensorUpdated -= Sensor;
            _device.KeyboardUpdated -= Buttons;
            _device.ConnectionChanged -= Connection;
            _processor.Reset();
        }
    }
}
