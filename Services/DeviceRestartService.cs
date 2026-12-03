using System.Diagnostics;

namespace WheelReverse.Services;

public sealed class DeviceRestartResult
{
    public bool Success { get; init; }

    public string? Error { get; init; }
}

/// <summary>
/// Restarts one PnP device node with pnputil. This makes the HID stack re-read
/// Device Parameters\FlipFlopWheel. Requires administrator rights.
/// </summary>
public sealed class DeviceRestartService
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public async Task<DeviceRestartResult> RestartAsync(string instanceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(instanceId) ||
            !instanceId.StartsWith(@"HID\", StringComparison.OrdinalIgnoreCase))
        {
            return new DeviceRestartResult
            {
                Success = false,
                Error = "设备实例 ID 不是有效的 HID 设备路径。"
            };
        }

        var pnputil = Path.Combine(Environment.SystemDirectory, "pnputil.exe");
        if (!File.Exists(pnputil))
        {
            return new DeviceRestartResult
            {
                Success = false,
                Error = "系统中没有找到 pnputil.exe，请手动在设备管理器中禁用并启用该鼠标。"
            };
        }

        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = pnputil,
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden
            };
            startInfo.ArgumentList.Add("/restart-device");
            startInfo.ArgumentList.Add(instanceId);

            using var process = Process.Start(startInfo);
            if (process is null)
            {
                return new DeviceRestartResult
                {
                    Success = false,
                    Error = "无法启动 pnputil.exe。"
                };
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));

            try
            {
                await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    process.Kill(entireProcessTree: true);
                }
                catch
                {
                    // Ignore cleanup failures.
                }

                return new DeviceRestartResult
                {
                    Success = false,
                    Error = "重新加载设备超时。请重新插拔鼠标，或在设备管理器中禁用后再启用。"
                };
            }

            if (process.ExitCode != 0)
            {
                return new DeviceRestartResult
                {
                    Success = false,
                    Error = $"pnputil 返回代码 {process.ExitCode}。请确认程序以管理员身份运行，或手动重新插拔鼠标。"
                };
            }

            return new DeviceRestartResult { Success = true };
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return new DeviceRestartResult
            {
                Success = false,
                Error = $"无法重新加载设备：{ex.Message}"
            };
        }
        finally
        {
            _gate.Release();
        }
    }
}
