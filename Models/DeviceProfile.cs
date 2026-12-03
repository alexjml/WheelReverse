namespace WheelReverse.Models;

public sealed class DeviceProfile
{
    public string InstanceId { get; set; } = string.Empty;

    public string HardwareId { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public WheelDirection Direction { get; set; } = WheelDirection.Normal;
}
