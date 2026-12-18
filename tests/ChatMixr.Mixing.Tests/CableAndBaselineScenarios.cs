// A broken virtual cable told apart from a missing one, the hold before it is reported, and the
// baseline changes the tracker reports for the log.
using ChatMixr.Models;
using static ChatMixr.Mixing.Tests.Checks;

namespace ChatMixr.Mixing.Tests;

/// <summary>The cable health and baseline log scenarios, listed in Program.cs with the rest.</summary>
internal static class CableAndBaselineScenarios
{
    private const string CableAdapter = @"ROOT\MEDIA\0001";

    /// <summary>A cable whose endpoints are absent while its adapter reports a problem is broken; anything else is not.</summary>
    public static void BrokenCableIsFound()
    {
        var ours = Absent("ChatMixr Voice Chat", CableAdapter, problem: 10);
        Check(CableHealth.Find(cableWorking: false, [ours]) == new CableFault(CableAdapter, 10), "a named cable whose driver can't start is broken");
        Check(CableHealth.Find(cableWorking: true, [ours]) == null, "nothing is broken while a cable works");

        var stock = Absent("CABLE Input", CableAdapter, problem: 10);
        Check(CableHealth.Find(false, [stock]) is { ProblemCode: 10 }, "VB-Cable's own name counts too");
        Check(CableHealth.Find(false, [Absent("CABLE Input", CableAdapter, problem: CableFault.Disabled)]) is { IsDisabled: true },
            "a cable turned off in Device Manager is a fault too, marked so Repair enables it");

        Check(CableHealth.Find(false, [Absent("ChatMixr Voice Chat", CableAdapter, problem: null)]) == null,
            "an uninstalled cable leaves endpoints behind but no adapter: that is no cable, not a broken one");
        Check(CableHealth.Find(false, [Absent("ChatMixr Voice Chat", CableAdapter, problem: 0)]) == null,
            "an adapter that runs is not a fault (the endpoint is just on its way back)");
        Check(CableHealth.Find(false, [Absent("CABLE In 16ch", CableAdapter, problem: 10)]) == null,
            "the 16-channel twin alone isn't the cable ChatMixr uses");

        var headset = new AbsentEndpoint(
            new AudioEndpoint("{0.0.0.00000000}.{headset}", "Headphones", "Arctis Nova 7X", Guid.NewGuid(), @"USB\VID_1038&PID_22A5&MI_00\1"),
            10);
        Check(CableHealth.Find(false, [headset]) == null, "a real device with a problem is never taken for the cable");
    }

    /// <summary>A fault shows only after two scans in a row, and clears at once.</summary>
    public static void CableFaultIsHeldBriefly()
    {
        var watch = new CableFaultWatch();
        var fault = new CableFault(CableAdapter, 10);
        Check(!watch.Update(fault) && watch.Current == null, "one scan isn't enough: a restarting driver looks the same");
        Check(watch.Update(fault) && watch.Current == fault, "the second scan in a row reports it");
        Check(!watch.Update(fault), "an unchanged fault is no change");
        Check(watch.Update(null) && watch.Current == null, "a scan without it clears it at once");
        Check(!watch.Update(fault) && watch.Current == null, "after clearing, it needs two scans again");
    }

    /// <summary>Each baseline set or dropped is reported once, with its reason and the levels behind it.</summary>
    public static void BaselineChangesAreReported()
    {
        var tracker = new SessionVolumeTracker();
        string key = SessionVolumeTracker.BaselineKey("{0.0.0.00000000}.{headphones}", "game");

        tracker.Decide("s1", key, current: 0.8f, factor: 0.5f);
        var first = tracker.TakeChanges();
        Check(first.Count == 1 && first[0] is { Reason: BaselineReason.FirstSeen, Old: null, LastSet: null } && Near(first[0].New, 0.8f),
            "a first-seen session reports the level it adopted");
        Check(tracker.TakeChanges().Count == 0, "taking the changes empties them");

        tracker.Decide("s1", key, current: 0.4f, factor: 0.5f);
        Check(tracker.TakeChanges().Count == 0, "a level ChatMixr set itself changes no baseline");

        tracker.Decide("s1", key, current: 0.3f, factor: 0.5f);   // something else moved it
        var outside = tracker.TakeChanges().Single();
        Check(outside.Reason == BaselineReason.OutsideChange && Near(outside.Old, 0.8f) && Near(outside.New, 0.6f)
            && Near(outside.Current, 0.3f) && Near(outside.LastSet, 0.4f) && Near(outside.Factor, 0.5f),
            "an outside change reports the old and new baseline, the level read, the level last set and the factor");

        tracker.RestoreTarget(key);
        tracker.ForgetRestored();
        var forgotten = tracker.TakeChanges().Single();
        Check(forgotten is { Reason: BaselineReason.Forgotten, New: null } && Near(forgotten.Old, 0.6f), "a restored baseline reports being forgotten");
    }

    private static AbsentEndpoint Absent(string name, string adapter, int? problem) =>
        new(new AudioEndpoint("{0.0.0.00000000}.{" + name + "}", name, "VB-Audio Virtual Cable", ChatDevicePairing.SoftwareContainer, adapter), problem);
}
