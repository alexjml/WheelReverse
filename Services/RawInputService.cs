using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using WheelReverse.Helpers;

namespace WheelReverse.Services;

public sealed class MouseActivityEventArgs(string devicePath, string instanceId) : EventArgs
{
    public string DevicePath { get; } = devicePath;

    public string InstanceId { get; } = instanceId;
}

/// <summary>
/// Uses a message-only window and RIDEV_INPUTSINK so mouse activity is visible
/// while WheelReverse is in the background. Raw Input never modifies or blocks input.
/// </summary>
public sealed class RawInputService : IDisposable
{
    private readonly Dictionary<IntPtr, string?> _deviceNameCache = [];
    private RawInputWindow? _window;
    private bool _started;
    private bool _deviceNotificationsEnabled;
    private string? _lastInstanceId;
    private long _lastActivityTick;
    private long _lastUnidentifiedActivityTick;

    public event EventHandler<MouseActivityEventArgs>? MouseActivity;

    /// <summary>
    /// Mouse-class input with hDevice == NULL. Precision touchpads commonly report
    /// activity this way after Windows has translated their HID reports.
    /// </summary>
    public event EventHandler? UnidentifiedMouseActivity;

    public event EventHandler? DevicesChanged;

    public bool DeviceNotificationsEnabled => _deviceNotificationsEnabled;

    public void Start()
    {
        if (_started)
        {
            return;
        }

        _window = new RawInputWindow(this);
        _window.CreateHandle(new CreateParams
        {
            Caption = "WheelReverse.RawInput",
            Parent = new IntPtr(-3), // HWND_MESSAGE
            Style = 0,
            ExStyle = 0
        });

        var device = new NativeMethods.RawInputDevice
        {
            UsagePage = 0x01,
            Usage = 0x02,
            Flags = NativeMethods.RidevInputSink | NativeMethods.RidevDevNotify,
            Target = _window.Handle
        };

        if (!NativeMethods.RegisterRawInputDevices([device], 1, (uint)Marshal.SizeOf<NativeMethods.RawInputDevice>()))
        {
            device.Flags = NativeMethods.RidevInputSink;
            if (!NativeMethods.RegisterRawInputDevices([device], 1, (uint)Marshal.SizeOf<NativeMethods.RawInputDevice>()))
            {
                _window.DestroyHandle();
                _window = null;
                throw new Win32Exception(Marshal.GetLastWin32Error(), "注册 Raw Input 鼠标监听失败。");
            }

            _deviceNotificationsEnabled = false;
        }
        else
        {
            _deviceNotificationsEnabled = true;
        }

        _started = true;
    }

    public void Dispose()
    {
        if (!_started)
        {
            return;
        }

        try
        {
            var remove = new NativeMethods.RawInputDevice
            {
                UsagePage = 0x01,
                Usage = 0x02,
                Flags = NativeMethods.RidevRemove,
                Target = IntPtr.Zero
            };
            _ = NativeMethods.RegisterRawInputDevices([remove], 1, (uint)Marshal.SizeOf<NativeMethods.RawInputDevice>());
        }
        catch
        {
            // Best effort during shutdown.
        }

        _window?.DestroyHandle();
        _window = null;
        _deviceNameCache.Clear();
        _started = false;
    }

    private void HandleRawInput(IntPtr rawInputHandle)
    {
        uint size = 0;
        uint headerSize = (uint)Marshal.SizeOf<NativeMethods.RawInputHeader>();
        _ = NativeMethods.GetRawInputData(
            rawInputHandle,
            NativeMethods.RidInput,
            IntPtr.Zero,
            ref size,
            headerSize);

        if (size == 0 || size > 4096)
        {
            return;
        }

        var buffer = Marshal.AllocHGlobal(checked((int)size));
        try
        {
            var read = NativeMethods.GetRawInputData(
                rawInputHandle,
                NativeMethods.RidInput,
                buffer,
                ref size,
                headerSize);

            if (read == uint.MaxValue || read == 0)
            {
                return;
            }

            var header = Marshal.PtrToStructure<NativeMethods.RawInputHeader>(buffer);
            if (header.Type != NativeMethods.RimTypeMouse)
            {
                return;
            }

            if (header.Device == IntPtr.Zero)
            {
                var unknownNow = Environment.TickCount64;
                if (unknownNow - _lastActivityTick < 80 ||
                    unknownNow - _lastUnidentifiedActivityTick < 200)
                {
                    return;
                }

                _lastUnidentifiedActivityTick = unknownNow;
                UnidentifiedMouseActivity?.Invoke(this, EventArgs.Empty);
                return;
            }

            if (!_deviceNameCache.TryGetValue(header.Device, out var devicePath))
            {
                devicePath = MouseDeviceCatalog.ReadDeviceName(header.Device);
                _deviceNameCache[header.Device] = devicePath;
            }

            if (string.IsNullOrWhiteSpace(devicePath) ||
                !HidPath.TryGetInstanceId(devicePath, out var instanceId))
            {
                return;
            }

            var now = Environment.TickCount64;
            var sameDevice = instanceId.Equals(_lastInstanceId, StringComparison.OrdinalIgnoreCase);
            if (sameDevice && now - _lastActivityTick < 32)
            {
                return;
            }

            _lastInstanceId = instanceId;
            _lastActivityTick = now;
            MouseActivity?.Invoke(this, new MouseActivityEventArgs(devicePath, instanceId));
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private void HandleDeviceChange()
    {
        _deviceNameCache.Clear();
        DevicesChanged?.Invoke(this, EventArgs.Empty);
    }

    private sealed class RawInputWindow(RawInputService owner) : NativeWindow
    {
        protected override void WndProc(ref Message message)
        {
            if (message.Msg == NativeMethods.WmInput)
            {
                owner.HandleRawInput(message.LParam);
            }
            else if (message.Msg == NativeMethods.WmInputDeviceChange)
            {
                owner.HandleDeviceChange();
            }

            base.WndProc(ref message);
        }
    }
}
