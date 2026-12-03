namespace WheelReverse.Models;

public sealed class MouseDeviceInfo
{
    public required string DevicePath { get; init; }

    public required string InstanceId { get; init; }

    public required string HardwareId { get; init; }

    public required string DisplayName { get; init; }

    public string? RegistryKeyPath { get; init; }

    public bool RegistryInstanceExists { get; init; }

    public bool HasDeviceParameters { get; init; }

    public int? FlipFlopWheel { get; init; }

    public bool IsLikelyTouchpad { get; init; }

    public string? Error { get; init; }

    public bool IsSupported => RegistryInstanceExists;

    public string HardwareDisplay
    {
        get
        {
            if (string.IsNullOrWhiteSpace(HardwareId))
            {
                return InstanceId;
            }

            return HardwareId;
        }
    }

    public string RegistryValueDisplay
    {
        get
        {
            if (!HasDeviceParameters)
            {
                return "尚未创建设置值";
            }

            return FlipFlopWheel switch
            {
                1 => "FlipFlopWheel = 1（反向）",
                0 => "FlipFlopWheel = 0（标准）",
                _ => "FlipFlopWheel = 未设置"
            };
        }
    }
}
