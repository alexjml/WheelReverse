using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;
using WheelReverse.Helpers;
using WheelReverse.Models;

namespace WheelReverse.Services;

public static class MouseDeviceCatalog
{
    public static IReadOnlyList<MouseDeviceInfo> Enumerate()
    {
        var devices = new List<MouseDeviceInfo>();
        var seenInstances = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var devicePath in EnumerateRawMousePaths())
        {
            if (!HidPath.TryGetInstanceId(devicePath, out var instanceId) ||
                !seenInstances.Add(instanceId))
            {
                continue;
            }

            var registryInfo = WheelRegistry.Read(instanceId);
            var hardwareId = HidPath.GetHardwareId(instanceId, registryInfo.HardwareIds);
            var productName = TryReadHidProductName(devicePath);
            var displayName = FirstNonEmpty(
                productName,
                registryInfo.FriendlyName,
                registryInfo.DeviceDescription,
                $"HID 鼠标 {hardwareId}");
            var isLikelyTouchpad = DetectIsLikelyTouchpad(
                instanceId,
                displayName,
                registryInfo.DeviceDescription,
                registryInfo.FriendlyName);

            devices.Add(new MouseDeviceInfo
            {
                DevicePath = devicePath,
                InstanceId = instanceId,
                HardwareId = hardwareId,
                DisplayName = displayName,
                RegistryKeyPath = registryInfo.DeviceParametersPath,
                RegistryInstanceExists = registryInfo.InstanceExists,
                HasDeviceParameters = registryInfo.HasDeviceParameters,
                FlipFlopWheel = registryInfo.FlipFlopWheel,
                IsLikelyTouchpad = isLikelyTouchpad,
                Error = registryInfo.Error
            });
        }

        return devices
            .OrderByDescending(device => device.IsSupported)
            .ThenBy(device => device.DisplayName, StringComparer.CurrentCultureIgnoreCase)
            .ThenBy(device => device.InstanceId, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static List<string> EnumerateRawMousePaths()
    {
        var paths = new List<string>();
        var structSize = (uint)Marshal.SizeOf<NativeMethods.RawInputDeviceList>();
        uint count = 0;

        var firstResult = NativeMethods.GetRawInputDeviceList(IntPtr.Zero, ref count, structSize);
        if (firstResult == uint.MaxValue)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error(), "枚举 Raw Input 设备失败。");
        }

        if (count == 0)
        {
            return paths;
        }

        var bufferSize = checked((int)(count * structSize));
        var buffer = Marshal.AllocHGlobal(bufferSize);
        try
        {
            var returnedCount = NativeMethods.GetRawInputDeviceList(buffer, ref count, structSize);
            if (returnedCount == uint.MaxValue)
            {
                throw new Win32Exception(Marshal.GetLastWin32Error(), "枚举 Raw Input 设备失败。");
            }

            for (var index = 0; index < returnedCount; index++)
            {
                var item = Marshal.PtrToStructure<NativeMethods.RawInputDeviceList>(
                    IntPtr.Add(buffer, checked((int)(index * structSize))));

                if (item.Type != NativeMethods.RimTypeMouse || item.Device == IntPtr.Zero)
                {
                    continue;
                }

                var path = ReadDeviceName(item.Device);
                if (!string.IsNullOrWhiteSpace(path))
                {
                    paths.Add(path);
                }
            }
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }

        return paths;
    }

    internal static string? ReadDeviceName(IntPtr device)
    {
        uint size = 0;
        _ = NativeMethods.GetRawInputDeviceInfo(device, NativeMethods.RidiDeviceName, IntPtr.Zero, ref size);
        if (size == 0)
        {
            return null;
        }

        var buffer = new StringBuilder(checked((int)size + 1));
        var capacity = (uint)buffer.Capacity;
        var result = NativeMethods.GetRawInputDeviceInfo(device, NativeMethods.RidiDeviceName, buffer, ref capacity);
        if (result == uint.MaxValue || buffer.Length == 0)
        {
            return null;
        }

        return buffer.ToString();
    }

    private static string? TryReadHidProductName(string devicePath)
    {
        try
        {
            using var handle = NativeMethods.CreateFile(
                devicePath,
                0,
                NativeMethods.FileShareRead | NativeMethods.FileShareWrite,
                IntPtr.Zero,
                NativeMethods.OpenExisting,
                0,
                IntPtr.Zero);

            if (handle.IsInvalid)
            {
                return null;
            }

            var buffer = new StringBuilder(256);
            if (!NativeMethods.HidD_GetProductString(handle.DangerousGetHandle(), buffer, 512))
            {
                return null;
            }

            return NormalizeDeviceString(buffer.ToString());
        }
        catch
        {
            return null;
        }
    }

    private static bool DetectIsLikelyTouchpad(
        string instanceId,
        string displayName,
        string? deviceDescription,
        string? friendlyName)
    {
        var label = string.Join(' ', displayName, deviceDescription, friendlyName).ToLowerInvariant();
        if (label.Contains("touchpad", StringComparison.Ordinal) ||
            label.Contains("touch pad", StringComparison.Ordinal) ||
            label.Contains("trackpad", StringComparison.Ordinal) ||
            label.Contains("hidi2c", StringComparison.Ordinal) ||
            label.Contains("触摸板", StringComparison.Ordinal) ||
            label.Contains("触控板", StringComparison.Ordinal) ||
            label.Contains("觸控板", StringComparison.Ordinal))
        {
            return true;
        }

        // Internal touchpads usually sit below an ACPI/I2C node rather than USB/Bluetooth.
        // Walk outward and stop as soon as an external bus is reached; otherwise the
        // chipset's ACPI/PCIe ancestors would make every USB mouse look internal.
        foreach (var ancestor in DeviceTopology.GetAncestorInstanceIds(instanceId))
        {
            if (ancestor.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase) ||
                ancestor.StartsWith(@"BTHENUM\", StringComparison.OrdinalIgnoreCase) ||
                ancestor.StartsWith(@"BTHLE\", StringComparison.OrdinalIgnoreCase) ||
                ancestor.StartsWith(@"ROOT\", StringComparison.OrdinalIgnoreCase) ||
                ancestor.StartsWith(@"SWD\", StringComparison.OrdinalIgnoreCase) ||
                ancestor.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            if (ancestor.StartsWith(@"ACPI\", StringComparison.OrdinalIgnoreCase) &&
                !ancestor.Contains("PNP0F", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            if (ancestor.Contains("I2C", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static string? NormalizeDeviceString(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var cleaned = new string(value.Where(character => !char.IsControl(character)).ToArray()).Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (var value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value.Trim();
            }
        }

        return "未知 HID 鼠标";
    }
}
