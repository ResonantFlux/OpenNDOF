namespace OpenNDOF.Core.Input;

public interface IDeviceInput
{
    bool IsConnected { get; }
    event EventHandler<SensorState>? UnscaledSensorUpdated;
    event EventHandler<KeyboardState>? KeyboardUpdated;
    event EventHandler? ConnectionChanged;
}
