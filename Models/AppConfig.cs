namespace WheelReverse.Models;

public sealed class AppConfig
{
    public int Version { get; set; } = 1;

    public AppTheme Theme { get; set; } = AppTheme.Light;

    /// <summary>
    /// Apply the matching profile whenever a mouse becomes the active device.
    /// </summary>
    public bool AutoApply { get; set; } = true;

    /// <summary>
    /// Restart the HID device after writing a changed value so it takes effect immediately.
    /// Windows reads FlipFlopWheel when the HID stack loads, not on every scroll event.
    /// </summary>
    public bool AutoRestart { get; set; } = true;

    public List<DeviceProfile> Profiles { get; set; } = [];
}
