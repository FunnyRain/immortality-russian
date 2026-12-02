using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using WinForms = System.Windows.Forms;

namespace ImmortalityRussianSetup
{
    public partial class MainWindow : Window
    {
        private bool _busy;

        public MainWindow()
        {
            InitializeComponent();
            Opacity = 0;
            Loaded += (s, e) =>
            {
                BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(280)));
            };

            var detected = InstallerEngine.DetectGamePath();
            if (!string.IsNullOrEmpty(detected))
                PathBox.Text = detected;

            UpdateUiState();
        }

        private string CurrentPath => InstallerEngine.NormalizePath(PathBox.Text);

        private void UpdateUiState()
        {
            var path = CurrentPath;
            bool valid = InstallerEngine.IsValidGamePath(path);
            bool running = InstallerEngine.IsGameRunning();
            bool installed = valid && InstallerEngine.IsInstalled(path);

            InstallButton.IsEnabled = valid && !running && !_busy;
            VoiceCheck.IsEnabled = valid && !_busy;
            LanguageCheck.IsEnabled = valid && !_busy;
            UninstallButton.Visibility = installed && !running && !_busy ? Visibility.Visible : Visibility.Collapsed;
            InstallButton.Content = installed ? "Переустановить" : "Установить";

            if (_busy) return;

            if (string.IsNullOrWhiteSpace(path))
            {
                StatusText.Text = "Укажите папку с игрой.";
                StatusText.Foreground = Brush("#9A9AA2");
            }
            else if (!valid)
            {
                StatusText.Text = "Не найден Immortality.exe. Проверьте папку.";
                StatusText.Foreground = Brush("#E05A5A");
            }
            else if (running)
            {
                StatusText.Text = "Игра запущена — закройте её перед установкой.";
                StatusText.Foreground = Brush("#E05A5A");
            }
            else if (installed)
            {
                StatusText.Text = "Перевод уже установлен. Можно переустановить или удалить.";
                StatusText.Foreground = Brush("#D4AF37");
            }
            else
            {
                StatusText.Text = "Игра найдена. Можно устанавливать.";
                StatusText.Foreground = Brush("#5FD38D");
            }
        }

        private static SolidColorBrush Brush(string color)
        {
            return new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        }

        private void PathBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            UpdateUiState();
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            using (var dialog = new WinForms.FolderBrowserDialog())
            {
                dialog.Description = "Выберите папку с игрой IMMORTALITY (где лежит Immortality.exe)";
                dialog.ShowNewFolderButton = false;
                if (InstallerEngine.IsValidGamePath(PathBox.Text))
                    dialog.SelectedPath = CurrentPath;

                if (dialog.ShowDialog() == WinForms.DialogResult.OK)
                    PathBox.Text = dialog.SelectedPath;
            }
        }

        private async void InstallButton_Click(object sender, RoutedEventArgs e)
        {
            var path = CurrentPath;
            if (!InstallerEngine.IsValidGamePath(path))
            {
                MessageBox.Show("Укажите папку с игрой, где лежит Immortality.exe.", "IMMORTALITY",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            if (InstallerEngine.IsGameRunning())
            {
                MessageBox.Show("Игра запущена. Закройте её и повторите установку.", "IMMORTALITY",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            bool installed = InstallerEngine.IsInstalled(path);
            if (installed)
            {
                var answer = MessageBox.Show(
                    "Перевод уже установлен. Переустановить его?",
                    "IMMORTALITY", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }

            _busy = true;
            UpdateUiState();
            ProgressPanel.Visibility = Visibility.Visible;
            LaunchButton.Visibility = Visibility.Collapsed;
            Progress.Value = 0;
            ProgressText.Text = "Подготовка...";
            StatusText.Text = "Установка...";
            StatusText.Foreground = Brush("#D4AF37");

            var progress = new Progress<InstallProgress>(p =>
            {
                Progress.Value = p.Percent;
                ProgressText.Text = p.Status;
            });

            try
            {
                await Task.Run(() => InstallerEngine.Install(
                    path,
                    VoiceCheck.IsChecked == true,
                    LanguageCheck.IsChecked == true,
                    progress));

                Progress.Value = 100;
                ProgressText.Text = "Готово!";
                StatusText.Text = "Перевод установлен. Можно запускать игру.";
                StatusText.Foreground = Brush("#5FD38D");
                LaunchButton.Visibility = Visibility.Visible;
            }
            catch (Exception ex)
            {
                ProgressPanel.Visibility = Visibility.Collapsed;
                StatusText.Text = "Ошибка установки.";
                StatusText.Foreground = Brush("#E05A5A");
                MessageBox.Show(ex.Message, "IMMORTALITY — ошибка установки",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                UpdateUiState();
            }
        }

        private async void UninstallButton_Click(object sender, RoutedEventArgs e)
        {
            var path = CurrentPath;
            if (!InstallerEngine.IsValidGamePath(path)) return;
            if (InstallerEngine.IsGameRunning())
            {
                MessageBox.Show("Игра запущена. Закройте её и повторите.", "IMMORTALITY",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var answer = MessageBox.Show(
                "Удалить перевод и вернуть оригинальные файлы?",
                "IMMORTALITY", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (answer != MessageBoxResult.Yes) return;

            _busy = true;
            UpdateUiState();
            ProgressPanel.Visibility = Visibility.Visible;
            LaunchButton.Visibility = Visibility.Collapsed;
            Progress.Value = 0;
            ProgressText.Text = "Удаление...";
            StatusText.Text = "Удаление...";
            StatusText.Foreground = Brush("#D4AF37");

            var progress = new Progress<InstallProgress>(p =>
            {
                Progress.Value = p.Percent;
                ProgressText.Text = p.Status;
            });

            try
            {
                await Task.Run(() => InstallerEngine.Uninstall(path, progress));
                Progress.Value = 100;
                ProgressText.Text = "Перевод удалён.";
                StatusText.Text = "Оригинальные файлы восстановлены.";
                StatusText.Foreground = Brush("#5FD38D");
            }
            catch (Exception ex)
            {
                ProgressPanel.Visibility = Visibility.Collapsed;
                StatusText.Text = "Ошибка удаления.";
                StatusText.Foreground = Brush("#E05A5A");
                MessageBox.Show(ex.Message, "IMMORTALITY — ошибка удаления",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                _busy = false;
                UpdateUiState();
            }
        }

        private void LaunchButton_Click(object sender, RoutedEventArgs e)
        {
            var path = CurrentPath;
            var exe = System.IO.Path.Combine(path, "Immortality.exe");
            if (!System.IO.File.Exists(exe)) return;
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = path,
                    UseShellExecute = true
                });
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "IMMORTALITY", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            Close();
        }

        private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed)
                DragMove();
        }

        private void RepoLink_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "https://github.com/FunnyRain/immortality-russian",
                    UseShellExecute = true
                });
            }
            catch { }
        }
    }
}
