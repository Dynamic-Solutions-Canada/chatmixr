using System.Runtime.InteropServices;

namespace ChatMixr.Services;

/// <summary>
/// Reads a device's state from Windows' device tree (the Configuration Manager), the same state Device
/// Manager shows with its warning icons. Read-only: nothing here starts, stops or changes a device.
/// </summary>
internal static class DeviceNodes
{
    private const int CR_SUCCESS = 0;
    private const uint CM_LOCATE_DEVNODE_NORMAL = 0;
    private const uint DN_HAS_PROBLEM = 0x00000400;

    /// <summary>
    /// The device's Windows problem code: 0 when it runs, for example 10 when it "cannot start", and
    /// null when no installed device has that instance id (it was uninstalled).
    /// </summary>
    /// <param name="instanceId">A device instance id, for example "ROOT\MEDIA\0001".</param>
    public static int? ProblemOf(string instanceId)
    {
        if (CM_Locate_DevNodeW(out uint devInst, instanceId, CM_LOCATE_DEVNODE_NORMAL) != CR_SUCCESS)
        {
            return null;
        }

        if (CM_Get_DevNode_Status(out uint status, out uint problem, devInst, 0) != CR_SUCCESS)
        {
            return null;
        }

        return (status & DN_HAS_PROBLEM) != 0 ? (int)problem : 0;
    }

    [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode)]
    private static extern int CM_Locate_DevNodeW(out uint devInst, string deviceId, uint flags);

    [DllImport("cfgmgr32.dll")]
    private static extern int CM_Get_DevNode_Status(out uint status, out uint problemNumber, uint devInst, uint flags);
}
