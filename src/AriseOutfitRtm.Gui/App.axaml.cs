using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;

namespace AriseOutfitRtm.Gui
{
    public partial class App : Application
    {
        public override void Initialize() => AvaloniaXamlLoader.Load(this);

        public override void OnFrameworkInitializationCompleted()
        {
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            {
                // Brief loading screen while MainWindow does its (pre-existing, synchronous)
                // startup work below; purely cosmetic, does not change what that work does.
                SplashWindow splash = new();
                desktop.MainWindow = splash;
                splash.Show();
                Dispatcher.UIThread.RunJobs(DispatcherPriority.Render);

                MainWindow main = new();
                desktop.MainWindow = main;
                main.Show();
                splash.Close();
            }

            base.OnFrameworkInitializationCompleted();
        }
    }
}
