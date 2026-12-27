using Microsoft.Win32;
using OpenNDOF.App.Desktop;
using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace OpenNDOF.App.Views;

public partial class ApplicationsView : UserControl
{
    private readonly DesktopMouse _mouse;
    private readonly List<string> _names = ["General", "Blender", "Photoshop", "InDesign"];
    private string Key => Profiles.SelectedIndex <= 0 ? "" : (string)Profiles.SelectedItem;

    public ApplicationsView(DesktopMouse mouse)
    {
        InitializeComponent();
        _mouse = mouse;
        foreach (var name in mouse.Applications) Add(name);
        Profiles.ItemsSource = _names;
        Profiles.SelectedIndex = 0;
        Editor.Saved += Refresh;
        Loaded += (_, _) => { _mouse.Changed += Changed; Refresh(); };
        Unloaded += (_, _) => _mouse.Changed -= Changed;
    }

    private void Changed() => Dispatcher.InvokeAsync(Refresh);

    private void Refresh()
    {
        string last = _mouse.LastExternal;
        LastApp.IsEnabled = last.Length > 0;
        Detection.Text = last.Length == 0 ? $"Active profile · {_mouse.ActiveName}" :
            $"Last detected · {last}.exe   →   {_mouse.LastProfile}";
        Feedback.Text = _mouse.ActionStatus;
        RemoveProfile.IsEnabled = Key != "" && _mouse.HasProfile(Key);
        Details.Text = Key == "" ? "General is shared with Configuration. Selecting an app here only changes what you edit." :
            RemoveProfile.IsEnabled ? $"{Key}.exe uses its own settings. Reverting removes this override." :
            Photoshop.Matches(Key) ? "Photoshop uses General until you save the preset below." :
            $"{Key}.exe inherits General. Save mouse settings or change a top checkbox to create an override.";
    }

    private void Selected(object sender, SelectionChangedEventArgs e)
    {
        if (Profiles.SelectedIndex < 0) return;
        Editor.Edit(_mouse, Key);
        Refresh();
    }

    private int Add(string name)
    {
        int index = _names.FindIndex(1, item => item.Equals(name, StringComparison.OrdinalIgnoreCase));
        if (index >= 0) return index;
        _names.Add(name);
        return _names.Count - 1;
    }

    private void SelectApp(string process)
    {
        if (process.Length == 0) return;
        int index = Add(process);
        Profiles.Items.Refresh();
        Profiles.SelectedIndex = index;
    }

    private void UseLast(object sender, RoutedEventArgs e) => SelectApp(_mouse.LastExternal);

    private void Browse(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "Applications (*.exe)|*.exe", CheckFileExists = true };
        if (dialog.ShowDialog() == true) SelectApp(ApplicationProfiles.Normalize(dialog.FileName));
    }

    private void Remove(object sender, RoutedEventArgs e)
    {
        if (Key == "" || MessageBox.Show($"Remove saved desktop mappings for {Key}.exe and use General?",
            "Revert profile", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        try { _mouse.Remove(Key); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show("The change applies only to this session. Could not save mouse.json.");
        }
        Editor.Edit(_mouse, Key);
        Refresh();
    }
}
