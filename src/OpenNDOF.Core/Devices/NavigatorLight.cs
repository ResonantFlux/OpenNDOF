using OpenNDOF.HID;

namespace OpenNDOF.Core.Devices;

/// <summary>Binary LED control for one connected SpaceNavigator for Notebooks.</summary>
public sealed class NavigatorLight : IDisposable
{
    private readonly IHidDevice _device;
    private readonly Lock _gate = new();
    private LightMode _mode;
    private LightMode _effect;
    private int _last = -1;
    private bool _raw;
    private bool _closed;
    private long _start;
    private readonly TimeProvider _clock;

    public NavigatorLight(IHidDevice device, TimeProvider? clock = null)
    {
        _device = device;
        _clock = clock ?? TimeProvider.System;
    }

    public bool Supported => _device is { VendorId: 0x046D, ProductId: 0xC628, OutputReportLength: >= 2 and <= 64 };
    public bool AlertActive { get; private set; }
    public bool Failed { get; private set; }
    public bool Running => _effect is LightMode.Slow or LightMode.Fast;

    public void SetMode(LightMode mode)
    {
        lock (_gate)
        {
            if (_closed || !Supported) return;
            _mode = mode;
            Start(mode, false);
        }
    }

    public void Alert(LightMode speed)
    {
        lock (_gate)
        {
            if (_closed || !Supported || AlertActive) return;
            if (speed is not (LightMode.Slow or LightMode.Fast)) throw new ArgumentOutOfRangeException(nameof(speed));
            Start(speed, true);
        }
    }

    private void Start(LightMode mode, bool alert)
    {
        AlertActive = alert;
        _effect = mode;
        _start = _clock.GetTimestamp();
        Write(mode == LightMode.Off ? 0 : 1, true);
    }

    public void Tick()
    {
        lock (_gate)
        {
            if (_closed || !Running) return;
            double seconds = _clock.GetElapsedTime(_start).TotalSeconds;
            if (AlertActive && seconds >= 6)
            {
                Start(_mode, false);
                return;
            }
            int edgesPerSecond = _effect == LightMode.Slow ? 2 : 4;
            Write((long)(seconds * edgesPerSecond) % 2 == 0 ? 1 : 0, false);
        }
    }

    private void Write(int value, bool force)
    {
        if (!force && value == _last) return;
        // Report 4 follows FreeSpacenav’s set_led_hid. The C628 uses code 1 here.
        var report = new byte[_device.OutputReportLength];
        report[0] = 4;
        report[1] = (byte)value;
        bool accepted = !_raw && _device.WriteOutputReport(report);
        if (!accepted)
        {
            accepted = _device.WriteRawReport(report);
            _raw = accepted;
        }
        Failed = !accepted;
        if (Failed)
        {
            _effect = LightMode.Off;
            AlertActive = false;
            return;
        }
        _last = value;
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed) return;
            if (_last > 0) Write(0, true);
            _closed = true;
            AlertActive = false;
            _effect = LightMode.Off;
        }
    }
}
