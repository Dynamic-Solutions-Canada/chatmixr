namespace ChatMixr.Models;

/// <summary>What to do about a playback device that appeared a moment ago (<see cref="HeadsetPower.Returned"/>).</summary>
public enum ReturnVerdict
{
    /// <summary>Not settled yet: ask again on the next scan.</summary>
    Wait,

    /// <summary>Nothing to correct; stop asking.</summary>
    Leave,

    /// <summary>It is a headset that is off, and Windows made it the device in use: switch away from it.</summary>
    SwitchAway,
}

/// <summary>
/// When news about a headset's power counts as it turning on or off, the changes auto-switching acts on.
/// A receiver that is already connected when ChatMixr starts only reports the state the headset is in,
/// which is never a change. A receiver plugged in while ChatMixr runs (on its own, or on a hub) brings
/// a headset that wasn't usable a moment ago, so its first state counts as one.
/// </summary>
public static class HeadsetPower
{
    /// <summary>
    /// The state a power or status message is compared against.
    /// </summary>
    /// <param name="known">The headset's last known state, or null when none has arrived yet.</param>
    /// <param name="connectedLate">True when its receiver was plugged in after ChatMixr's first scan.</param>
    /// <returns>The known state; off for a receiver plugged in late; otherwise null (nothing to compare).</returns>
    public static bool? Before(bool? known, bool connectedLate) =>
        known ?? (connectedLate ? false : null);

    /// <summary>True when going from <paramref name="before"/> to <paramref name="isOn"/> is a change.</summary>
    public static bool IsChange(bool? before, bool isOn) =>
        before != null && before != isOn;

    /// <summary>
    /// How long a device that appeared is left alone. A headset that is on can report itself off until
    /// it links to a receiver that just got power, and switching away then would only switch back.
    /// </summary>
    public static readonly TimeSpan ReturnSettle = TimeSpan.FromSeconds(5);

    /// <summary>
    /// How long after a device appears it is still judged. Windows picking the device up, its receiver
    /// opening and the headset's first state can each take a few seconds. Kept short, because a pick made
    /// in Windows' own sound settings within it can't be told apart from Windows' choice.
    /// </summary>
    public static readonly TimeSpan ReturnWindow = TimeSpan.FromSeconds(15);

    /// <summary>
    /// Judge a playback device that appeared while ChatMixr runs. Windows gives a device its default back
    /// when it reappears, also when it is a headset that is off and nobody would hear anything.
    /// </summary>
    /// <param name="sinceAppeared">The time since the device was first listed.</param>
    /// <param name="on">Its headset's state, or null when unknown or not a wireless headset.</param>
    /// <param name="inUse">True when Windows' games and media default is on it.</param>
    public static ReturnVerdict Returned(TimeSpan sinceAppeared, bool? on, bool inUse)
    {
        // On is the normal arrival, which auto-switching already handles.
        if (on == true || sinceAppeared > ReturnWindow)
        {
            return ReturnVerdict.Leave;
        }

        return sinceAppeared >= ReturnSettle && on == false && inUse
            ? ReturnVerdict.SwitchAway
            : ReturnVerdict.Wait;
    }

    /// <summary>
    /// Whether auto-switching may pick a device: a wireless headset only while it is on, anything else
    /// always, and never one whose receiver is unplugged. Windows can list that one for several seconds
    /// more, and with its receiver gone it no longer looks like a headset.
    /// </summary>
    /// <param name="receiverGone">True when the device's receiver was unplugged and isn't back.</param>
    /// <param name="isHeadset">True when a connected receiver belongs to the device.</param>
    /// <param name="on">The headset's state, or null while unknown; ignored for other devices.</param>
    public static bool IsReady(bool receiverGone, bool isHeadset, bool? on) =>
        !receiverGone && (!isHeadset || on == true);
}
