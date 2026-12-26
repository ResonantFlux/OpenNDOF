using OpenNDOF.HID;

namespace OpenNDOF.Core.Devices;

public enum LightTest { Off, On, Level, Slow, Fast, Pulse }

/// <summary>One opt-in diagnostic session bound to a single connected C628.</summary>
public sealed class NavigatorLight : IDisposable
{
    // The C628 test unit illuminated at 04 01. Reserve higher codes for explicit probes.
    private const int Lit = 1;
    private readonly IHidDevice _device;
    private readonly Lock _gate = new();
    private LightTest _effect;
    private int _steady;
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
    public string Info => $"{_device.VendorId:X4}:{_device.ProductId:X4} · HID output {_device.OutputReportLength} bytes · caps B{_device.OutputButtonCaps} V{_device.OutputValueCaps}";
    public string Status { get; private set; } = "No LED commands sent.";
    public bool Running => _effect is LightTest.Slow or LightTest.Fast or LightTest.Pulse;

    public void Start(LightTest test, int level = Lit)
    {
        lock (_gate)
        {
            if (_closed || !Supported) return;
            if (level is < 1 or > 15 || level % 2 == 0) throw new ArgumentOutOfRangeException(nameof(level));
            _effect = test;
            _start = _clock.GetTimestamp();
            if (!Running)
                _steady = test switch { LightTest.On => Lit, LightTest.Level => level, _ => 0 };
            Write(test == LightTest.Pulse ? 15 : Running ? Lit : _steady, true);
        }
    }

    public void Tick()
    {
        lock (_gate)
        {
            if (_closed || !Running) return;
            double seconds = _clock.GetElapsedTime(_start).TotalSeconds;
            if (seconds >= 6)
            {
                _effect = _steady == 0 ? LightTest.Off : LightTest.Level;
                Write(_steady, true);
                return;
            }

            // Odd values keep bit zero set if the device exposes a binary LED.
            int value = _effect switch
            {
                LightTest.Slow => (int)(seconds * 2) % 2 == 0 ? Lit : 0,
                LightTest.Fast => (int)(seconds * 4) % 2 == 0 ? Lit : 0,
                _ => 1 + 2 * (int)Math.Round(3.5 * (1 + Math.Cos(Math.PI * seconds)))
            };
            Write(value, false);
        }
    }

    private void Write(int value, bool force)
    {
        if (!force && value == _last) return;
        // Report 4 follows FreeSpacenav’s set_led_hid. The C628 uses code 1 here.
        // Intermediate codes are probes, not verified brightness percentages.
        var report = new byte[_device.OutputReportLength];
        report[0] = 4;
        report[1] = (byte)value;
        bool accepted = !_raw && _device.WriteOutputReport(report);
        if (!accepted)
        {
            accepted = _device.WriteRawReport(report);
            _raw = accepted;
        }
        if (!accepted)
        {
            _effect = LightTest.Off;
            _steady = 0;
            Status = $"Write failed at 04 {value:X2}. Test stopped. Try Off or reconnect.";
            return;
        }
        _last = value;
        Status = $"{_effect} · {(_raw ? "WriteFile" : "SetOutputReport")} accepted 04 {value:X2}";
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_closed) return;
            if (_last > 0) Write(0, true);
            _closed = true;
            _effect = LightTest.Off;
        }
    }
}
