using System.Security.Principal;
using System.Text;
using WheelReverse.Helpers;

namespace WheelReverse.Services;

public static class DiagnosticReport
{
    public static string Write(string? outputPath = null)
    {
        var path = string.IsNullOrWhiteSpace(outputPath)
            ? Path.Combine(Path.GetTempPath(), "WheelReverse-diagnose.txt")
            : Path.GetFullPath(outputPath);

        var report = Build();
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? Directory.GetCurrentDirectory());
        File.WriteAllText(path, report, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        return path;
    }

    private static string Build()
    {
        var builder = new StringBuilder();
        builder.AppendLine("WheelReverse 诊断报告");
        builder.AppendLine("========================");
        builder.AppendLine($"时间: {DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}");
        builder.AppendLine($"进程: {Environment.ProcessPath}");
        builder.AppendLine($"系统: {Environment.OSVersion}");
        builder.AppendLine($"管理员: {IsElevated()}");
        builder.AppendLine();

        ConfigStore? store = null;
        try
        {
            store = new ConfigStore();
            builder.AppendLine($"配置目录: {store.DirectoryPath}");
            builder.AppendLine($"配置文件: {store.FilePath}");
            if (!string.IsNullOrWhiteSpace(store.LoadWarning))
            {
                builder.AppendLine($"配置警告: {store.LoadWarning}");
            }

            builder.AppendLine($"主题: {store.Config.Theme}");
            builder.AppendLine($"自动应用: {store.Config.AutoApply}");
            builder.AppendLine($"自动重载: {store.Config.AutoRestart}");
            builder.AppendLine();
            builder.AppendLine("配置表中的设备:");
            if (store.Config.Profiles.Count == 0)
            {
                builder.AppendLine("  (空)");
            }
            else
            {
                foreach (var profile in store.Config.Profiles)
                {
                    builder.AppendLine(
                        $"  - {profile.DisplayName} | {profile.Direction} | {profile.HardwareId} | {profile.InstanceId}");
                }
            }
        }
        catch (Exception ex)
        {
            builder.AppendLine($"读取配置失败: {ex}");
        }

        builder.AppendLine();
        builder.AppendLine("当前 Raw Input 鼠标设备:");
        try
        {
            var devices = MouseDeviceCatalog.Enumerate();
            if (devices.Count == 0)
            {
                builder.AppendLine("  (未发现 HID 鼠标)");
            }

            foreach (var device in devices)
            {
                builder.AppendLine($"  - 名称: {device.DisplayName}");
                builder.AppendLine($"    VID/PID: {device.HardwareId}");
                builder.AppendLine($"    实例 ID: {device.InstanceId}");
                builder.AppendLine($"    Raw path: {device.DevicePath}");
                builder.AppendLine($"    注册表: {device.RegistryKeyPath ?? "(未找到)"}");
                builder.AppendLine($"    FlipFlopWheel: {(device.FlipFlopWheel?.ToString() ?? "(未设置)")}");
                builder.AppendLine($"    识别为触控板: {device.IsLikelyTouchpad}");
                var ancestors = DeviceTopology.GetAncestorInstanceIds(device.InstanceId);
                if (ancestors.Count > 0)
                {
                    builder.AppendLine($"    父设备链: {string.Join(" -> ", ancestors)}");
                }
                builder.AppendLine($"    支持: {device.IsSupported}");
                if (!string.IsNullOrWhiteSpace(device.Error))
                {
                    builder.AppendLine($"    错误: {device.Error}");
                }
            }
        }
        catch (Exception ex)
        {
            builder.AppendLine($"枚举设备失败: {ex}");
        }

        builder.AppendLine();
        builder.AppendLine("路径解析自检:");
        const string sample = @"\\?\HID#VID_0461&PID_4E54#6&10628D75&0&0000#{884b96c3-56ef-11d1-bc8c-00a0c91405dd}";
        builder.AppendLine($"  输入: {sample}");
        if (HidPath.TryGetInstanceId(sample, out var parsed))
        {
            builder.AppendLine($"  实例: {parsed}");
            builder.AppendLine($"  硬件: {HidPath.GetHardwareId(parsed)}");
        }
        else
        {
            builder.AppendLine("  解析失败");
        }

        return builder.ToString();
    }

    private static bool IsElevated()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
