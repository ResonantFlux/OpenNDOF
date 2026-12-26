using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenNDOF.Core.Devices;
using System.IO;

namespace OpenNDOF.App.ViewModels;

public sealed partial class LightDiagnostics : ObservableObject, IDisposable
{
    private const string SignalName = @"Local\OpenNDOF.C628.Alert";
    private readonly SpaceDevice _device;
    private readonly Lock _gate = new();
    private readonly Timer _timer;
    private EventWaitHandle? _signal;
    private bool _disposed;

    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _available;
    [ObservableProperty] private int _level = 1;

    public LightDiagnostics(SpaceDevice device)
    {
        _device = device;
        _timer = new Timer(Tick);
        device.ConnectionChanged += Connection;
        Connection(this, EventArgs.Empty);
    }

    // Only a signal crosses the process boundary. No email data, commands or HID bytes.
    public static bool SendAlert()
    {
        try
        {
            using var signal = EventWaitHandle.OpenExisting(SignalName);
            return signal.Set();
        }
        catch (Exception ex) when (ex is WaitHandleCannotBeOpenedException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    [RelayCommand]
    private void TestAlert()
    {
        if (!Armed)
        {
            Status = "Enable local alert signals first.";
            return;
        }
        if (_device.Light?.Running == true)
        {
            Status = "Wait for the current effect to finish before testing.";
            return;
        }
        if (!SendAlert()) Status = "Could not signal the local alert listener.";
    }

    public bool Armed
    {
        get => _signal != null;
        set
        {
            lock (_gate)
            {
                if (_disposed || Armed == value) return;
                if (value && Available)
                {
                    try { _signal = new EventWaitHandle(false, EventResetMode.AutoReset, SignalName); }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
                    {
                        Status = "Could not open the local alert signal.";
                    }
                }
                else Disarm();
                RefreshTimer();
                OnPropertyChanged();
            }
        }
    }

    private void Disarm()
    {
        _signal?.Dispose();
        _signal = null;
        OnPropertyChanged(nameof(Armed));
    }

    private void Connection(object? sender, EventArgs args)
    {
        lock (_gate)
        {
            if (_disposed) return;
            Disarm();
            _timer.Change(Timeout.Infinite, Timeout.Infinite);
            var light = _device.Light;
            Available = light is { Supported: true };
            Status = light == null ? "Connect the SpaceNavigator on the dashboard." :
                light.Info + " · " + (Available ? light.Status : "Unsupported model or output length. No writes.");
        }
    }

    [RelayCommand]
    private async Task Run(LightTest test)
    {
        var light = _device.Light;
        if (light is not { Supported: true }) return;
        int level = Math.Clamp(Level, 1, 15) | 1;
        await Task.Run(() =>
        {
            lock (_gate)
            {
                if (_disposed || light != _device.Light) return;
                if (test == LightTest.Off) Disarm();
                light.Start(test, level);
                Status = $"{light.Info} · {light.Status}";
                RefreshTimer();
            }
        });
    }

    private void RefreshTimer()
    {
        bool running = _device.Light?.Running == true;
        int period = running ? 50 : Armed ? 200 : Timeout.Infinite;
        _timer.Change(period, period);
    }

    private void Tick(object? state)
    {
        lock (_gate)
        {
            if (_disposed || _device.Light is not { Supported: true } light) return;
            bool running = light.Running;
            bool alert = _signal?.WaitOne(0) == true;
            if (alert && !running) light.Start(LightTest.Slow);
            else light.Tick();
            if (alert || running || light.Running) Status = $"{light.Info} · {light.Status}";
            if (running != light.Running) RefreshTimer();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _device.ConnectionChanged -= Connection;
            _timer.Dispose();
            Disarm();
        }
    }
}
