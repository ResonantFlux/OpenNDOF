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
    public static Curve[] Curves { get; } = Enum.GetValues<Curve>();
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
        PhotoshopPanel.Visibility = Photoshop.Matches(name) ? Visibility.Visible : Visibility.Collapsed;
        ShowDraft(Photoshop.Matches(name) && !mouse.HasProfile(name) ? Photoshop.Defaults() : mouse.Edit(name));
    }

    private void PhotoshopDefaults(object sender, RoutedEventArgs e) => ShowDraft(Photoshop.Defaults());

    private void ShowDraft(MouseOptions draft)
    {
        var name = _name;
        _draft = draft;
        Heading.Text = "Desktop mouse · " + (name == "" ? "General" : name);
        MouseStatus.Text = "";
        MousePanel.DataContext = _draft;
        string[] labels = ["Tx · Left / right", "Ty · Up / down", "Tz · Forward / back",
                           "Rx · Pitch", "Ry · Yaw", "Rz · Roll"];
        BlenderPanel.Visibility = name.Equals("Blender", StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible : Visibility.Collapsed;
        MouseAxes.ItemsSource = new[] { 2, 0, 1, 3, 4, 5 }
            .Select(i => new AssignmentRow(_draft, i, labels[i])).ToArray();
        MouseButtons.ItemsSource = new AssignmentRow[]
        {
            new(_draft, Trigger.First, "Button 1"),
            new(_draft, Trigger.Second, "Button 2"),
            new(_draft, Trigger.Both, "Both buttons")
        };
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
