using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Reportes.App.Services;
using Reportes.App.ViewModels;
using Reportes.App.Views;
using Reportes.Data;

namespace Reportes.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var vault = PasswordVault.ForThisMachine();
            var store = new SettingsStore(SettingsStore.DefaultPath, vault);
            var window = new MainWindow();
            var main = new MainViewModel(
                new ContpaqiServer(), store, session => new SqlCompanyData(session, store),
                new StorageFileSaver(window), () => DateOnly.FromDateTime(DateTime.Today));
            window.DataContext = main;
            desktop.MainWindow = window;
            _ = main.StartAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
