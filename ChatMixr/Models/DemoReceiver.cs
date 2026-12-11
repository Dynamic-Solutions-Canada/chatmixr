namespace ChatMixr.Models;

/// <summary>
/// The capture demo's Arctis receiver: answers every status request with the headset the fixture
/// describes (<see cref="DemoHeadset"/>), so the engine shows its power, battery and wheel exactly as it
/// would a real receiver's. It never sends anything unasked, so the wheel never "turns".
/// <para>
/// A real receiver raises its reports on its reader thread; this one raises them on the caller's
/// thread. Either way the engine's handler only queues them for its audio thread, so they take the
/// same path. Never calls Windows, so the Linux harness tests it.
/// </para>
/// </summary>
public sealed class DemoReceiver : IReceiver
{
    /// <summary>Its interface path: never a real HID path, so it can't be mistaken for one in the log.</summary>
    public const string DemoPath = "capture-demo-receiver";

    private readonly ReceiverReport.Status _status;
    private bool _ended;

    /// <param name="containerId">The headset's playback endpoint's container: the receiver's only link to it.</param>
    /// <param name="status">What every status request is answered with.</param>
    public DemoReceiver(Guid containerId, ReceiverReport.Status status)
    {
        ContainerId = containerId;
        _status = status;
    }

    /// <summary>
    /// The receiver a fixture describes, with the container of its headset's playback endpoint; null
    /// when it has no headset, or the headset's endpoint is missing or has no container.
    /// </summary>
    public static DemoReceiver? From(DemoFixture fixture)
    {
        if (fixture.Headset is not { } headset
            || DemoFixture.Find(fixture.Playback, headset.Endpoint)?.ContainerId is not Guid container)
        {
            return null;
        }

        var status = new ReceiverReport.Status(headset.On, headset.Battery, new MixLevels(headset.Game, headset.Chat));
        return new DemoReceiver(container, status);
    }

    /// <inheritdoc/>
    public string Path => DemoPath;

    /// <inheritdoc/>
    public Guid ContainerId { get; }

    /// <inheritdoc/>
    public event Action<IReceiver, ReceiverReport>? Reported;

    /// <inheritdoc/>
    public event Action<IReceiver>? Ended;

    /// <summary>Nothing to read: reports the headset's state at once, as a real receiver answers its first status request.</summary>
    public void Start() => RequestStatus();

    /// <summary>Report the fixture's headset state; nothing once ended.</summary>
    public void RequestStatus()
    {
        if (!_ended)
        {
            Reported?.Invoke(this, _status);
        }
    }

    /// <summary>End once, as a real receiver's reader thread does when it is closed.</summary>
    public void Dispose()
    {
        if (_ended)
        {
            return;
        }

        _ended = true;
        Ended?.Invoke(this);
    }
}
