using OpenNDOF.App.Desktop;
using OpenNDOF.App.ViewModels;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace OpenNDOF.App.Views;

public partial class ConfigurationView : UserControl
{
    private readonly DesktopMouse _mouse;
    private readonly MouseOptions _draft;
    public static Output[] Outputs { get; } = Enum.GetValues<Output>();
    public static Curve[] Curves { get; } = Enum.GetValues<Curve>();
    public static string[] PairChoices { get; } = ["None", "Mouse left", "Mouse right", "Mouse middle"];
    public static ButtonTarget[] Buttons { get; } = Enum.GetValues<ButtonTarget>();

    public ConfigurationView(ConfigurationViewModel vm, DesktopMouse mouse, LightingViewModel lights)
    {
        InitializeComponent();
        DataContext = vm;
        LightPanel.DataContext = lights;
        _mouse = mouse;
        _draft = mouse.Edit();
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
            string? error = _mouse.SaveDraft(_draft);
            if (error != null)
                EnableMouse.SetCurrentValue(CheckBox.IsCheckedProperty, _mouse.Edit().Enabled);
            MouseStatus.Text = error ?? "Saved";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MouseStatus.Text = "Applied for this session. Could not save mouse.json.";
        }
    }
}
