using System.ComponentModel;
using System.Windows;
using WheelReverse.Helpers;
using WheelReverse.Services;
using WheelReverse.ViewModels;
using Forms = System.Windows.Forms;
using DrawingIcon = System.Drawing.Icon;
using DrawingFont = System.Drawing.Font;
using DrawingFontStyle = System.Drawing.FontStyle;

namespace WheelReverse;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;
    private readonly Forms.NotifyIcon _trayIcon;
    private readonly DrawingIcon _trayDrawingIcon;
    private readonly Forms.ContextMenuStrip _trayMenu;
    private bool _allowClose;
    private bool _trayHintShown;
    private bool _cleanedUp;

    public MainWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;

        Icon = AppIcon.LoadWindowIcon();
        _trayDrawingIcon = AppIcon.LoadTrayIcon();
        _trayIcon = new Forms.NotifyIcon
        {
            Icon = _trayDrawingIcon,
            Text = "WheelReverse · 正在监听鼠标",
            Visible = true
        };

        _trayMenu = new Forms.ContextMenuStrip();
        var openItem = new Forms.ToolStripMenuItem("打开主界面");
        openItem.Font = new DrawingFont(openItem.Font, DrawingFontStyle.Bold);
        openItem.Click += (_, _) => ShowFromTray();
        var refreshItem = new Forms.ToolStripMenuItem("刷新设备", null, (_, _) => _viewModel.RequestRefresh());
        var exitItem = new Forms.ToolStripMenuItem("退出", null, (_, _) => ExitApplication());
        _trayMenu.Items.Add(openItem);
        _trayMenu.Items.Add(refreshItem);
        _trayMenu.Items.Add(new Forms.ToolStripSeparator());
        _trayMenu.Items.Add(exitItem);
        _trayIcon.ContextMenuStrip = _trayMenu;
        _trayIcon.DoubleClick += (_, _) => ShowFromTray();

        SourceInitialized += OnSourceInitialized;
        Closing += OnClosing;
        Closed += OnClosed;
        Activated += OnActivated;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        ThemeManager.ThemeChanged += OnThemeChanged;
    }

    public void ForceExit()
    {
        _allowClose = true;
        Close();
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        ThemeManager.ApplyWindowChrome(this);
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        ThemeManager.ApplyWindowChrome(this);
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_allowClose)
        {
            return;
        }

        e.Cancel = true;
        Hide();
        ShowInTaskbar = false;

        if (!_trayHintShown)
        {
            _trayHintShown = true;
            _trayIcon.BalloonTipTitle = "WheelReverse 仍在运行";
            _trayIcon.BalloonTipText = "程序已隐藏到系统托盘，鼠标监听保持开启。双击托盘图标可以重新打开。";
            _trayIcon.ShowBalloonTip(2600);
        }
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        Cleanup();
    }

    private void OnActivated(object? sender, EventArgs e)
    {
        _viewModel.RequestRefresh();
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not (nameof(MainViewModel.ActiveDeviceName) or nameof(MainViewModel.ActiveDeviceDetail)))
        {
            return;
        }

        var text = $"WheelReverse · {_viewModel.ActiveDeviceName}";
        _trayIcon.Text = text.Length > 63 ? text[..63] : text;
    }

    private void ShowFromTray()
    {
        Show();
        ShowInTaskbar = true;
        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }

    private void ExitApplication()
    {
        _allowClose = true;
        Close();
        System.Windows.Application.Current.Shutdown();
    }

    private void Cleanup()
    {
        if (_cleanedUp)
        {
            return;
        }

        _cleanedUp = true;
        _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ThemeManager.ThemeChanged -= OnThemeChanged;
        _trayIcon.Visible = false;
        _trayIcon.Dispose();
        _trayDrawingIcon.Dispose();
        _trayMenu.Dispose();
    }
}
