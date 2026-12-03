using System.Security;
using Microsoft.Win32;
using WheelReverse.Helpers;
using WheelReverse.Models;

namespace WheelReverse.Services;

public sealed class WheelRegistryInfo
{
    public required string RequestedInstanceId { get; init; }

    public string? ResolvedInstanceId { get; init; }

    public bool InstanceExists { get; init; }

    public string? DeviceParametersPath { get; init; }

    public bool HasDeviceParameters { get; init; }

    public int? FlipFlopWheel { get; init; }

    public string? DeviceDescription { get; init; }

    public string? FriendlyName { get; init; }

    public string[] HardwareIds { get; init; } = [];

    public string? ContainerId { get; init; }

    public string? Error { get; init; }
}

public sealed class WheelWriteResult
{
    public bool Success { get; init; }

    public string? DeviceParametersPath { get; init; }

    public string? Error { get; init; }
}

public static class WheelRegistry
{
    private const string EnumPath = @"SYSTEM\CurrentControlSet\Enum";
    private const string HidEnumPath = @"SYSTEM\CurrentControlSet\Enum\HID";

    public static WheelRegistryInfo Read(string instanceId)
    {
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            var resolvedInstanceId = ResolveInstanceId(baseKey, instanceId);
            if (resolvedInstanceId is null)
            {
                return new WheelRegistryInfo
                {
                    RequestedInstanceId = instanceId,
                    InstanceExists = false,
                    Error = "没有找到对应的 HID 设备注册表项。"
                };
            }

            using var instanceKey = baseKey.OpenSubKey($@"{EnumPath}\{resolvedInstanceId}", writable: false);
            if (instanceKey is null)
            {
                return new WheelRegistryInfo
                {
                    RequestedInstanceId = instanceId,
                    ResolvedInstanceId = resolvedInstanceId,
                    InstanceExists = false,
                    Error = "无法打开 HID 设备注册表项。"
                };
            }

            var deviceDescription = CleanIndirectString(instanceKey.GetValue("DeviceDesc") as string);
            var friendlyName = instanceKey.GetValue("FriendlyName") as string;
            var hardwareIds = ReadStringArray(instanceKey, "HardwareID");
            var containerId = instanceKey.GetValue("ContainerID") as string;

            using var deviceParametersKey = instanceKey.OpenSubKey("Device Parameters", writable: false);
            int? flipFlopWheel = null;
            if (deviceParametersKey?.GetValue("FlipFlopWheel") is { } rawValue)
            {
                try
                {
                    flipFlopWheel = Convert.ToInt32(rawValue);
                }
                catch (Exception ex) when (ex is FormatException or InvalidCastException or OverflowException)
                {
                    flipFlopWheel = null;
                }
            }

            var deviceParametersPath = deviceParametersKey?.Name
                ?? $@"HKEY_LOCAL_MACHINE\{EnumPath}\{resolvedInstanceId}\Device Parameters";

            return new WheelRegistryInfo
            {
                RequestedInstanceId = instanceId,
                ResolvedInstanceId = resolvedInstanceId,
                InstanceExists = true,
                DeviceParametersPath = deviceParametersPath,
                HasDeviceParameters = deviceParametersKey is not null,
                FlipFlopWheel = flipFlopWheel,
                DeviceDescription = deviceDescription,
                FriendlyName = friendlyName,
                HardwareIds = hardwareIds,
                ContainerId = containerId
            };
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return new WheelRegistryInfo
            {
                RequestedInstanceId = instanceId,
                InstanceExists = false,
                Error = $"读取注册表失败：{ex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new WheelRegistryInfo
            {
                RequestedInstanceId = instanceId,
                InstanceExists = false,
                Error = $"读取设备信息失败：{ex.Message}"
            };
        }
    }

    public static WheelWriteResult Write(string instanceId, WheelDirection direction)
    {
        var value = direction == WheelDirection.Reversed ? 1 : 0;

        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64);
            var resolvedInstanceId = ResolveInstanceId(baseKey, instanceId);
            if (resolvedInstanceId is null)
            {
                return new WheelWriteResult
                {
                    Success = false,
                    Error = "没有找到对应的 HID 设备注册表项，无法写入 FlipFlopWheel。"
                };
            }

            using var instanceKey = baseKey.OpenSubKey($@"{EnumPath}\{resolvedInstanceId}", writable: true);
            if (instanceKey is null)
            {
                return new WheelWriteResult
                {
                    Success = false,
                    Error = "无法打开设备注册表项，请以管理员身份运行。"
                };
            }

            using var deviceParametersKey = instanceKey.CreateSubKey("Device Parameters", writable: true);
            if (deviceParametersKey is null)
            {
                return new WheelWriteResult
                {
                    Success = false,
                    Error = "无法创建 Device Parameters 注册表项。"
                };
            }

            deviceParametersKey.SetValue("FlipFlopWheel", value, RegistryValueKind.DWord);
            var readBack = deviceParametersKey.GetValue("FlipFlopWheel");
            if (readBack is null || Convert.ToInt32(readBack) != value)
            {
                return new WheelWriteResult
                {
                    Success = false,
                    DeviceParametersPath = deviceParametersKey.Name,
                    Error = "写入后回读的值不一致。"
                };
            }

            return new WheelWriteResult
            {
                Success = true,
                DeviceParametersPath = deviceParametersKey.Name
            };
        }
        catch (UnauthorizedAccessException)
        {
            return new WheelWriteResult
            {
                Success = false,
                Error = "写入 HKLM 注册表被拒绝，请以管理员身份运行 WheelReverse。"
            };
        }
        catch (SecurityException ex)
        {
            return new WheelWriteResult
            {
                Success = false,
                Error = $"没有足够的注册表权限：{ex.Message}"
            };
        }
        catch (IOException ex)
        {
            return new WheelWriteResult
            {
                Success = false,
                Error = $"写入注册表失败：{ex.Message}"
            };
        }
        catch (Exception ex)
        {
            return new WheelWriteResult
            {
                Success = false,
                Error = $"写入 FlipFlopWheel 失败：{ex.Message}"
            };
        }
    }

    private static string? ResolveInstanceId(RegistryKey baseKey, string instanceId)
    {
        var normalized = instanceId.Trim().TrimStart('\\');
        using (var exact = baseKey.OpenSubKey($@"{EnumPath}\{normalized}", writable: false))
        {
            if (exact is not null)
            {
                return normalized;
            }
        }

        var parts = normalized.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !parts[0].Equals("HID", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var hardwareKey = parts[1];
        var instanceLeaf = parts[^1];

        using var hidRoot = baseKey.OpenSubKey(HidEnumPath, writable: false);
        if (hidRoot is null)
        {
            return null;
        }

        using (var hardwareRoot = hidRoot.OpenSubKey(hardwareKey, writable: false))
        {
            var directMatch = FindInstanceLeaf(hardwareRoot, instanceLeaf);
            if (directMatch is not null)
            {
                return $@"HID\{directMatch}";
            }
        }

        string? uniqueMatch = null;
        foreach (var candidateHardware in hidRoot.GetSubKeyNames())
        {
            using var candidateRoot = hidRoot.OpenSubKey(candidateHardware, writable: false);
            var match = FindInstanceLeaf(candidateRoot, instanceLeaf);
            if (match is null)
            {
                continue;
            }

            if (uniqueMatch is not null)
            {
                // Do not risk targeting the wrong device when the instance leaf is ambiguous.
                return null;
            }

            uniqueMatch = $@"HID\{match}";
        }

        return uniqueMatch;
    }

    private static string? FindInstanceLeaf(RegistryKey? hardwareKey, string instanceLeaf)
    {
        if (hardwareKey is null)
        {
            return null;
        }

        string? fallback = null;
        foreach (var childName in hardwareKey.GetSubKeyNames())
        {
            if (!childName.Equals(instanceLeaf, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var candidate = $"{hardwareKey.Name.Split('\\').Last()}\\{childName}";
            using var deviceParameters = hardwareKey.OpenSubKey($@"{childName}\Device Parameters", writable: false);
            if (deviceParameters is not null)
            {
                return candidate;
            }

            fallback ??= candidate;
        }

        return fallback;
    }

    private static string[] ReadStringArray(RegistryKey key, string valueName)
    {
        var value = key.GetValue(valueName);
        return value switch
        {
            string[] array => array,
            string single when !string.IsNullOrWhiteSpace(single) => [single],
            _ => []
        };
    }

    private static string? CleanIndirectString(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var trimmed = value.Trim();
        var semicolon = trimmed.LastIndexOf(';');
        if (trimmed.StartsWith('@'))
        {
            return semicolon >= 0 && semicolon + 1 < trimmed.Length
                ? trimmed[(semicolon + 1)..].Trim()
                : null;
        }

        return trimmed;
    }
}
