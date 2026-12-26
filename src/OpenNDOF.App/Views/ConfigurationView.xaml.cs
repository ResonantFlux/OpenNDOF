using OpenNDOF.App.Desktop;
using OpenNDOF.App.ViewModels;
using System.Windows.Controls;

namespace OpenNDOF.App.Views;

public partial class ConfigurationView : UserControl
{
    public ConfigurationView(ConfigurationViewModel vm, DesktopMouse mouse, LightingViewModel lights)
    {
        InitializeComponent();
        DataContext = vm;
        LightPanel.DataContext = lights;
        GeneralEditor.Edit(mouse, "");
    }
}
