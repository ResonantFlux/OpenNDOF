using OpenNDOF.Core.Input;

namespace OpenNDOF.App.Desktop;

// Wait briefly for the other switch only when a combined action is configured.
internal sealed class ButtonPair
{
    private enum Phase { Idle, Waiting, Individual, Combined, Releasing }
    private Phase _phase;
    private double _elapsed;
    private int _mask;
    private PressBinding _binding = PressBinding.Empty;

    public int IndividualMask => _phase == Phase.Individual ? _mask : 0;
    public PressBinding? Combined => _phase == Phase.Combined ? _binding : null;

    public void Reset()
    {
        _phase = Phase.Idle;
        _mask = 0;
        _elapsed = 0;
    }

    public void Advance(double seconds)
    {
        if (_phase == Phase.Waiting && (_elapsed += seconds) >= .060)
            _phase = Phase.Individual;
    }

    public void Update(string text, KeyboardState keys, Action flushTap, bool systemPair = false)
    {
        if (_binding.Text != text) _binding = PressBinding.Parse(text) ?? PressBinding.Empty;
        int next = (keys.IsPressed(0) ? 1 : 0) | (keys.IsPressed(1) ? 2 : 0);
        if (_mask == next) return;

        if (_phase == Phase.Waiting && next != 3)
        {
            // A short tap ended before the deadline. Deliver its down before the up.
            _phase = Phase.Individual;
            flushTap();
            _phase = Phase.Idle;
        }
        _mask = next;
        if (next == 0) Reset();
        else if (!systemPair && _binding.Steps.Length == 0) _phase = Phase.Individual;
        else if (_phase is Phase.Combined or Phase.Releasing)
            _phase = Phase.Releasing; // Suppress trailing clicks until both switches are up.
        else if (_phase != Phase.Individual)
        {
            _elapsed = 0;
            _phase = next == 3 ? Phase.Combined : Phase.Waiting;
        }
    }
}
