using System.Text.Json.Serialization;

namespace ChatMixr.Models;

/// <summary>
/// The capture demo's fake hardware: what a development build shows instead of the PC's own sound
/// devices and receivers when <c>capture-demo.json</c> is in its data folder (WinUIAppKit's
/// <c>CaptureDemo</c>, which only builds signed with the shared development certificate read). It
/// lets the Store screenshots be captured in a test VM with no headset. Everything above the devices
/// stays real: the engine mixes, switches and publishes these devices as it would Windows' own.
/// <para>
/// Read once at start-up from JSON (property names in any case, comments and trailing commas allowed).
/// Device and program names are product names, the same in every language, so one fixture serves every
/// listing language. Endpoint ids are free text: the capture script can key settings (slider positions,
/// device order) by them, since they never change between runs.
/// </para>
/// </summary>
public sealed class DemoFixture
{
    /// <summary>The playback devices, in the order Windows would list them (the order new devices take in the popup).</summary>
    public List<DemoEndpoint> Playback { get; set; } = [];

    /// <summary>The recording devices: a headset's microphone shares its playback endpoint's <see cref="DemoEndpoint.ContainerId"/>.</summary>
    public List<DemoEndpoint> Recording { get; set; } = [];

    /// <summary>Windows' defaults when ChatMixr starts; each falls back to the first device of its kind.</summary>
    public DemoDefaults Defaults { get; set; } = new();

    /// <summary>The Arctis receiver and its headset, or null for none.</summary>
    public DemoHeadset? Headset { get; set; }

    /// <summary>The apps playing on the playback devices, whose volumes the mix scales.</summary>
    public List<DemoSession> Sessions { get; set; } = [];

    /// <summary>
    /// What is wrong with the fixture, one line each, or nothing when it can be used. A fixture with
    /// any problem is refused as a whole, like one that doesn't parse, rather than shown half right.
    /// </summary>
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        CheckEndpoints(problems);
        CheckDefaults(problems);
        CheckHeadset(problems);
        CheckSessions(problems);
        return problems;
    }

    /// <summary>Every endpoint has a unique id and a name, and a volume in range.</summary>
    private void CheckEndpoints(List<string> problems)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var endpoint in Playback.Concat(Recording))
        {
            if (string.IsNullOrWhiteSpace(endpoint.Id))
            {
                problems.Add("an endpoint has no id");
                continue;
            }

            if (!seen.Add(endpoint.Id))
            {
                problems.Add($"endpoint id {endpoint.Id} is used twice");
            }

            if (string.IsNullOrWhiteSpace(endpoint.EndpointName))
            {
                problems.Add($"endpoint {endpoint.Id} has no endpointName");
            }

            if (!IsPercent(endpoint.Volume))
            {
                problems.Add($"endpoint {endpoint.Id}'s volume {endpoint.Volume} is not 0 to 100");
            }
        }
    }

    /// <summary>Each default names a device of the right direction.</summary>
    private void CheckDefaults(List<string> problems)
    {
        CheckNames(problems, "defaults.output", Defaults.Output, Playback);
        CheckNames(problems, "defaults.calls", Defaults.Calls, Playback);
        CheckNames(problems, "defaults.microphone", Defaults.Microphone, Recording);
    }

    /// <summary>
    /// The headset names a playback endpoint with a container, since the container is the only link
    /// between a receiver and its headset's endpoints; and its readings are in range.
    /// </summary>
    private void CheckHeadset(List<string> problems)
    {
        if (Headset == null)
        {
            return;
        }

        var endpoint = Find(Playback, Headset.Endpoint);
        if (endpoint == null)
        {
            problems.Add($"headset.endpoint {Headset.Endpoint} is not a playback endpoint");
        }
        else if (endpoint.ContainerId == null)
        {
            problems.Add($"headset.endpoint {Headset.Endpoint} has no containerId to pair the receiver with");
        }

        if (!IsPercent(Headset.Battery) || !IsPercent(Headset.Game) || !IsPercent(Headset.Chat))
        {
            problems.Add("headset battery, game and chat must each be 0 to 100");
        }
    }

    /// <summary>Each session names its program and a playback endpoint, with a volume in range.</summary>
    private void CheckSessions(List<string> problems)
    {
        foreach (var session in Sessions)
        {
            if (string.IsNullOrWhiteSpace(session.Program))
            {
                problems.Add("a session has no program");
            }

            CheckNames(problems, $"session {session.Program}'s endpoint", session.Endpoint, Playback, required: true);
            if (!IsPercent(session.Volume))
            {
                problems.Add($"session {session.Program}'s volume {session.Volume} is not 0 to 100");
            }
        }
    }

    /// <summary>Adds a problem when <paramref name="id"/> is set (or required) but names none of <paramref name="endpoints"/>.</summary>
    private static void CheckNames(List<string> problems, string what, string? id, List<DemoEndpoint> endpoints, bool required = false)
    {
        if (id == null && !required)
        {
            return;
        }

        if (Find(endpoints, id) == null)
        {
            problems.Add($"{what} ({id ?? "missing"}) names no such endpoint");
        }
    }

    /// <summary>The endpoint with this id, or null.</summary>
    internal static DemoEndpoint? Find(IEnumerable<DemoEndpoint> endpoints, string? id) =>
        id == null ? null : endpoints.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

    private static bool IsPercent(int value) => value is >= 0 and <= 100;
}

/// <summary>One fake audio endpoint, playback or recording.</summary>
public sealed class DemoEndpoint
{
    /// <summary>Its endpoint id: any text unique in the fixture, for example "demo-headphones".</summary>
    public string Id { get; set; } = "";

    /// <summary>The endpoint's own name, the card's title: "Headphones", "Speakers", "LG TV".</summary>
    public string EndpointName { get; set; } = "";

    /// <summary>The device it belongs to, the card's caption: "Arctis Nova 7X"; empty for none.</summary>
    public string AdapterName { get; set; } = "";

    /// <summary>The card's icon: <c>"Headphones"</c>, <c>"Speakers"</c> or <c>"Display"</c>. Only headphones offer their own microphone to Switch to.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter<OutputKind>))]
    public OutputKind Kind { get; set; } = OutputKind.Speakers;

    /// <summary>
    /// The physical device it belongs to. A headset's playback and recording endpoints share one, and
    /// <see cref="DemoHeadset"/> pairs its receiver through it. Never the PC's software container
    /// (<c>00000000-0000-0000-ffff-ffffffffffff</c>) for a device that should be listed.
    /// </summary>
    public Guid? ContainerId { get; set; }

    /// <summary>
    /// Its audio adapter's device instance id, which decides whether it is a real device or a hidden
    /// virtual one: a bus such as <c>USB\VID_1038&amp;PID_22A5&amp;MI_00\...</c> or <c>HDAUDIO\...</c> is
    /// listed; <c>ROOT\...</c> or <c>SWD\...</c> (VB-Cable, Sonar) is not.
    /// </summary>
    public string? AdapterDevice { get; set; }

    /// <summary>Its own volume, 0 to 100: the popup's volume row while it is in use.</summary>
    public int Volume { get; set; } = 100;

    /// <summary>True when muted.</summary>
    public bool Muted { get; set; }
}

/// <summary>Windows' defaults at start, by endpoint id; null picks the first device of the kind.</summary>
public sealed class DemoDefaults
{
    /// <summary>Where games and media play: the device in use.</summary>
    public string? Output { get; set; }

    /// <summary>Where calls play; null follows <see cref="Output"/>.</summary>
    public string? Calls { get; set; }

    /// <summary>The default microphone, a recording endpoint.</summary>
    public string? Microphone { get; set; }
}

/// <summary>The fake Arctis receiver and what it reports about its headset.</summary>
public sealed class DemoHeadset
{
    /// <summary>The headset's playback endpoint id; the receiver takes that endpoint's container, its only link to it.</summary>
    public string Endpoint { get; set; } = "";

    /// <summary>True when the headset is on; off dims its card and leaves its apps unscaled.</summary>
    public bool On { get; set; } = true;

    /// <summary>The battery, 0 to 100, shown as "On · 64%".</summary>
    public int Battery { get; set; } = 100;

    /// <summary>The ChatMix wheel's game level, 0 to 100 (below 100 is turned toward chat).</summary>
    public int Game { get; set; } = 100;

    /// <summary>The ChatMix wheel's chat level, 0 to 100 (below 100 is turned toward game).</summary>
    public int Chat { get; set; } = 100;
}

/// <summary>One app's audio on a fake playback endpoint.</summary>
public sealed class DemoSession
{
    /// <summary>The program's name without ".exe", for example "Discord"; matched against the chat app list.</summary>
    public string Program { get; set; } = "";

    /// <summary>The playback endpoint id it plays on.</summary>
    public string Endpoint { get; set; } = "";

    /// <summary>The app's own volume, 0 to 100, before ChatMixr scales it.</summary>
    public int Volume { get; set; } = 100;

    /// <summary>True while it plays sound (listed as heard, for the chat app suggestions); false for an idle session.</summary>
    public bool Playing { get; set; } = true;
}
