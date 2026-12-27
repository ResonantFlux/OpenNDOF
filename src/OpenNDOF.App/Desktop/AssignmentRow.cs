using System.ComponentModel;

namespace OpenNDOF.App.Desktop;

// One assignment editor for every physical control. Axis directions are independent
// when a system command occupies only one side of the axis.
public sealed class AssignmentRow : INotifyPropertyChanged
{
    private static readonly string[] Commands =
        ["", "Toggle desktop mouse", "Toggle dominant plane", "Toggle dominant axis", "Open Radial menu"];
    private static readonly string[] AxisOutputs = ["Disabled", "Mouse X", "Mouse Y", "Vertical scroll", "Horizontal scroll", "Press", "Zoom (Ctrl +/−)", "Brush size ([ / ])", "Photoshop pan X", "Photoshop pan Y", "Photoshop scrub zoom", "Zoom (Ctrl + wheel)"];
    private static readonly string[] Clicks = ["Disabled", "Mouse left", "Mouse right", "Mouse middle"];
    private readonly MouseOptions _options;
    private readonly Trigger _input;
    private readonly string[] _regular;
    private Trigger Minus => _input;
    private Trigger Plus => (Trigger)((int)_input + 1);
    private SystemActions Actions => _options.SystemBindings;

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Label { get; }
    public string Tint { get; }
    public AxisOptions? Axis { get; }
    public string[] Choices { get; }
    public string[] OtherChoices { get; }

    public AssignmentRow(MouseOptions options, Trigger input, string label)
    {
        _options = options;
        _input = input;
        Label = label;
        Tint = "Transparent";
        _regular = input == Trigger.Both ? [.. Clicks, "Press"] : Clicks;
        Choices = [.. _regular, .. Commands.Skip(1)];
        OtherChoices = [];
    }

    public AssignmentRow(MouseOptions options, int index, string label)
    {
        _options = options;
        Axis = options.Axes[index];
        _input = (Trigger)((int)Trigger.TxMinus + 2 * index);
        Label = label;
        Tint = index is 0 or 2 ? "#1AFFFFFF" : "Transparent";
        _regular = AxisOutputs;
        Choices = [.. AxisOutputs, .. Commands.Skip(1).Select(c => c + " (+)"),
                   .. Commands.Skip(1).Select(c => c + " (−)")];
        OtherChoices = [.. AxisOutputs, .. Commands.Skip(1)];
    }

    private int Regular
    {
        get
        {
            if (Axis != null) return (int)Axis.Output;
            if (_input != Trigger.Both) return (int)(_input == Trigger.First ? _options.First : _options.Second);
            if (string.IsNullOrWhiteSpace(_options.Both) || _options.Both.Equals("None", StringComparison.OrdinalIgnoreCase)) return 0;
            int index = Array.FindIndex(Clicks, c => c.Equals(_options.Both, StringComparison.OrdinalIgnoreCase));
            return index < 0 ? 4 : index;
        }
        set
        {
            if (Axis != null) Axis.Output = (Output)value;
            else if (_input == Trigger.First) _options.First = (ButtonTarget)value;
            else if (_input == Trigger.Second) _options.Second = (ButtonTarget)value;
            else if (value < 4) _options.Both = value == 0 ? "None" : Clicks[value];
            else if (Regular != 4) _options.Both = "";
        }
    }

    private bool _editingPair;
    private bool _negativeFirst;
    private bool NegativeFirst => _negativeFirst || (Axis != null && !Actions.Uses(Plus) && Actions.Uses(Minus));
    private Trigger Opposite => NegativeFirst ? Plus : Minus;
    public string OtherLabel => NegativeFirst ? "Positive (+)" : "Negative (−)";
    public bool HasOther => Axis != null && (Actions.Uses(Plus) || Actions.Uses(Minus));
    public bool ShowPress => Axis != null && Axis.Output == Output.Press && !(Actions.Uses(Plus) && Actions.Uses(Minus));
    public bool PairPress => _input == Trigger.Both && Selected == 4;
    public string PairText { get => _options.Both; set => _options.Both = value; }

    public int Selected
    {
        get
        {
            if (Axis == null)
                return Actions.Uses(_input) ? _regular.Length + (int)Actions.Get(_input) - 1 :
                    _editingPair ? 4 : Regular;
            if (!HasOther) return Regular;
            return _regular.Length + (NegativeFirst ? 4 : 0) + (int)Actions.Get(NegativeFirst ? Minus : Plus) - 1;
        }
        set
        {
            if (value < 0 || value == Selected) return;
            if (Axis == null)
            {
                _editingPair = _input == Trigger.Both && value == 4;
                Actions.Set(_input, value < _regular.Length ? SystemCommand.None : (SystemCommand)(value - _regular.Length + 1));
                if (value < _regular.Length) Regular = value;
                else if (_input == Trigger.Both) _options.Both = "None";
            }
            else if (value < _regular.Length)
            {
                Actions.Set(Minus, SystemCommand.None);
                Actions.Set(Plus, SystemCommand.None);
                _negativeFirst = false;
                Regular = value;
            }
            else
            {
                int offset = value - _regular.Length;
                bool negative = offset >= 4;
                if (HasOther && negative != NegativeFirst)
                    Actions.Set(negative ? Plus : Minus, SystemCommand.None);
                _negativeFirst = negative;
                Actions.Set(negative ? Minus : Plus, (SystemCommand)(1 + offset % 4));
            }
            PropertyChanged?.Invoke(this, new(null));
        }
    }

    public int Other
    {
        get => HasOther && Actions.Uses(Opposite) ? _regular.Length + (int)Actions.Get(Opposite) - 1 : Regular;
        set
        {
            if (value < 0 || !HasOther || value == Other) return;
            Actions.Set(Opposite, value < _regular.Length ? SystemCommand.None : (SystemCommand)(value - _regular.Length + 1));
            if (value < _regular.Length) Regular = value;
            PropertyChanged?.Invoke(this, new(null));
        }
    }
}
