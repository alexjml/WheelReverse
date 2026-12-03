using System.Text.RegularExpressions;

namespace WheelReverse.Helpers;

public static class HidPath
{
    private static readonly Regex VidPidRegex = new(
        @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Converts a Raw Input device name such as
    /// \\?\HID#VID_0461&PID_4E54#6&10628D75&0&0000#{884b96c3-...}
    /// into a PnP instance id: HID\VID_0461&PID_4E54\6&10628D75&0&0000.
    /// </summary>
    public static bool TryGetInstanceId(string? devicePath, out string instanceId)
    {
        instanceId = string.Empty;

        if (string.IsNullOrWhiteSpace(devicePath))
        {
            return false;
        }

        var path = devicePath.Trim();
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            path = path[4..];
        }
        else if (path.StartsWith(@"\??\", StringComparison.Ordinal))
        {
            path = path[4..];
        }

        char[] separators = path.Contains('#') ? ['#'] : ['\\'];
        var parts = path.Split(separators, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !parts[0].Equals("HID", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        var count = parts.Length;
        if (count > 0 && parts[count - 1].StartsWith('{') && parts[count - 1].EndsWith('}'))
        {
            count--;
        }

        if (count < 3)
        {
            return false;
        }

        instanceId = string.Join('\\', parts.Take(count)).ToUpperInvariant();
        return true;
    }

    public static string GetHardwareKey(string instanceId)
    {
        var parts = instanceId.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 ? parts[1].ToUpperInvariant() : instanceId.ToUpperInvariant();
    }

    public static string GetHardwareId(string instanceId, IEnumerable<string>? registryHardwareIds = null)
    {
        if (registryHardwareIds is not null)
        {
            foreach (var hardwareId in registryHardwareIds)
            {
                var match = VidPidRegex.Match(hardwareId);
                if (match.Success)
                {
                    return $"VID_{match.Groups[1].Value}&PID_{match.Groups[2].Value}".ToUpperInvariant();
                }
            }
        }

        var instanceMatch = VidPidRegex.Match(instanceId);
        if (instanceMatch.Success)
        {
            return $"VID_{instanceMatch.Groups[1].Value}&PID_{instanceMatch.Groups[2].Value}".ToUpperInvariant();
        }

        return GetHardwareKey(instanceId);
    }
}
