using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(Reportes.App.Tests.HeadlessApp))]

namespace Reportes.App.Tests;

// Renders the real views without a display, so XAML and binding mistakes fail a test.
public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .WithInterFont()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
