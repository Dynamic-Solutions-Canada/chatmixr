using System.ComponentModel;
using System.Diagnostics;
using System.Text.RegularExpressions;
using ChatMixr.Models;

namespace ChatMixr.Services;

/// <summary>How a repair attempt ended.</summary>
public enum CableRepairOutcome
{
    /// <summary>The cable's driver runs again; the warning clears on the engine's next scan.</summary>
    Fixed,

    /// <summary>The driver was restarted but still reports a problem, or Windows wants a PC restart first.</summary>
    StillBroken,

    /// <summary>The user said no to Windows' administrator prompt; nothing changed.</summary>
    Cancelled,

    /// <summary>The restart couldn't be run at all.</summary>
    Failed,
}

/// <summary>
/// Repairs a VB-Cable whose driver Windows couldn't start, by restarting that one device with Windows'
/// own device tool (<c>pnputil /restart-device</c>), the same as disabling and enabling it in Device
/// Manager; a device someone disabled (problem code 22) is enabled instead (<c>/enable-device</c>).
/// The restart cleared problem code 10 after a Windows update on the development PC (2026-12-17). It needs administrator
/// rights, so Windows asks first. It never installs, removes or runs anything of VB-Cable's own:
/// VB-Cable's licence keeps its installer out of other apps.
/// <para>
/// One attempt at a time; the state is shared so the popup and the Chat apps page show the same thing.
/// Call from the UI thread.
/// </para>
/// </summary>
internal static class CableRepair
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    /// <summary>Win32 ERROR_CANCELLED: the user declined the administrator prompt.</summary>
    private const int ErrorCancelled = 1223;

    /// <summary>pnputil's exit code when the device will only restart with the PC (ERROR_SUCCESS_REBOOT_REQUIRED).</summary>
    private const int RebootRequired = 3010;

    /// <summary>
    /// Only a software device's instance id is ever passed on: "ROOT\MEDIA\0001" and the like. It
    /// comes from Windows' own endpoint property, but it ends up on an elevated command line.
    /// </summary>
    private static readonly Regex SafeInstanceId = new(@"^(ROOT|SWD)\\[A-Za-z0-9_.&\-]+(\\[A-Za-z0-9_.&\-{}]+)*$", RegexOptions.CultureInvariant);

    /// <summary>True while a repair runs (the button shows it and does nothing more).</summary>
    public static bool Running { get; private set; }

    /// <summary>How the last attempt on the current fault ended, or null when none was made.</summary>
    public static CableRepairOutcome? LastOutcome { get; private set; }

    /// <summary>Raised on the UI thread when <see cref="Running"/> or <see cref="LastOutcome"/> changes.</summary>
    public static event Action? Changed;

    /// <summary>Forget the last outcome once the fault is gone, so a later fault starts clean.</summary>
    public static void OnSnapshotChanged(MixSnapshot snapshot)
    {
        if (snapshot.CableFault == null && LastOutcome != null && !Running)
        {
            LastOutcome = null;
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Restart the broken cable's device, after Windows' administrator prompt, then check whether its
    /// driver runs. Does nothing while an attempt is already running.
    /// </summary>
    public static async Task RunAsync(CableFault fault)
    {
        if (Running)
        {
            return;
        }

        Running = true;
        Changed?.Invoke();
        try
        {
            LastOutcome = await RestartDeviceAsync(fault.AdapterDevice, fault.IsDisabled);
            Logger.Info("VB-Cable repair of {Adapter}: {Outcome}", fault.AdapterDevice, LastOutcome);
        }
        finally
        {
            Running = false;
            Changed?.Invoke();
        }
    }

    /// <summary>Run the elevated restart (or enable, for a disabled device) and read the device's state afterwards.</summary>
    private static async Task<CableRepairOutcome> RestartDeviceAsync(string instanceId, bool enable)
    {
        if (!SafeInstanceId.IsMatch(instanceId))
        {
            Logger.Warn("Not repairing {Adapter}: not a software device's id", instanceId);
            return CableRepairOutcome.Failed;
        }

        // By full path, so an elevated launch never finds a pnputil.exe anywhere but Windows' own folder.
        string pnputil = Path.Combine(Environment.SystemDirectory, "pnputil.exe");
        string verb = enable ? "/enable-device" : "/restart-device";
        var start = new ProcessStartInfo(pnputil, $"{verb} \"{instanceId}\"")
        {
            UseShellExecute = true,   // needed for the "runas" verb, which brings up the prompt
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };

        int exitCode;
        try
        {
            using var process = Process.Start(start);
            if (process == null)
            {
                return CableRepairOutcome.Failed;
            }

            await process.WaitForExitAsync();
            exitCode = process.ExitCode;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorCancelled)
        {
            return CableRepairOutcome.Cancelled;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            Logger.Warn(ex, "Couldn't run the VB-Cable repair");
            return CableRepairOutcome.Failed;
        }

        if (exitCode == RebootRequired)
        {
            return CableRepairOutcome.StillBroken;
        }

        // The driver can take a moment to come up after the restart returns.
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (DeviceNodes.ProblemOf(instanceId) == 0)
            {
                return CableRepairOutcome.Fixed;
            }

            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        Logger.Info("pnputil exited with {Code}; {Adapter} still reports a problem", exitCode, instanceId);
        return CableRepairOutcome.StillBroken;
    }
}
