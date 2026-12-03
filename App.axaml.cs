using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace eFootballProgressionPlanner;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // User body profiles and role overrides / custom roles must be in place before settings and the
            // VM read role lists (roles refer to body profiles by name)
            Services.BodyProfilesStore.LoadIntoRegistry();
            Services.UserRolesStore.LoadIntoRegistry();
            Services.TargetRulesStore.LoadIntoRegistry();   // bulk target rules apply on top of the roles
            desktop.MainWindow = new MainWindow();
        }
        base.OnFrameworkInitializationCompleted();
    }
}
