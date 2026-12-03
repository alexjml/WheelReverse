using System.Text;

namespace WheelReverse.Helpers;

public static class DeviceTopology
{
    private const uint CrSuccess = 0;
    private const uint CmLocateDevNodeNormal = 0;
    private const int MaxAncestorCount = 4;

    public static IReadOnlyList<string> GetAncestorInstanceIds(string instanceId)
    {
        var ancestors = new List<string>();
        if (string.IsNullOrWhiteSpace(instanceId))
        {
            return ancestors;
        }

        try
        {
            if (NativeMethods.CM_Locate_DevNode(out var node, instanceId, CmLocateDevNodeNormal) != CrSuccess)
            {
                return ancestors;
            }

            for (var depth = 0; depth < MaxAncestorCount; depth++)
            {
                if (NativeMethods.CM_Get_Parent(out var parent, node, 0) != CrSuccess)
                {
                    break;
                }

                var parentId = GetInstanceId(parent);
                if (string.IsNullOrWhiteSpace(parentId))
                {
                    break;
                }

                ancestors.Add(parentId);
                node = parent;
            }
        }
        catch
        {
            // Device topology is optional metadata; callers fall back to name heuristics.
        }

        return ancestors;
    }

    private static string? GetInstanceId(uint deviceInstance)
    {
        var buffer = new StringBuilder(1024);
        var result = NativeMethods.CM_Get_Device_ID(
            deviceInstance,
            buffer,
            (uint)buffer.Capacity,
            0);

        return result == CrSuccess ? buffer.ToString() : null;
    }
}
