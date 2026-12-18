namespace ChatMixr.Models;

/// <summary>A virtual cable whose driver Windows could not start, so in-game voice chat has nowhere to go.</summary>
/// <param name="AdapterDevice">The Windows device instance id of the cable's audio adapter, for example "ROOT\MEDIA\0001".</param>
/// <param name="ProblemCode">Windows' device problem code for that adapter (10: the device cannot start).</param>
public sealed record CableFault(string AdapterDevice, int ProblemCode)
{
    /// <summary>Windows' CM_PROB_DISABLED: someone turned the device off (Device Manager's Disable device).</summary>
    public const int Disabled = 22;

    /// <summary>True when the device was turned off rather than failing: Repair enables it instead of restarting it.</summary>
    public bool IsDisabled => ProblemCode == Disabled;
}

/// <summary>A playback endpoint that isn't active, with the state of its audio adapter.</summary>
/// <param name="Endpoint">The endpoint as the pairing rules see it.</param>
/// <param name="AdapterProblem">
/// The adapter's Windows problem code: 0 when it runs, a code when it is installed but failing, and null
/// when it isn't installed any more (or its id is unknown).
/// </param>
public sealed record AbsentEndpoint(AudioEndpoint Endpoint, int? AdapterProblem);

/// <summary>
/// Tells a broken virtual cable from one that was never installed or was uninstalled. When VB-Cable's
/// driver fails to start (after a Windows update, for example), its endpoints stay in Windows' list but
/// aren't active, so ChatMixr finds no cable; without this it would look exactly like no cable at all.
/// </summary>
public static class CableHealth
{
    /// <summary>
    /// True for a playback endpoint that could be the cable: virtual, and named as ChatMixr names it or
    /// as VB-Cable does. The caller reads the device tree only for these.
    /// </summary>
    public static bool IsCandidate(AudioEndpoint endpoint) =>
        ChatDevicePairing.IsVirtual(endpoint)
        && ChatDevicePairing.Preference(endpoint) > 0
        && endpoint.AdapterDevice != null;

    /// <summary>
    /// The broken cable, or null. Only when no cable works now: a cable's playback endpoint (one
    /// ChatMixr named, or VB-Cable's own "CABLE Input") is present but not active, on a software
    /// adapter that is installed and reports a problem. An uninstalled cable leaves endpoints behind
    /// too, but its adapter is gone, so it is not called broken.
    /// </summary>
    /// <param name="cableWorking">True when an active cable was found this scan.</param>
    /// <param name="absent">Playback endpoints Windows lists as not present or unplugged.</param>
    public static CableFault? Find(bool cableWorking, IEnumerable<AbsentEndpoint> absent)
    {
        if (cableWorking)
        {
            return null;
        }

        var broken = absent
            .Where(a => IsCandidate(a.Endpoint) && a.AdapterProblem is > 0)
            .OrderByDescending(a => ChatDevicePairing.Preference(a.Endpoint))
            .FirstOrDefault();
        return broken == null ? null : new CableFault(broken.Endpoint.AdapterDevice!, broken.AdapterProblem!.Value);
    }
}

/// <summary>
/// Holds a cable fault back until it is seen on <see cref="ScansToConfirm"/> scans in a row, so a
/// driver that is just restarting (Windows briefly lists the endpoints as absent) never lights the
/// tray. A scan without the fault clears it at once. Not thread-safe: the engine's audio thread calls it.
/// </summary>
public sealed class CableFaultWatch
{
    /// <summary>Scans in a row a fault must be seen on before it is reported (scans are about three seconds apart).</summary>
    public const int ScansToConfirm = 2;

    private int _seen;

    /// <summary>The fault to report now.</summary>
    public CableFault? Current { get; private set; }

    /// <summary>Record one scan's finding; returns true when <see cref="Current"/> changed.</summary>
    public bool Update(CableFault? found)
    {
        var before = Current;
        if (found == null)
        {
            _seen = 0;
            Current = null;
        }
        else
        {
            _seen = Math.Min(_seen + 1, ScansToConfirm);
            if (_seen >= ScansToConfirm)
            {
                Current = found;
            }
        }

        return before != Current;
    }
}
