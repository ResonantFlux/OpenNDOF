using OpenNDOF.App.Desktop;
using Microsoft.Extensions.DependencyInjection;
using OpenNDOF.App.ViewModels;
using OpenNDOF.Core.Devices;
using OpenNDOF.Core.Profiles;
using OpenNDOF.HID;
using System.Windows;
using Wpf.Ui;
using Wpf.Ui.Abstractions;

namespace OpenNDOF.App;

public partial class App : Application
{
    public static IServiceProvider Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (e.Args is ["--led-alert"])
        {
            Shutdown(LightingViewModel.SendAlert() ? 0 : 1);
            return;
        }
        var services = new ServiceCollection();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();
        Services.GetRequiredService<DesktopMouse>();
        Services.GetRequiredService<LightingViewModel>();
        Services.GetRequiredService<MainWindow>().Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (Services == null) { base.OnExit(e); return; }
        Services.GetService<LightingViewModel>()?.Dispose();
        Services.GetService<DesktopMouse>()?.Dispose();
        Services.GetService<SpaceDevice>()?.Dispose();
        base.OnExit(e);
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IHidController>(_ => HidController.Instance);
        services.AddSingleton<ProfileManager>();
        services.AddSingleton<SpaceDevice>();
        services.AddSingleton<LightingViewModel>();
        services.AddSingleton(sp => new DesktopMouse(sp.GetRequiredService<SpaceDevice>()));
        services.AddSingleton<INavigationService, NavigationService>();
        services.AddSingleton<ISnackbarService, SnackbarService>();
        services.AddSingleton<IContentDialogService, ContentDialogService>();
        services.AddSingleton<INavigationViewPageProvider, ServiceProviderNavigationViewPageProvider>();
        services.AddSingleton<MainViewModel>();
        services.AddTransient<DashboardViewModel>();
        services.AddTransient<ConfigurationViewModel>();
        services.AddTransient<TestInputViewModel>();
        services.AddTransient<LcdViewModel>();
        services.AddSingleton<MainWindow>();
        services.AddTransient<Views.DashboardView>();
        services.AddTransient<Views.ConfigurationView>();
        services.AddTransient<Views.ApplicationsView>();
        services.AddTransient<Views.TestInputView>();
        services.AddTransient<Views.LcdView>();
        services.AddTransient<Views.AboutView>();
    }
}

