using ChatMixr.Models;
using WinUIAppKit;

namespace ChatMixr.Services;

/// <summary>
/// Whether this run shows the capture demo's fake hardware (<see cref="DemoFixture"/>) instead of the
/// PC's own sound devices and receivers, decided once at start-up. Only a package signed with the
/// shared development certificate that finds <c>capture-demo.json</c> in its data folder turns it on
/// (WinUIAppKit's <see cref="CaptureDemo"/>); Store builds and unpackaged runs never do (SEC-14).
/// <para>
/// The swap is below the mix engine only: <c>AudioSessions</c> and <c>AudioPolicy</c> read and change
/// <see cref="Audio"/> instead of Windows, the engine opens <see cref="Receiver"/> instead of looking for
/// real receivers, the baselines file is neither read nor written, and the test sounds and the chat
/// relay never open a stream. Everything above (mixing, switching, the interface, the Game Bar widget,
/// Home Assistant) runs unchanged on the fake devices.
/// </para>
/// </summary>
internal static class DemoHardware
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private static bool _loaded;

    /// <summary>The fixture in use, or null when the demo is off.</summary>
    public static DemoFixture? Fixture { get; private set; }

    /// <summary>True when the demo is on: devices come from <see cref="Fixture"/>, not from Windows.</summary>
    public static bool On => Fixture != null;

    /// <summary>The fake sound devices while the demo is on; null otherwise.</summary>
    public static DemoAudio? Audio { get; private set; }

    /// <summary>The fake receiver while the demo is on and the fixture has a headset; null otherwise.</summary>
    public static DemoReceiver? Receiver { get; private set; }

    /// <summary>
    /// Decide, once, whether the demo is on. Call at start-up before the mix engine is created; later
    /// calls do nothing, so the devices can never change kind mid-run. A fixture with problems is
    /// refused (logged as errors) and the real devices are used, as for one that doesn't parse.
    /// </summary>
    /// <param name="dataFolderName">The app's data folder, where the capture script writes the fixture.</param>
    public static void Load(string dataFolderName)
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        if (!CaptureDemo.TryLoad(dataFolderName, out DemoFixture? fixture) || fixture == null)
        {
            return;
        }

        var problems = fixture.Problems();
        if (problems.Count > 0)
        {
            foreach (string problem in problems)
            {
                Logger.Error("Capture demo fixture: {Problem}", problem);
            }

            Logger.Error("Capture demo refused: the fixture has {Count} problems; using the real devices", problems.Count);
            return;
        }

        Fixture = fixture;
        Audio = DemoAudio.From(fixture);
        Receiver = DemoReceiver.From(fixture);
        Logger.Warn(
            "Capture demo devices: {Playback} playback, {Recording} recording, {Sessions} app sessions, {Receiver}",
            fixture.Playback.Count, fixture.Recording.Count, fixture.Sessions.Count, Receiver != null ? "one receiver" : "no receiver");
    }

    /// <summary>
    /// Log that something tried to reach real audio hardware while the demo is on. The caller then does
    /// nothing: a capture must never play, record or change anything on the PC it runs on.
    /// </summary>
    /// <param name="what">What was refused, for the log.</param>
    public static void RefuseRealAudio(string what) =>
        Logger.Error("Capture demo: refused to {What}; the demo never opens real audio", what);
}
