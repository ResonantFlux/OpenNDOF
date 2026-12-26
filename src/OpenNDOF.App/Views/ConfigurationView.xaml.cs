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
    public static ButtonTarget[] Buttons { get; } = Enum.GetValues<ButtonTarget>();

    public ConfigurationView(ConfigurationViewModel vm, DesktopMouse mouse)
    {
        InitializeComponent();
        DataContext = vm;
        _mouse = mouse;
        _draft = mouse.Edit();
        MousePanel.DataContext = _draft;
        string[] labels = ["Tx · Left / right", "Ty · Up / down", "Tz · Forward / back",
                           "Rx · Pitch", "Ry · Yaw", "Rz · Roll"];
        MouseAxes.ItemsSource = _draft.Axes.Select((axis, i) => new { Label = labels[i], Axis = axis });
    }

    private void SaveMouse(object sender, RoutedEventArgs e)
    {
        try
        {
            _mouse.Save(_draft);
            MouseStatus.Text = "Saved";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MouseStatus.Text = "Applied for this session. Could not save mouse.json.";
        }
    }
}
