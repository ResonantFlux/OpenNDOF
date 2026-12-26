namespace OpenNDOF.Core.Input;

public interface IDeviceInput
{
    bool IsConnected { get; }
    event EventHandler<SensorState>? UnscaledSensorUpdated;
    event EventHandler<KeyboardState>? KeyboardUpdated;
    event EventHandler? ConnectionChanged;
}

public interface IForegroundSource
{
    string CurrentApp { get; }
    event EventHandler<string>? ForegroundAppChanged;
}
