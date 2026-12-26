using OpenNDOF.App.Desktop;
using Trigger = OpenNDOF.App.Desktop.Trigger;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace OpenNDOF.App.Views;

public partial class MouseEditor : UserControl
{
    private DesktopMouse _mouse = null!;
    private MouseOptions _draft = new();
    public static Output[] Outputs { get; } = Enum.GetValues<Output>();
    public static Curve[] Curves { get; } = Enum.GetValues<Curve>();
    public static string[] PairChoices { get; } = ["None", "Mouse left", "Mouse right", "Mouse middle"];
    public static ButtonTarget[] Buttons { get; } = Enum.GetValues<ButtonTarget>();

    public static IReadOnlyDictionary<Trigger, string> TriggerChoices { get; } = new Dictionary<Trigger, string>
    {
        [Trigger.None] = "Unassigned", [Trigger.First] = "Button 1", [Trigger.Second] = "Button 2", [Trigger.Both] = "Both buttons",
        [Trigger.TzMinus] = "Tz − Forward", [Trigger.TzPlus] = "Tz + Back",
        [Trigger.TxMinus] = "Tx − Left", [Trigger.TxPlus] = "Tx + Right",
        [Trigger.TyMinus] = "Ty − Down", [Trigger.TyPlus] = "Ty + Up",
        [Trigger.RxMinus] = "Rx − Pitch", [Trigger.RxPlus] = "Rx + Pitch",
        [Trigger.RyMinus] = "Ry − Yaw", [Trigger.RyPlus] = "Ry + Yaw",
        [Trigger.RzMinus] = "Rz − Roll", [Trigger.RzPlus] = "Rz + Roll"
    };

    private string _name = "";
    public event Action? Saved;

    public MouseEditor()
    {
        InitializeComponent();
        Loaded += (_, _) => { _mouse.Toggled += Toggle; Edit(_mouse, _name); };
        Unloaded += (_, _) => _mouse.Toggled -= Toggle;
    }

    private void Toggle(string name, MouseOptions options)
    {
        Dispatcher.InvokeAsync(() =>
        {
            if (!name.Equals(_name, StringComparison.OrdinalIgnoreCase)) return;
            _draft.Enabled = options.Enabled;
            _draft.Dominant = options.Dominant;
            _draft.DominantPlane = options.DominantPlane;
            EnableMouse.SetCurrentValue(CheckBox.IsCheckedProperty, options.Enabled);
            DominantAxis.SetCurrentValue(CheckBox.IsCheckedProperty, options.Dominant);
            DominantPlane.SetCurrentValue(CheckBox.IsCheckedProperty, options.DominantPlane);
            MouseStatus.Text = "Changed for this session";
        });
    }

    public void Edit(DesktopMouse mouse, string name)
    {
        _mouse = mouse;
        _name = name;
        _draft = mouse.Edit(name);
        Heading.Text = "Desktop mouse · " + (name == "" ? "General" : name);
        MouseStatus.Text = "";
        MousePanel.DataContext = _draft;
        string[] labels = ["Tx · Left / right", "Ty · Up / down", "Tz · Forward / back",
                           "Rx · Pitch", "Ry · Yaw", "Rz · Roll"];
        MouseAxes.ItemsSource = new[] { 2, 0, 1, 3, 4, 5 }.Select(i => new
        {
            Label = labels[i], Axis = _draft.Axes[i],
            Tint = i is 0 or 2 ? "#1AFFFFFF" : "Transparent"
        });
    }

    private void SaveMouse(object sender, RoutedEventArgs e)
    {
        try
        {
            string? error = _mouse.SaveDraft(_draft, _name);
            if (error != null)
                EnableMouse.SetCurrentValue(CheckBox.IsCheckedProperty, _mouse.Edit(_name).Enabled);
            MouseStatus.Text = error ?? "Saved";
            if (error == null) Saved?.Invoke();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MouseStatus.Text = "Applied for this session. Could not save mouse.json.";
        }
    }
}
