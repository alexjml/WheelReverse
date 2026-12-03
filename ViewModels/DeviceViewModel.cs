using System.Windows;
using System.Windows.Media;
using WheelReverse.Helpers;
using WheelReverse.Models;

namespace WheelReverse.ViewModels;

public enum DeviceStatusKind
{
    Neutral,
    Success,
    Warning,
    Error
}

public sealed class DeviceViewModel : ObservableObject
{
    private MouseDeviceInfo _device;
    private WheelDirection _direction;
    private bool _isActive;
    private bool _isBusy;
    private bool _needsReload;
    private string _statusText = string.Empty;
    private DeviceStatusKind _statusKind;
    private bool _initializing = true;

    public DeviceViewModel(MouseDeviceInfo device, WheelDirection direction)
    {
        _device = device;
        _direction = direction;
        _initializing = false;
        ResetIdleStatus();
    }

    public event EventHandler<WheelDirection>? DirectionChangeRequested;

    public MouseDeviceInfo Device => _device;

    public string DisplayName => _device.DisplayName;

    public string InstanceId => _device.InstanceId;

    public string HardwareId => _device.HardwareDisplay;

    public string RegistryPath => _device.RegistryKeyPath ?? "未找到 HID Device Parameters 注册表项";

    public string RegistryValueDisplay => _device.RegistryValueDisplay;

    public bool IsSupported => _device.IsSupported;

    public bool HasDeviceParameters => _device.HasDeviceParameters;

    public bool IsLikelyTouchpad => _device.IsLikelyTouchpad;

    public string UnsupportedReason => _device.Error ?? "该设备不支持 FlipFlopWheel。";

    public WheelDirection Direction
    {
        get => _direction;
        set
        {
            if (!SetProperty(ref _direction, value))
            {
                return;
            }

            OnPropertyChanged(nameof(IsNormal));
            OnPropertyChanged(nameof(IsReversed));

            if (!_initializing)
            {
                DirectionChangeRequested?.Invoke(this, value);
            }
        }
    }

    public bool IsNormal
    {
        get => Direction == WheelDirection.Normal;
        set
        {
            if (value)
            {
                Direction = WheelDirection.Normal;
            }
        }
    }

    public bool IsReversed
    {
        get => Direction == WheelDirection.Reversed;
        set
        {
            if (value)
            {
                Direction = WheelDirection.Reversed;
            }
        }
    }

    public bool IsActive
    {
        get => _isActive;
        set
        {
            if (SetProperty(ref _isActive, value))
            {
                OnPropertyChanged(nameof(ActivityText));
            }
        }
    }

    public string ActivityText => IsActive ? "当前活动" : "未活动";

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(CanEdit));
            }
        }
    }

    public bool CanEdit => IsSupported && !IsBusy;

    public bool NeedsReload
    {
        get => _needsReload;
        private set => SetProperty(ref _needsReload, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public DeviceStatusKind StatusKind
    {
        get => _statusKind;
        private set
        {
            if (SetProperty(ref _statusKind, value))
            {
                OnPropertyChanged(nameof(StatusBrush));
            }
        }
    }

    public Brush StatusBrush => StatusKind switch
    {
        DeviceStatusKind.Success => ResourceBrush("SuccessBrush", Colors.LightGreen),
        DeviceStatusKind.Warning => ResourceBrush("WarningBrush", Colors.Goldenrod),
        DeviceStatusKind.Error => ResourceBrush("DangerBrush", Colors.IndianRed),
        _ => ResourceBrush("TextSecondaryBrush", Colors.Gray)
    };

    public void UpdateDevice(MouseDeviceInfo device)
    {
        var wasSupported = _device.IsSupported;
        _device = device;
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(InstanceId));
        OnPropertyChanged(nameof(HardwareId));
        OnPropertyChanged(nameof(RegistryPath));
        OnPropertyChanged(nameof(RegistryValueDisplay));
        OnPropertyChanged(nameof(IsSupported));
        OnPropertyChanged(nameof(HasDeviceParameters));
        OnPropertyChanged(nameof(IsLikelyTouchpad));
        OnPropertyChanged(nameof(UnsupportedReason));
        OnPropertyChanged(nameof(CanEdit));

        if (!IsSupported)
        {
            SetStatus(UnsupportedReason, DeviceStatusKind.Error);
        }
        else if (!IsBusy && !NeedsReload && (!wasSupported || StatusKind == DeviceStatusKind.Neutral))
        {
            ResetIdleStatus();
        }
    }

    public void RefreshRegistryValue(int? value, bool hasDeviceParameters, string? deviceParametersPath)
    {
        _device = new MouseDeviceInfo
        {
            DevicePath = _device.DevicePath,
            InstanceId = _device.InstanceId,
            HardwareId = _device.HardwareId,
            DisplayName = _device.DisplayName,
            RegistryKeyPath = deviceParametersPath ?? _device.RegistryKeyPath,
            RegistryInstanceExists = _device.RegistryInstanceExists,
            HasDeviceParameters = hasDeviceParameters,
            FlipFlopWheel = value,
            IsLikelyTouchpad = _device.IsLikelyTouchpad,
            Error = _device.Error
        };

        OnPropertyChanged(nameof(RegistryPath));
        OnPropertyChanged(nameof(RegistryValueDisplay));
        OnPropertyChanged(nameof(HasDeviceParameters));
    }

    public void SetBusy(bool busy)
    {
        IsBusy = busy;
    }

    public void SetStatus(string text, DeviceStatusKind kind)
    {
        StatusText = text;
        StatusKind = kind;
    }

    public void MarkPendingReload(string message)
    {
        NeedsReload = true;
        SetStatus(message, DeviceStatusKind.Warning);
    }

    public void MarkReloaded(string message)
    {
        NeedsReload = false;
        SetStatus(message, DeviceStatusKind.Success);
    }

    public void SetDirectionWithoutRaise(WheelDirection direction)
    {
        _initializing = true;
        try
        {
            Direction = direction;
        }
        finally
        {
            _initializing = false;
        }
    }

    public void RefreshTheme()
    {
        OnPropertyChanged(nameof(StatusBrush));
    }

    public void ResetIdleStatus()
    {
        if (!IsSupported)
        {
            SetStatus(UnsupportedReason, DeviceStatusKind.Error);
            return;
        }

        var isReversed = _device.FlipFlopWheel == 1;
        var matches = _device.FlipFlopWheel is not null &&
                      (Direction == WheelDirection.Reversed) == isReversed;
        SetStatus(
            matches
                ? $"注册表当前已符合配置：{_device.RegistryValueDisplay}"
                : $"当前注册表：{_device.RegistryValueDisplay}",
            matches ? DeviceStatusKind.Success : DeviceStatusKind.Neutral);
    }

    private static Brush ResourceBrush(string key, Color fallback)
    {
        return Application.Current?.TryFindResource(key) as Brush ?? new SolidColorBrush(fallback);
    }
}
