using System.Windows;
using WheelReverse.Services;
using WheelReverse.ViewModels;

namespace WheelReverse;

public partial class App : Application
{
    private Mutex? _instanceMutex;
    private MainViewModel? _viewModel;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var diagnoseIndex = Array.FindIndex(
            e.Args,
            argument => argument.Equals("--diagnose", StringComparison.OrdinalIgnoreCase));
        if (diagnoseIndex >= 0)
        {
            var outputPath = diagnoseIndex + 1 < e.Args.Length ? e.Args[diagnoseIndex + 1] : null;
            try
            {
                DiagnosticReport.Write(outputPath);
            }
            catch
            {
                // Diagnostic mode is intentionally silent; the caller can inspect the output path.
            }

            Shutdown();
            return;
        }

        _instanceMutex = new Mutex(initiallyOwned: true, @"Local\WheelReverse.SingleInstance", out var isNewInstance);
        if (!isNewInstance)
        {
            MessageBox.Show(
                "WheelReverse 已经在运行。\n请查看系统托盘中的图标。",
                "WheelReverse",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            Shutdown();
            return;
        }

        try
        {
            var configStore = new ConfigStore();
            ThemeManager.Initialize(configStore.Config.Theme);

            var rawInputService = new RawInputService();
            var restartService = new DeviceRestartService();
            _viewModel = new MainViewModel(configStore, rawInputService, restartService);
            SessionEnding += OnSessionEnding;

            _viewModel.Start();

            var window = new MainWindow(_viewModel);
            MainWindow = window;
            window.Show();
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"WheelReverse 启动失败：\n{ex.Message}",
                "WheelReverse",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            _viewModel?.Dispose();
            _viewModel = null;
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SessionEnding -= OnSessionEnding;
        _viewModel?.Dispose();
        _viewModel = null;
        _instanceMutex?.Dispose();
        _instanceMutex = null;
        base.OnExit(e);
    }

    private void OnSessionEnding(object sender, SessionEndingCancelEventArgs e)
    {
        if (MainWindow is MainWindow window)
        {
            window.ForceExit();
        }
    }
}
