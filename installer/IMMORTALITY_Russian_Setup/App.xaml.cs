using System;
using System.Linq;
using System.Windows;
using System.Windows.Threading;

namespace ImmortalityRussianSetup
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, args) =>
            {
                MessageBox.Show(
                    "Произошла ошибка установщика:\n\n" + args.ExceptionObject,
                    "IMMORTALITY — установка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            };
            DispatcherUnhandledException += (s, args) =>
            {
                MessageBox.Show(
                    "Произошла ошибка установщика:\n\n" + args.Exception.Message,
                    "IMMORTALITY — установка",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                args.Handled = true;
            };

            base.OnStartup(e);

            if (e.Args.Length >= 2 && e.Args[0] == "--silent-install")
            {
                try
                {
                    var path = e.Args[1];
                    var voice = !e.Args.Contains("--no-voice");
                    var language = !e.Args.Contains("--no-language");
                    InstallerEngine.Install(path, voice, language, null);
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "IMMORTALITY — ошибка установки",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    Shutdown(1);
                }
                return;
            }

            if (e.Args.Length >= 2 && e.Args[0] == "--silent-uninstall")
            {
                try
                {
                    InstallerEngine.Uninstall(e.Args[1], null);
                    Shutdown(0);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "IMMORTALITY — ошибка удаления",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                    Shutdown(1);
                }
                return;
            }

            new MainWindow().Show();
        }
    }
}
