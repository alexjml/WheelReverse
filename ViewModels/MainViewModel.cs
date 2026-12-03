using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Reflection;
using System.Security.Principal;
using System.Text;
using System.Windows.Input;
using System.Windows.Threading;
using WheelReverse.Helpers;
using WheelReverse.Models;
using WheelReverse.Services;

namespace WheelReverse.ViewModels;

public sealed class MainViewModel : ObservableObject, IDisposable
{
    private enum ApplyTrigger
    {
        Manual,
        Activation,
        UserSelection
    }

    private readonly ConfigStore _configStore;
    private readonly RawInputService _rawInputService;
    private readonly DeviceRestartService _restartService;
    private readonly Dictionary<string, DeviceViewModel> _devicesByInstance =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _deviceChangeDebounce;
    private readonly DispatcherTimer _pollTimer;

    private DeviceViewModel? _activeDevice;
    private bool _started;
    private bool _isScanning;
    private bool _disposed;
    private bool _autoApply;
    private bool _autoRestart;
    private AppTheme _theme;
    private string _statusMessage = "准备就绪。";
    private string _warningText = string.Empty;

    public MainViewModel(
        ConfigStore configStore,
        RawInputService rawInputService,
        DeviceRestartService restartService)
    {
        _configStore = configStore;
        _rawInputService = rawInputService;
        _restartService = restartService;
        _autoApply = _configStore.Config.AutoApply;
        _autoRestart = _configStore.Config.AutoRestart;
        _theme = _configStore.Config.Theme;
        ThemeManager.ThemeChanged += OnThemeChanged;

        ApplyDeviceCommand = new AsyncRelayCommand<DeviceViewModel>(
            device => ApplyDeviceAsync(device, ApplyTrigger.Manual),
            device => device is { CanEdit: true });
        ReloadDeviceCommand = new AsyncRelayCommand<DeviceViewModel>(
            ReloadDeviceAsync,
            device => device is { CanEdit: true });
        RefreshCommand = new RelayCommand(() => RefreshDevices(manual: true), () => !_isScanning);
        OpenConfigCommand = new RelayCommand(OpenConfig);
        OpenConfigFolderCommand = new RelayCommand(OpenConfigFolder);
        ReloadConfigCommand = new RelayCommand(ReloadConfigFromDisk);

        _deviceChangeDebounce = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(600)
        };
        _deviceChangeDebounce.Tick += OnDeviceChangeDebounceTick;

        _pollTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(10)
        };
        _pollTimer.Tick += OnPollTick;

        UpdateWarning();
    }

    public ObservableCollection<DeviceViewModel> Devices { get; } = [];

    public ICommand ApplyDeviceCommand { get; }

    public ICommand ReloadDeviceCommand { get; }

    public ICommand RefreshCommand { get; }

    public ICommand OpenConfigCommand { get; }

    public ICommand OpenConfigFolderCommand { get; }

    public ICommand ReloadConfigCommand { get; }

    public string ConfigPath => _configStore.FilePath;

    public string ConfigDirectory => _configStore.DirectoryPath;

    public string VersionText { get; } =
        $"v{Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.0"}";

    public bool IsElevated { get; } = IsProcessElevated();

    public string PrivilegeText => IsElevated ? "管理员" : "只读模式";

    public bool HasDevices => Devices.Count > 0;

    public string DeviceCountText => Devices.Count switch
    {
        0 => "未发现设备",
        1 => "1 个设备",
        _ => $"{Devices.Count} 个设备"
    };

    public bool IsLightTheme
    {
        get => _theme == AppTheme.Light;
        set
        {
            if (value)
            {
                SetTheme(AppTheme.Light);
            }
        }
    }

    public bool IsDarkTheme
    {
        get => _theme == AppTheme.Dark;
        set
        {
            if (value)
            {
                SetTheme(AppTheme.Dark);
            }
        }
    }

    public bool AutoApply
    {
        get => _autoApply;
        set
        {
            if (!SetProperty(ref _autoApply, value))
            {
                return;
            }

            _configStore.Config.AutoApply = value;
            SaveConfig("自动应用设置已保存。");
        }
    }

    public bool AutoRestart
    {
        get => _autoRestart;
        set
        {
            if (!SetProperty(ref _autoRestart, value))
            {
                return;
            }

            _configStore.Config.AutoRestart = value;
            SaveConfig(value
                ? "已开启自动重新加载：写入后会短暂重启设备。"
                : "已关闭自动重新加载：写入后需点击“重新加载”或重新插拔鼠标。");
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public string WarningText
    {
        get => _warningText;
        private set
        {
            if (SetProperty(ref _warningText, value))
            {
                OnPropertyChanged(nameof(HasWarning));
            }
        }
    }

    public bool HasWarning => !string.IsNullOrWhiteSpace(WarningText);

    public string ActiveDeviceName => _activeDevice?.DisplayName ?? "等待设备活动";

    public string ActiveDeviceDetail
    {
        get
        {
            if (_activeDevice is null)
            {
                return "移动鼠标或触控板即可识别当前设备";
            }

            var direction = _activeDevice.Direction == WheelDirection.Reversed ? "反向滚动" : "标准滚动";
            var kind = _activeDevice.IsLikelyTouchpad ? "触控板 · " : string.Empty;
            return $"{kind}{_activeDevice.HardwareId} · {direction}";
        }
    }

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _rawInputService.MouseActivity += OnMouseActivity;
        _rawInputService.UnidentifiedMouseActivity += OnUnidentifiedMouseActivity;
        _rawInputService.DevicesChanged += OnDevicesChanged;
        try
        {
            _rawInputService.Start();
        }
        catch
        {
            _rawInputService.MouseActivity -= OnMouseActivity;
            _rawInputService.UnidentifiedMouseActivity -= OnUnidentifiedMouseActivity;
            _rawInputService.DevicesChanged -= OnDevicesChanged;
            throw;
        }

        _started = true;
        RefreshDevices(manual: false);
        _pollTimer.Start();

        if (!HasDevices)
        {
            StatusMessage = "没有检测到 HID 指针设备。连接鼠标后点击“刷新”。";
        }
        else if (HasWarning)
        {
            StatusMessage = "程序已启动，但存在需要处理的权限或配置问题。";
        }
        else
        {
            StatusMessage = "正在监听。移动鼠标或触控板即可识别当前活动设备。";
        }
    }

    public void RequestRefresh()
    {
        RefreshDevices(manual: false);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pollTimer.Stop();
        _deviceChangeDebounce.Stop();
        ThemeManager.ThemeChanged -= OnThemeChanged;

        if (_started)
        {
            _rawInputService.MouseActivity -= OnMouseActivity;
            _rawInputService.UnidentifiedMouseActivity -= OnUnidentifiedMouseActivity;
            _rawInputService.DevicesChanged -= OnDevicesChanged;
            _rawInputService.Dispose();
            _started = false;
        }

        foreach (var device in Devices)
        {
            device.DirectionChangeRequested -= OnDirectionChangeRequested;
        }
    }

    private void OnMouseActivity(object? sender, MouseActivityEventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        if (!_devicesByInstance.TryGetValue(e.InstanceId, out var device))
        {
            _deviceChangeDebounce.Stop();
            _deviceChangeDebounce.Start();
            return;
        }

        ActivateDevice(device, $"当前活动设备：{device.DisplayName}");
    }

    private void OnUnidentifiedMouseActivity(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        var touchpad = Devices.FirstOrDefault(device =>
                           device.IsLikelyTouchpad && device.IsSupported)
                       ?? Devices.FirstOrDefault(device => device.IsLikelyTouchpad);
        if (touchpad is null)
        {
            return;
        }

        ActivateDevice(touchpad, $"当前活动设备：{touchpad.DisplayName}（触控板）");
    }

    private void ActivateDevice(DeviceViewModel device, string statusMessage)
    {
        if (ReferenceEquals(_activeDevice, device))
        {
            return;
        }

        if (_activeDevice is not null)
        {
            _activeDevice.IsActive = false;
        }

        _activeDevice = device;
        device.IsActive = true;
        RaiseActiveDeviceChanged();
        StatusMessage = statusMessage;

        if (_autoApply && device.IsSupported)
        {
            _ = ApplyDeviceAsync(device, ApplyTrigger.Activation);
        }
    }

    private void OnDevicesChanged(object? sender, EventArgs e)
    {
        if (_disposed)
        {
            return;
        }

        _deviceChangeDebounce.Stop();
        _deviceChangeDebounce.Start();
    }

    private void OnDeviceChangeDebounceTick(object? sender, EventArgs e)
    {
        _deviceChangeDebounce.Stop();
        RefreshDevices(manual: false);
    }

    private void OnPollTick(object? sender, EventArgs e)
    {
        if (Devices.Any(device => device.IsBusy))
        {
            return;
        }

        RefreshDevices(manual: false);
    }

    private void RefreshDevices(bool manual)
    {
        if (_disposed)
        {
            return;
        }

        if (_isScanning)
        {
            return;
        }

        if (!manual && Devices.Any(device => device.IsBusy))
        {
            return;
        }

        _isScanning = true;
        try
        {
            var discovered = MouseDeviceCatalog.Enumerate();
            var presentInstances = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var configChanged = false;

            foreach (var info in discovered)
            {
                presentInstances.Add(info.InstanceId);
                var profile = EnsureProfile(info, ref configChanged);
                var direction = profile?.Direction
                                ?? (info.FlipFlopWheel == 1 ? WheelDirection.Reversed : WheelDirection.Normal);

                if (!_devicesByInstance.TryGetValue(info.InstanceId, out var device))
                {
                    device = new DeviceViewModel(info, direction);
                    device.DirectionChangeRequested += OnDirectionChangeRequested;
                    _devicesByInstance[info.InstanceId] = device;
                    Devices.Add(device);
                    SetInitialDeviceStatus(device);
                }
                else
                {
                    device.UpdateDevice(info);
                }
            }

            foreach (var device in Devices.ToList())
            {
                if (presentInstances.Contains(device.InstanceId))
                {
                    continue;
                }

                device.DirectionChangeRequested -= OnDirectionChangeRequested;
                _devicesByInstance.Remove(device.InstanceId);
                if (ReferenceEquals(_activeDevice, device))
                {
                    _activeDevice = null;
                }

                Devices.Remove(device);
            }

            ReorderDevices();
            OnPropertyChanged(nameof(HasDevices));
            OnPropertyChanged(nameof(DeviceCountText));
            RaiseActiveDeviceChanged();

            if (configChanged)
            {
                SaveConfigQuietly();
            }

            if (manual)
            {
                StatusMessage = HasDevices
                    ? $"设备列表已刷新：{DeviceCountText}。"
                    : "未发现 HID 鼠标。";
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"刷新设备失败：{ex.Message}";
        }
        finally
        {
            _isScanning = false;
        }
    }

    private DeviceProfile? EnsureProfile(MouseDeviceInfo info, ref bool configChanged)
    {
        var profiles = _configStore.Config.Profiles;
        var profile = profiles.FirstOrDefault(candidate =>
            candidate.InstanceId.Equals(info.InstanceId, StringComparison.OrdinalIgnoreCase));

        if (profile is null)
        {
            if (!info.IsSupported)
            {
                return null;
            }

            var fallback = profiles.LastOrDefault(candidate =>
                candidate.HardwareId.Equals(info.HardwareId, StringComparison.OrdinalIgnoreCase));
            var initialDirection = fallback?.Direction
                                   ?? (info.FlipFlopWheel == 1
                                       ? WheelDirection.Reversed
                                       : WheelDirection.Normal);

            profile = new DeviceProfile
            {
                InstanceId = info.InstanceId,
                HardwareId = info.HardwareId,
                DisplayName = info.DisplayName,
                Direction = initialDirection
            };
            profiles.Add(profile);
            configChanged = true;
            return profile;
        }

        if (!profile.HardwareId.Equals(info.HardwareId, StringComparison.OrdinalIgnoreCase))
        {
            profile.HardwareId = info.HardwareId;
            configChanged = true;
        }

        if (!profile.DisplayName.Equals(info.DisplayName, StringComparison.Ordinal))
        {
            profile.DisplayName = info.DisplayName;
            configChanged = true;
        }

        return profile;
    }

    private void SetInitialDeviceStatus(DeviceViewModel device)
    {
        if (!device.IsSupported)
        {
            device.SetStatus(device.UnsupportedReason, DeviceStatusKind.Error);
            return;
        }

        var currentValue = device.Device.FlipFlopWheel;
        var desiredValue = device.Direction == WheelDirection.Reversed ? 1 : 0;
        if (currentValue == desiredValue)
        {
            device.ResetIdleStatus();
            return;
        }

        device.SetStatus(
            _autoApply && _autoRestart
                ? "配置与注册表不一致；切换到该鼠标时会自动应用并重载。"
                : "配置与注册表不一致；切换到该鼠标时自动写入注册表。",
            DeviceStatusKind.Warning);
    }

    private void OnDirectionChangeRequested(object? sender, WheelDirection direction)
    {
        if (sender is not DeviceViewModel device || !device.IsSupported)
        {
            return;
        }

        var profiles = _configStore.Config.Profiles;
        var profile = profiles.FirstOrDefault(candidate =>
            candidate.InstanceId.Equals(device.InstanceId, StringComparison.OrdinalIgnoreCase));
        if (profile is null)
        {
            profile = new DeviceProfile
            {
                InstanceId = device.InstanceId,
                HardwareId = device.HardwareId,
                DisplayName = device.DisplayName,
                Direction = direction
            };
            profiles.Add(profile);
        }
        else
        {
            profile.Direction = direction;
            profile.HardwareId = device.HardwareId;
            profile.DisplayName = device.DisplayName;
        }

        SaveConfigQuietly();
        RaiseActiveDeviceChanged();
        StatusMessage = $"已更新 {device.DisplayName} 的滚轮方向配置。";
        _ = ApplyDeviceAsync(device, ApplyTrigger.UserSelection);
    }

    private async Task ApplyDeviceAsync(DeviceViewModel? device, ApplyTrigger trigger)
    {
        if (device is null || device.IsBusy || _disposed)
        {
            return;
        }

        if (!device.IsSupported)
        {
            device.SetStatus(device.UnsupportedReason, DeviceStatusKind.Error);
            return;
        }

        device.SetBusy(true);
        try
        {
            var targetValue = device.Direction == WheelDirection.Reversed ? 1 : 0;
            var registryNow = WheelRegistry.Read(device.InstanceId);
            if (!registryNow.InstanceExists)
            {
                device.SetStatus(registryNow.Error ?? "找不到设备注册表项。", DeviceStatusKind.Error);
                StatusMessage = $"无法应用 {device.DisplayName} 的配置：设备注册表项不存在。";
                return;
            }

            if (registryNow.FlipFlopWheel == targetValue)
            {
                device.RefreshRegistryValue(
                    registryNow.FlipFlopWheel,
                    registryNow.HasDeviceParameters,
                    registryNow.DeviceParametersPath);

                if (device.NeedsReload && _autoRestart && trigger == ApplyTrigger.Activation && IsElevated)
                {
                    await RestartDeviceCoreAsync(device);
                }
                else if (!device.NeedsReload)
                {
                    device.SetStatus(
                        $"注册表已符合配置：{registryNow.FlipFlopWheel switch { 1 => "反向", 0 => "标准", _ => "未设置" }}。",
                        DeviceStatusKind.Success);
                    StatusMessage = $"{device.DisplayName} 的配置已是目标值。";
                }

                return;
            }

            if (!IsElevated)
            {
                device.SetStatus(
                    "需要管理员权限才能写入 HKLM 注册表。请退出后以管理员身份重新启动。",
                    DeviceStatusKind.Error);
                StatusMessage = "写入失败：程序当前没有管理员权限。";
                return;
            }

            device.SetStatus("正在写入 FlipFlopWheel…", DeviceStatusKind.Neutral);
            var writeResult = WheelRegistry.Write(device.InstanceId, device.Direction);
            if (!writeResult.Success)
            {
                device.SetStatus(writeResult.Error ?? "写入 FlipFlopWheel 失败。", DeviceStatusKind.Error);
                StatusMessage = $"写入 {device.DisplayName} 的配置失败。";
                return;
            }

            device.RefreshRegistryValue(targetValue, hasDeviceParameters: true, writeResult.DeviceParametersPath);

            if (_autoRestart)
            {
                device.MarkPendingReload("已写入 FlipFlopWheel，正在重新加载设备…");
                StatusMessage = $"正在重新加载 {device.DisplayName} 以立即生效…";
                await RestartDeviceCoreAsync(device);
            }
            else
            {
                device.MarkPendingReload(
                    "已写入 FlipFlopWheel。点击“重新加载”或重新插拔鼠标后生效。");
                StatusMessage = $"{device.DisplayName} 的配置已写入；重新加载设备后生效。";
            }
        }
        catch (Exception ex)
        {
            device.SetStatus($"应用配置失败：{ex.Message}", DeviceStatusKind.Error);
            StatusMessage = $"应用 {device.DisplayName} 的配置时发生错误。";
        }
        finally
        {
            device.SetBusy(false);
            RaiseActiveDeviceChanged();
        }
    }

    private async Task ReloadDeviceAsync(DeviceViewModel? device)
    {
        if (device is null || device.IsBusy || _disposed)
        {
            return;
        }

        if (!device.IsSupported)
        {
            device.SetStatus(device.UnsupportedReason, DeviceStatusKind.Error);
            return;
        }

        if (!IsElevated)
        {
            device.SetStatus("重新加载设备需要管理员权限。", DeviceStatusKind.Error);
            StatusMessage = "重新加载失败：程序当前没有管理员权限。";
            return;
        }

        device.SetBusy(true);
        try
        {
            device.SetStatus("正在重新加载设备…", DeviceStatusKind.Neutral);
            StatusMessage = $"正在重新加载 {device.DisplayName}…";
            await RestartDeviceCoreAsync(device);
        }
        catch (Exception ex)
        {
            device.MarkPendingReload($"重新加载失败：{ex.Message}");
            StatusMessage = $"重新加载 {device.DisplayName} 失败。";
        }
        finally
        {
            device.SetBusy(false);
            RaiseActiveDeviceChanged();
        }
    }

    private async Task RestartDeviceCoreAsync(DeviceViewModel device)
    {
        var result = await _restartService.RestartAsync(device.InstanceId);
        if (!result.Success)
        {
            device.MarkPendingReload(
                $"{result.Error} 配置已写入，但可能需要重新插拔鼠标后生效。");
            StatusMessage = $"重新加载 {device.DisplayName} 失败。";
            return;
        }

        await Task.Delay(350);
        var registryAfterRestart = WheelRegistry.Read(device.InstanceId);
        if (registryAfterRestart.InstanceExists)
        {
            device.RefreshRegistryValue(
                registryAfterRestart.FlipFlopWheel,
                registryAfterRestart.HasDeviceParameters,
                registryAfterRestart.DeviceParametersPath);
        }

        device.MarkReloaded("已重新加载设备，滚轮方向设置已生效。");
        StatusMessage = $"{device.DisplayName} 已重新加载，滚轮方向已切换。";
        RaiseActiveDeviceChanged();
    }

    private void ReloadConfigFromDisk()
    {
        try
        {
            _configStore.Load();
            _autoApply = _configStore.Config.AutoApply;
            _autoRestart = _configStore.Config.AutoRestart;
            OnPropertyChanged(nameof(AutoApply));
            OnPropertyChanged(nameof(AutoRestart));

            var loadedTheme = _configStore.Config.Theme;
            if (loadedTheme != _theme)
            {
                ThemeManager.Apply(loadedTheme);
                _theme = loadedTheme;
                OnPropertyChanged(nameof(IsLightTheme));
                OnPropertyChanged(nameof(IsDarkTheme));
            }

            UpdateWarning();

            foreach (var device in Devices)
            {
                var profile = _configStore.Config.Profiles.FirstOrDefault(candidate =>
                    candidate.InstanceId.Equals(device.InstanceId, StringComparison.OrdinalIgnoreCase));
                if (profile is not null)
                {
                    device.SetDirectionWithoutRaise(profile.Direction);
                    if (!device.IsBusy)
                    {
                        device.ResetIdleStatus();
                    }
                }
            }

            StatusMessage = "配置文件已重新载入。";
            RaiseActiveDeviceChanged();
        }
        catch (Exception ex)
        {
            StatusMessage = $"重新载入配置失败：{ex.Message}";
        }
    }

    private void SetTheme(AppTheme theme)
    {
        if (_theme == theme)
        {
            return;
        }

        try
        {
            ThemeManager.Apply(theme);
        }
        catch (Exception ex)
        {
            OnPropertyChanged(nameof(IsLightTheme));
            OnPropertyChanged(nameof(IsDarkTheme));
            StatusMessage = $"切换主题失败：{ex.Message}";
            return;
        }

        _theme = theme;
        _configStore.Config.Theme = theme;
        OnPropertyChanged(nameof(IsLightTheme));
        OnPropertyChanged(nameof(IsDarkTheme));
        SaveConfig(theme == AppTheme.Dark ? "已切换为深色模式。" : "已切换为浅色模式。");
    }

    private void OnThemeChanged(object? sender, EventArgs e)
    {
        foreach (var device in Devices)
        {
            device.RefreshTheme();
        }
    }

    private void SaveConfigQuietly()
    {
        try
        {
            _configStore.Save();
        }
        catch (Exception ex)
        {
            StatusMessage = $"保存配置失败：{ex.Message}";
        }
    }

    private void SaveConfig(string successMessage)
    {
        try
        {
            _configStore.Save();
            StatusMessage = successMessage;
        }
        catch (Exception ex)
        {
            StatusMessage = $"保存配置失败：{ex.Message}";
        }
    }

    private void UpdateWarning()
    {
        var builder = new StringBuilder();
        if (!IsElevated)
        {
            builder.Append("当前未以管理员身份运行，无法写入 HKLM 注册表。请退出后以管理员身份启动。");
        }

        if (!string.IsNullOrWhiteSpace(_configStore.LoadWarning))
        {
            if (builder.Length > 0)
            {
                builder.AppendLine();
            }

            builder.Append(_configStore.LoadWarning);
        }

        WarningText = builder.ToString();
    }

    private void ReorderDevices()
    {
        var ordered = _devicesByInstance.Values
            .OrderByDescending(device => device.IsSupported)
            .ThenBy(device => device.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(device => device.InstanceId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var index = 0; index < ordered.Count; index++)
        {
            var currentIndex = Devices.IndexOf(ordered[index]);
            if (currentIndex >= 0 && currentIndex != index)
            {
                Devices.Move(currentIndex, index);
            }
        }
    }

    private void RaiseActiveDeviceChanged()
    {
        OnPropertyChanged(nameof(ActiveDeviceName));
        OnPropertyChanged(nameof(ActiveDeviceDetail));
    }

    private void OpenConfig()
    {
        try
        {
            if (!File.Exists(_configStore.FilePath))
            {
                SaveConfigQuietly();
            }

            Process.Start(new ProcessStartInfo
            {
                FileName = _configStore.FilePath,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"无法打开配置文件：{ex.Message}";
        }
    }

    private void OpenConfigFolder()
    {
        try
        {
            Directory.CreateDirectory(_configStore.DirectoryPath);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{_configStore.FilePath}\"",
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            StatusMessage = $"无法打开配置目录：{ex.Message}";
        }
    }

    private static bool IsProcessElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
