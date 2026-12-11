// The capture demo's portable parts: the committed fixture, the in-memory devices built from it, the fake
// receiver and its pairing with the headset by container, and that every write lands in the model.
using System.Text.Json;
using ChatMixr.Models;

namespace ChatMixr.Mixing.Tests;

/// <summary>The capture demo scenarios, listed in Program.cs with the rest.</summary>
internal static class CaptureDemoScenarios
{
    /// <summary>
    /// The same reading rules as WinUIAppKit's CaptureDemo.TryLoad (property names in any case, comments
    /// and trailing commas allowed), which the app uses to read the fixture. Keep them in step.
    /// </summary>
    private static readonly JsonSerializerOptions KitOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    /// <summary>The committed fixture parses as the app reads it, has no problems, and shows the screenshots' devices.</summary>
    public static void CommittedFixtureParses()
    {
        var fixture = LoadCommitted();
        Check(fixture.Problems().Count == 0, "the committed fixture has no problems: " + string.Join("; ", fixture.Problems()));

        var audio = DemoAudio.From(fixture);
        var names = audio.ListOutputs().Select(o => o.Name).ToList();
        Check(names.SequenceEqual(["Headphones (Arctis Nova 7X)", "Speakers (Creative Pebble V3)", "LG TV (NVIDIA High Definition Audio)"]),
            "the three playback devices, in order: " + string.Join(" | ", names));
        Check(audio.ListOutputs()[0].Kind == OutputKind.Headphones, "the headset's kind is read from its name");
        Check(audio.DefaultId(recording: false, DemoAudio.RoleMultimedia) == "demo-headphones", "the headset is the device in use");
        Check(audio.DeviceVolume("demo-headphones") is (1f, false), "the device in use is at 100%, not muted");
    }

    /// <summary>
    /// Every fake device survives the virtual-device filter, and the receiver pairs with the headset's
    /// endpoints only through their shared container, as a real one does.
    /// </summary>
    public static void ReceiverPairsByContainer()
    {
        var fixture = LoadCommitted();
        var audio = DemoAudio.From(fixture);
        var receiver = DemoReceiver.From(fixture) ?? throw new Exception("the committed fixture has a receiver");

        Check(audio.ListOutputs().Concat(audio.ListRecording()).All(o => !ChatDevicePairing.IsVirtual(o.ForPairing)),
            "no fake device is taken for a virtual one and hidden");
        var paired = audio.ListOutputs().Where(o => o.ContainerId == receiver.ContainerId).Select(o => o.Id).ToList();
        Check(paired.SequenceEqual(["demo-headphones"]), "only the headphones share the receiver's container: " + string.Join(", ", paired));
        Check(ChatDevicePairing.SuggestedMicrophone(audio.ListRecording().Select(r => r.ForPairing), receiver.ContainerId)?.Id == "demo-headset-microphone",
            "the headset's microphone is found by the same container");

        // The receiver answers when started and on every status request, and ends once.
        var reports = new List<ReceiverReport>();
        int ended = 0;
        receiver.Reported += (_, report) => reports.Add(report);
        receiver.Ended += _ => ended++;
        receiver.Start();
        receiver.RequestStatus();
        var expected = new ReceiverReport.Status(true, 64, new MixLevels(80, 100));
        Check(reports.Count == 2 && reports.All(r => r == expected), "start and a status request each report on, 64%, game 80 and chat 100");
        receiver.Dispose();
        receiver.Dispose();
        receiver.RequestStatus();
        Check(ended == 1 && reports.Count == 2, "it ends once, and reports nothing after");
    }

    /// <summary>Every change ChatMixr makes to Windows lands in the model, and the fixture it came from stays as read.</summary>
    public static void WritesChangeOnlyTheModel()
    {
        var fixture = LoadCommitted();
        var audio = DemoAudio.From(fixture);

        Check(audio.SetDefault("demo-speakers", [DemoAudio.RoleConsole, DemoAudio.RoleMultimedia]), "Switch to on a fake device succeeds");
        Check(audio.DefaultId(recording: false, DemoAudio.RoleMultimedia) == "demo-speakers"
            && audio.DefaultId(recording: false, DemoAudio.RoleCommunications) == "demo-headphones",
            "games and media move; calls stay where they were");
        Check(audio.SetDefault("demo-headset-microphone", [DemoAudio.RoleCommunications])
            && audio.DefaultId(recording: true, DemoAudio.RoleCommunications) == "demo-headset-microphone"
            && audio.DefaultId(recording: false, DemoAudio.RoleCommunications) == "demo-headphones",
            "a microphone's id sets the recording default, never playback's");
        Check(!audio.SetDefault("not-a-device", [DemoAudio.RoleMultimedia]), "an unknown device can't be made the default");

        Check(audio.Rename("demo-tv", "Living room") && audio.ListOutputs()[2].Name == "Living room (NVIDIA High Definition Audio)",
            "a rename changes the endpoint's name and its full name");
        Check(audio.SetVisible("demo-tv", false) && audio.ListOutputs().Count == 2 && audio.ListDisabledOutputs().Single().Id == "demo-tv",
            "a hidden device moves to the disabled list");

        audio.SetDeviceVolume("demo-speakers", 1.5f);
        audio.SetDeviceMute("demo-speakers", true);
        Check(audio.DeviceVolume("demo-speakers") is (1f, true), "a device's volume is clamped and its mute kept");

        audio.ForEachSession("demo-headphones", session => session.Volume *= 0.25f);
        var volumes = new Dictionary<string, float>();
        audio.ForEachSession("demo-headphones", session => volumes[session.ProgramName] = session.Volume);
        Check(Near(volumes["Discord"], 0.25f) && Near(volumes["msedge"], 0.2f), "an app's scaled volume is kept for the next visit");
        Check(audio.AnyActiveSession("demo-headphones") && !audio.AnyActiveSession("demo-speakers"), "only a device with a playing app is active");

        // The fixture object is untouched, so nothing a capture does is written back anywhere.
        Check(fixture.Playback[2].EndpointName == "LG TV" && fixture.Playback[1].Volume == 100 && fixture.Sessions[0].Volume == 100
            && fixture.Defaults.Output == "demo-headphones", "the fixture keeps what was read");
    }

    /// <summary>Mistakes that would show a wrong or half-paired set are reported, so the app refuses the fixture.</summary>
    public static void BadFixturesAreRefused()
    {
        var fixture = LoadCommitted();
        fixture.Playback[0].ContainerId = null;
        fixture.Defaults.Microphone = "demo-speakers";
        fixture.Sessions[0].Endpoint = "nowhere";
        fixture.Recording[0].Id = "demo-tv";
        fixture.Headset!.Battery = 101;
        var problems = fixture.Problems();
        Check(problems.Count == 5, "each mistake is one problem: " + string.Join("; ", problems));
        Check(DemoReceiver.From(fixture) == null, "a headset whose endpoint has no container gets no receiver");

        Check(Parse("""{ "playback": [ { "id": "a", "endpointName": "Monitor", "kind": "display" } ] }""").Playback[0].Kind == OutputKind.Display,
            "a kind is read by name in any case");
        bool unknownKindFails;
        try
        {
            Parse("""{ "playback": [ { "id": "a", "endpointName": "A", "kind": "Toaster" } ] }""");
            unknownKindFails = false;
        }
        catch (JsonException)
        {
            unknownKindFails = true;
        }

        Check(unknownKindFails, "an unknown kind fails to parse, so the app falls back to real devices with an error");
        Check(Parse("{}").Problems().Count == 0 && DemoAudio.From(Parse("{}")).ListOutputs().Count == 0, "an empty fixture is a PC with no devices");
    }

    /// <summary>The committed fixture, found from the build output by walking up to the repo root.</summary>
    private static DemoFixture LoadCommitted()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "store-assets", "capture", "capture-demo.json")))
        {
            folder = folder.Parent;
        }

        if (folder == null)
        {
            throw new Exception("store-assets/capture/capture-demo.json not found above " + AppContext.BaseDirectory);
        }

        return Parse(File.ReadAllText(Path.Combine(folder.FullName, "store-assets", "capture", "capture-demo.json")));
    }

    private static DemoFixture Parse(string json) =>
        JsonSerializer.Deserialize<DemoFixture>(json, KitOptions) ?? throw new Exception("the fixture is empty");

    private static bool Near(float value, float expected) => Math.Abs(value - expected) < 0.001f;

    private static void Check(bool condition, string what)
    {
        if (!condition)
        {
            throw new Exception(what);
        }
    }
}
