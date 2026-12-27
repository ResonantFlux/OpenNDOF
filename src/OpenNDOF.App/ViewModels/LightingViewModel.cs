using OpenNDOF.App.Desktop;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpenNDOF.Core.Devices;
using System.IO;

namespace OpenNDOF.App.ViewModels;

public sealed partial class LightingViewModel : ObservableObject, IDisposable
{
    private const string SignalName = @"Local\OpenNDOF.C628.Alert";
    private readonly SpaceDevice _device;
    private readonly Lock _gate = new();
    private readonly Timer _timer;
    private EventWaitHandle? _signal;
    private bool _disposed;
    private readonly DesktopMouse _mouse;
    private bool _saving;

    private static readonly string SettingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OpenNDOF", "lighting.json");
    private LightingSettings _saved = LightingSettings.Load(SettingsPath);

    [ObservableProperty] private string _status = "";
    [ObservableProperty] private bool _armed;
    [ObservableProperty] private LightMode _mode;
    [ObservableProperty] private bool _alerts;
    [ObservableProperty] private LightMode _alertMode;

    public LightingViewModel(SpaceDevice device, DesktopMouse mouse)
    {
        _device = device;
        _mouse = mouse;
        Mode = _saved.Mode;
        Alerts = _saved.Alerts;
        AlertMode = _saved.AlertMode;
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
        if (_device.Light?.AlertActive == true)
        {
            Status = "Wait for the current effect to finish before testing.";
            return;
        }
        if (!SendAlert()) Status = "Could not signal the local alert listener.";
    }

    [RelayCommand]
    private async Task SaveLighting()
    {
        var settings = new LightingSettings(Mode, Alerts, AlertMode);
        await Task.Run(() =>
        {
            lock (_gate)
            {
                if (_disposed) return;
                try { settings.Save(SettingsPath); }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    Status = "Could not save lighting.json. Previous settings remain active.";
                    return;
                }
                _saved = settings;
                Apply();
            }
        });
    }

    private void Disarm()
    {
        _signal?.Dispose();
        _signal = null;
        Armed = false;
    }

    private void Connection(object? sender, EventArgs args)
    {
        lock (_gate)
        {
            if (!_disposed) Apply();
        }
    }

    private void Apply()
    {
        Disarm();
        _timer.Change(Timeout.Infinite, Timeout.Infinite);
        if (_device.Light is not { Supported: true } light)
        {
            Status = "Settings apply when a SpaceNavigator for Notebooks connects.";
            return;
        }
        _saving = false;
        light.SetMode(_saved.Mode);
        if (_saved.Alerts)
        {
            try
            {
                _signal = new EventWaitHandle(false, EventResetMode.AutoReset, SignalName);
                Armed = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or WaitHandleCannotBeOpenedException)
            {
                Status = "Could not open the local alert signal.";
                RefreshTimer();
                return;
            }
        }
        UpdateStatus(light);
        RefreshTimer();
    }

    private void UpdateStatus(NavigatorLight light)
    {
        Status = light.Failed ? "LED write failed. Save again or reconnect." :
            light.AlertActive ? "Alert active for six seconds." :
            Armed ? "Lighting applied. Listening for local alerts." : "Lighting applied.";
    }

    private void RefreshTimer()
    {
        bool running = _device.Light?.Running == true;
        int period = running ? 50 : 200;
        _timer.Change(period, period);
    }

    private void Tick(object? state)
    {
        bool saving = _mouse.MonitorSave && Photoshop.Saving();
        lock (_gate)
        {
            if (_disposed || _device.Light is not { Supported: true } light) return;
            bool running = light.Running;
            bool alert = _signal?.WaitOne(0) == true;
            bool wasAlert = light.AlertActive;
            // Give an existing local alert time to finish, then restore the current mode.
            if (!wasAlert && saving != _saving)
            {
                _saving = saving;
                light.SetMode(saving ? LightMode.Fast : _saved.Mode);
            }
            if (alert && !wasAlert) light.Alert(_saved.AlertMode);
            else light.Tick();
            if (wasAlert != light.AlertActive || light.Failed) UpdateStatus(light);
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
