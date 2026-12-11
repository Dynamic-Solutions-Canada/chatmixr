namespace ChatMixr.Models;

/// <summary>
/// One connected receiver interface as the mix engine uses it: a real Arctis receiver's HID interface,
/// or the capture demo's fake one. The engine pairs it with its headset's playback endpoints only by
/// <see cref="ContainerId"/>, and handles everything it reports the same way, whichever it is.
/// </summary>
public interface IReceiver : IDisposable
{
    /// <summary>The interface path; unique per receiver while it stays plugged into the same port.</summary>
    string Path { get; }

    /// <summary>The physical receiver, shared with its headset's audio endpoints.</summary>
    Guid ContainerId { get; }

    /// <summary>Raised, on the receiver's own thread, for every message ChatMixr understands.</summary>
    event Action<IReceiver, ReceiverReport>? Reported;

    /// <summary>Raised, on the receiver's own thread, when reading stops for good.</summary>
    event Action<IReceiver>? Ended;

    /// <summary>Start reading, then ask for the headset's state.</summary>
    void Start();

    /// <summary>Ask for the headset's power, battery and wheel; the answer arrives as a <see cref="ReceiverReport.Status"/>.</summary>
    void RequestStatus();
}
