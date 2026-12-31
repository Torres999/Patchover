using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Patchover.App.ViewModels;
using Patchover.App.Views;

namespace Patchover.App;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIcon.png");
            var markPath = Path.Combine(AppContext.BaseDirectory, "Assets", "AppIconMark.png");
            var window = new MainWindow
            {
                DataContext = new MainViewModel(),
            };
            var windowIcon = File.Exists(markPath) ? markPath : iconPath;
            if (File.Exists(windowIcon))
            {
                window.Icon = new WindowIcon(windowIcon);
            }

            window.Opened += (_, _) =>
            {
                MacDockIcon.Apply(iconPath);
                ConfigureTypography(window);
            };
            desktop.MainWindow = window;
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ConfigureTypography(Window window)
    {
        window.LetterSpacing = 0;
        TextOptions.SetTextOptions(window, new TextOptions
        {
            TextRenderingMode = TextRenderingMode.Antialias,
            TextHintingMode = TextHintingMode.None,
        });
    }
}
