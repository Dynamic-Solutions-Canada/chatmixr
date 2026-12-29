// Portable harness for the mixing rules: the wheel report as the receivers send it, the volume
// curve, which apps count as chat, and how each app's volume is worked out from the wheel without
// losing the volume the user chose for it. Exits non-zero on the first failure.
using ChatMixr.Mixing.Tests;
using ChatMixr.Models;
using static ChatMixr.Mixing.Tests.Checks;

// Ids for the switch scenarios: two headsets with their own mics, speakers and a TV with none, a desk
// microphone, and onboard headphones whose paired mic is the PC's own mic jack.
// Declared before the scenarios run: a top-level statement after the final return is unreachable.
const string HeadsetA = "headset-a", HeadsetB = "headset-b", Speakers = "speakers", Tv = "tv";
const string MicA = "mic-a", MicB = "mic-b", DeskMic = "desk-mic";
const string OnboardHeadphones = "onboard-headphones", OnboardMic = "onboard-mic";
DeviceMicrophone[] microphonePairs =
[
    new(HeadsetA, MicA, new Guid("0293aff9-e552-11f1-8095-806e6f6e6963")),
    new(HeadsetB, MicB, new Guid("0293aff5-e552-11f1-8095-806e6f6e6963")),
    new(OnboardHeadphones, OnboardMic, ChatDevicePairing.SoftwareContainer),
];

var scenarios = new List<(string Name, Action Body)>
{
    ("a ChatMix report from the Nova 7X receiver gives its game and chat levels", ParsesCapturedReports),
    ("Home Assistant's output device options are distinct, in order, and map back to their devices", HomeAssistantDeviceOptions),
    ("other reports on the same interface are ignored", IgnoresOtherReports),
    ("power, battery and status messages captured from both receivers parse", ReceiverMessages),
    ("levels above 100 are capped, so a bad report can't raise an app above its own volume", CapsLevels),
    ("the curve is 0 at 0, 1 at 100, and quieter than linear in between", CurveShape),
    ("the slider is 100 and 100 in the middle and lowers the other side toward each end", SliderLevels),
    ("a wheel's levels show at the matching slider position", SliderShowsWheel),
    ("near the middle the slider snaps to it, like a detent", SliderDetent),
    ("a key press always leaves the middle, and stops there on the way through", SliderKeys),
    ("a plain switch brings calls and the headset's mic along only when they were with the old device", SwitchFollows),
    ("a split setup stays split, and a desk microphone stays put", SwitchKeepsSplit),
    ("a headset's mic left behind by speakers or a TV follows to the next headset", SwitchBringsLeftBehindMic),
    ("only a separate headset's mic counts as left behind, never the PC's own mic jack", SeparateHeadsetMicrophones),
    ("the switch menu moves one default at a time, and nothing already there", SwitchSingleRoles),
    ("calls follow an output change made outside ChatMixr only when they were with it", CallsFollowOutsideChange),
    ("a device's calls and microphone roles count as a change to redraw", SnapshotSeesRoles),
    ("a recorded shortcut needs a modifier and a real key, and must differ from the other", ShortcutRules),
    ("shortcuts read in Windows' order", ShortcutNames),
    ("a shortcut press moves a step, stopping at the middle and the ends", ShortcutSteps),
    ("devices follow the saved order, with new ones after it in Windows' order", OrderApplies),
    ("reordering keeps the place of devices that aren't connected", OrderSaveKeepsAbsent),
    ("auto-switching picks the first ready device in the user's order", PreferredDevice),
    ("a receiver plugged in while running brings its headset on; one found at start doesn't", HeadsetPowerChanges),
    ("a headset that is off, or whose receiver is unplugged, is never picked", HeadsetReadiness),
    ("a headset that comes back turned off doesn't keep the sound Windows gives it", HeadsetReturnsOff),
    ("a wheel's flicker of a step or two never shows the mix popup; a real turn does, and it follows smoothly", WheelPopupIgnoresFlicker),
    ("a wheel that keeps flickering after a turn can't hold the popup open", WheelPopupFlickerAfterTurn),
    ("a TV appearing is switched to only when it is first in the order; the device in use going away switches", DeviceChangesSwitch),
    ("moving a device up or down swaps it with its neighbour, and stops at the ends", OrderMove),
    ("a Squirrel shortcut's program is the one it starts, not Update.exe", ShortcutProgram),
    ("the search ranks name starts first, leaves out chat apps, and matches program names", SearchRanking),
    ("removed presets are offered back, with their names", MissingPresets),
    ("newly heard programs go to the front of the recent list, which is capped", RecentPrograms),
    ("the relay buffer keeps whole frames in order, across the wrap", RelayBufferOrder),
    ("the relay buffer drops the oldest audio when the output falls behind", RelayBufferOverflow),
    ("drift correction skips quiet excess at once, and loud excess only past the ceiling", RelayBufferTrim),
    ("silence is told apart from quiet speech in float and 16-bit audio", RelaySilenceLevels),
    ("VB-Cable's input pairs with its output; a headset never pairs with its microphone", CablePairing),
    ("the two test sounds play continuously, stay within range, and differ", TestSounds),
    ("after ChatMixr renames the cable, its two ends still pair, and it is preferred", RenamedCablePairing),
    ("the suggested microphone is the headset's own, else the first real one", MicrophoneSuggestion),
    ("built-in speakers are real devices although they share the software devices' container", BuiltInIsNotVirtual),
    ("chat apps match by program name, with or without .exe and in any case", ChatAppMatching),
    ("an app's first volume is its baseline, and the wheel scales it", FirstSightScales),
    ("moving the wheel back to the middle restores the app's own volume", WheelBackRestores),
    ("a volume the user changes in Windows' mixer becomes the new baseline", UserChangeRebases),
    ("a user change while the wheel has the app at zero is left alone", UserChangeAtZeroLeftAlone),
    ("a baseline saved by a run that crashed wins over the scaled volume found at start", SavedBaselineWins),
    ("a new session of a known program starts from its existing baseline", SecondSessionSharesBaseline),
    ("after restoring, only restored baselines are forgotten; a closed app's baseline is kept", ForgetRestored),
    ("each baseline set or dropped is reported with its reason, for the log", CableAndBaselineScenarios.BaselineChangesAreReported),
    ("a cable installed but failing to start is broken; an uninstalled one or a real device is not", CableAndBaselineScenarios.BrokenCableIsFound),
    ("a broken cable shows only after two scans in a row and clears at once", CableAndBaselineScenarios.CableFaultIsHeldBriefly),
    ("the Game Bar widget's state and commands survive the pipe, one line each", WidgetMessagesRoundTrip),
    ("the tray app drops widget commands that are malformed, oversize or name no device", WidgetRejectsBadCommands),
    ("a package's sandbox SID is worked out from its name the way Windows does", AppContainerSidMatchesWindows),
    ("the committed capture demo fixture parses as the app reads it and shows the screenshots' devices", CaptureDemoScenarios.CommittedFixtureParses),
    ("the capture demo's devices are real to the filters, and its receiver pairs with the headset by container", CaptureDemoScenarios.ReceiverPairsByContainer),
    ("in the capture demo every change ChatMixr makes lands in the in-memory model only", CaptureDemoScenarios.WritesChangeOnlyTheModel),
    ("a capture demo fixture with mistakes is refused", CaptureDemoScenarios.BadFixturesAreRefused),
};

foreach (var (name, body) in scenarios)
{
    try
    {
        body();
    }
    catch (Exception ex)
    {
        Console.WriteLine("FAIL: " + name);
        Console.WriteLine("  " + ex.Message);
        return 1;
    }

    Console.WriteLine("PASS: " + name);
}

Console.WriteLine($"All {scenarios.Count} scenarios passed.");
return 0;

// ── Wheel reports ───────────────────────────────────────────────────────

void HomeAssistantDeviceOptions()
{
    var options = DeviceOptions.From([
        ("{a}", "Headphones (Arctis Nova 7X)"),
        ("{b}", "Speakers"),
        ("{c}", "Headphones (Arctis Nova 7X)"),
        ("{d}", "  "),
    ]);

    Check(options.Options.SequenceEqual(["Headphones (Arctis Nova 7X)", "Speakers", "Headphones (Arctis Nova 7X) (2)", "Device"]),
        "two identical headsets get distinct options, a blank name shows as Device: " + string.Join(" | ", options.Options));
    Check(options.IdFor("Headphones (Arctis Nova 7X) (2)") == "{c}", "the second headset's option picks the second headset");
    Check(options.OptionFor("{B}") == "Speakers", "a device id matches its option whatever its case");
    Check(options.IdFor("TV") == null && options.OptionFor("{z}") == null, "an option or device not listed maps to nothing");
}

void ParsesCapturedReports()
{
    // Captured from a Nova 7X receiver (PID 22A5) on 2026-11-21: wheel turned toward chat, then game.
    Check(Wheel(Bytes("00-45-37-64-00-00-00-00")) == new MixLevels(55, 100), "game 0x37 = 55, chat 100");
    Check(Wheel(Bytes("00-45-64-2D-00-00-00-00")) == new MixLevels(100, 45), "game 100, chat 0x2D = 45");
    Check(Wheel(Bytes("00-45-64-64-00-00-00-00")) == new MixLevels(100, 100), "the middle is 100 and 100");
}

void IgnoresOtherReports()
{
    // 0xB7 arrived on the same interface during the capture (a status report).
    Check(Wheel(Bytes("00-B7-43-00-00-00-00-00")) == null, "a 0xB7 report is not a wheel report");
    Check(Wheel(Bytes("01-45-64-64")) == null, "a different report ID is not a wheel report");
    Check(Wheel(Bytes("00-45-64")) == null, "a short report is ignored");
}

void ReceiverMessages()
{
    // Captured on 2026-11-21: the Gen 2 turned on then off, battery reports, and status answers.
    Check(ReceiverReport.Parse(Bytes("00-B9-03-00")) == new ReceiverReport.Power(true), "B9 03 is on");
    Check(ReceiverReport.Parse(Bytes("00-B9-02-00")) == new ReceiverReport.Power(false), "B9 02 is off");
    Check(ReceiverReport.Parse(Bytes("00-B7-43-00")) == new ReceiverReport.Battery(67), "B7 0x43 is 67%");
    Check(ReceiverReport.Parse(Bytes("00-B0-03-4F-03-64-64-00-00-00")) == new ReceiverReport.Status(true, 79, new MixLevels(100, 100)), "the Gen 2's status while on");
    Check(ReceiverReport.Parse(Bytes("00-B0-02-40-00-64-64-00-00-01")) == new ReceiverReport.Status(false, 64, new MixLevels(100, 100)), "the 7X's status while off");
    Check(ReceiverReport.Parse(Bytes("00-45-37-64")) == new ReceiverReport.Wheel(new MixLevels(55, 100)), "the wheel still parses");
    Check(ReceiverReport.Parse(Bytes("00-B9-07-00")) == null && ReceiverReport.Parse(Bytes("00-C1-01")) == null, "unknown values and opcodes are ignored");
    Check(ReceiverReport.StatusRequest(65) is { Length: 65 } r && r[0] == 0 && r[1] == 0xB0, "the status request is report 0, opcode B0, padded");
}

void CapsLevels()
{
    Check(Wheel(Bytes("00-45-FF-C8")) == new MixLevels(100, 100), "255 and 200 become 100");
}

// ── Curve and chat apps ─────────────────────────────────────────────────

void CurveShape()
{
    Check(MixCurve.Factor(0) == 0f && MixCurve.Factor(100) == 1f, "the ends are 0 and 1");
    Check(MixCurve.Factor(50) < 0.5f && MixCurve.Factor(50) > 0f, "the middle of the travel is quieter than half");
    Check(MixCurve.Factor(-5) == 0f && MixCurve.Factor(140) == 1f, "out-of-range levels are clamped");
    Check(new MixLevels(100, 50).FactorFor(isChat: false) == 1f, "the game side uses the game level");
}

void SliderLevels()
{
    Check(SliderMix.LevelsAt(0) == new MixLevels(100, 100), "the middle leaves both sides alone");
    Check(SliderMix.LevelsAt(100) == new MixLevels(0, 100), "all the way toward chat silences the game side");
    Check(SliderMix.LevelsAt(-40) == new MixLevels(100, 60), "toward game lowers chat only");
    Check(SliderMix.LevelsAt(500) == new MixLevels(0, 100), "out-of-range positions are clamped");

    static string Fill(string key, (string Name, object? Value)[] values) =>
        key + ":" + string.Join(",", values.Select(v => $"{v.Name}={v.Value}"));
    Check(SliderMix.LevelsText(-40.4, Fill) == "slider.levels:game=100,chat=60", "the drag bubble says the levels, not the raw position");
    Check(SliderMix.LevelsText(2, Fill) == "slider.levels:game=100,chat=100", "the drag bubble shows the detent's levels");
}

void SliderDetent()
{
    Check(SliderMix.Snap(1) == 0 && SliderMix.Snap(-2) == 0, "within the detent snaps to the middle");
    Check(SliderMix.Snap(3) == 3 && SliderMix.Snap(-40) == -40, "outside it stays put");
    Check(SliderMix.Snap(250) == SliderMix.Max, "out of range is clamped");
}

void SliderKeys()
{
    Check(SliderMix.KeyMove(0, 10) == 10 && SliderMix.KeyMove(0, -10) == -10, "a 10-step press leaves the middle (the detent would snap it back)");
    Check(SliderMix.KeyMove(-5, 5) == 0 && SliderMix.KeyMove(30, -20) == 0, "passing through the middle stops there");
    Check(SliderMix.KeyMove(90, 140) == SliderMix.Max, "out of range is clamped");
}

string? MicOf(string device) => device switch { HeadsetA => MicA, HeadsetB => MicB, OnboardHeadphones => OnboardMic, _ => null };

string? HeadsetOfMic(string microphone) => DefaultRoles.SeparateHeadsetOf(microphone, microphonePairs);

void SwitchFollows()
{
    var together = new Defaults(HeadsetA, HeadsetA, MicA);
    var plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetB, MicB, together, MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetB, HeadsetB, MicB), "a headset used for everything hands everything to the next one");

    var fresh = new Defaults(Speakers, null, null);
    plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetB, MicB, fresh, MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetB, HeadsetB, MicB), "with no calls device or microphone yet, both come along");

    plan = DefaultRoles.Plan(SwitchScope.Follow, Speakers, null, together, MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(Speakers, Speakers, null), "speakers take calls too, but have no mic to take, so the headset's stays");
}

void SwitchKeepsSplit()
{
    var split = new Defaults(Speakers, HeadsetA, MicA);
    var plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetB, MicB, split, MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetB, null, null), "speakers for games, headset for calls: only games move");

    var desk = new Defaults(HeadsetA, HeadsetA, DeskMic);
    plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetB, MicB, desk, MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetB, HeadsetB, null), "a desk microphone isn't the old headset's, so it stays");
}

void SwitchBringsLeftBehindMic()
{
    // Nov 23, 11:31 a.m.: sound and calls on the soundbar, the mic still on the other headset's.
    var plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetA, MicA, new Defaults(Speakers, Speakers, MicB), MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetA, HeadsetA, MicA), "headset on after the soundbar: the other headset's mic comes along");

    // Nov 23: headset A turns off (to the soundbar), sound moves to the TV, then headset B turns on.
    var everythingOnA = new Defaults(HeadsetA, HeadsetA, MicA);
    plan = DefaultRoles.Plan(SwitchScope.Follow, Speakers, null, everythingOnA, MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(Speakers, Speakers, null), "headset off: the soundbar has no mic, so the headset's stays for now");

    plan = DefaultRoles.Plan(SwitchScope.Follow, Tv, null, new Defaults(Speakers, Speakers, MicA), MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(Tv, Tv, null), "soundbar to TV: no mic to move");

    plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetB, MicB, new Defaults(Tv, Tv, MicA), MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetB, HeadsetB, MicB), "headset B on after the TV (7:29 p.m.): headset A's mic, left behind, comes along");

    plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetA, MicA, new Defaults(Tv, Tv, MicA), MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetA, HeadsetA, null), "back to the headset whose mic it already is: nothing more to move");
}

void SeparateHeadsetMicrophones()
{
    Check(DefaultRoles.SeparateHeadsetOf(MicA, microphonePairs) == HeadsetA, "a headset's own mic belongs to it");
    Check(DefaultRoles.SeparateHeadsetOf(DeskMic, microphonePairs) == null, "a desk mic belongs to no headset");
    Check(DefaultRoles.SeparateHeadsetOf(OnboardMic, microphonePairs) == null, "the PC's own mic jack isn't a headset's");

    var plan = DefaultRoles.Plan(SwitchScope.Follow, HeadsetB, MicB, new Defaults(Speakers, Speakers, OnboardMic), MicOf, HeadsetOfMic);
    Check(plan == new SwitchPlan(HeadsetB, HeadsetB, null), "a desk mic in the PC's mic jack stays put");
}

void SwitchSingleRoles()
{
    var together = new Defaults(HeadsetA, HeadsetA, MicA);
    Check(DefaultRoles.Plan(SwitchScope.Output, HeadsetB, MicB, together, MicOf, HeadsetOfMic) == new SwitchPlan(HeadsetB, null, null), "games and media only");
    Check(DefaultRoles.Plan(SwitchScope.Calls, HeadsetB, MicB, together, MicOf, HeadsetOfMic) == new SwitchPlan(null, HeadsetB, null), "calls only");
    Check(DefaultRoles.Plan(SwitchScope.Microphone, HeadsetB, MicB, together, MicOf, HeadsetOfMic) == new SwitchPlan(null, null, MicB), "microphone only");
    Check(DefaultRoles.Plan(SwitchScope.Microphone, Speakers, null, together, MicOf, HeadsetOfMic).IsEmpty, "speakers have no microphone to move");
    Check(DefaultRoles.Plan(SwitchScope.All, HeadsetA, MicA, new Defaults(HeadsetA, Speakers, DeskMic), MicOf, HeadsetOfMic) == new SwitchPlan(null, HeadsetA, MicA),
        "everything on the device in use moves only what isn't there yet");
}

void CallsFollowOutsideChange()
{
    Check(DefaultRoles.CallsAfterOutputChange(HeadsetA, HeadsetA, HeadsetB) == HeadsetB, "calls with the old output move to the new one");
    Check(DefaultRoles.CallsAfterOutputChange(HeadsetA, Speakers, HeadsetB) == HeadsetA, "calls kept apart stay put");
    Check(DefaultRoles.CallsAfterOutputChange(null, Speakers, HeadsetB) == HeadsetB, "no calls device yet: they go with the output");
    Check(DefaultRoles.CallsAfterOutputChange(HeadsetA, HeadsetA, HeadsetA) == HeadsetA, "no change, nothing moves");
    Check(DefaultRoles.CallsAfterOutputChange(HeadsetA, HeadsetA, null) == HeadsetA, "no output at all leaves calls alone");
}

void SnapshotSeesRoles()
{
    var device = new OutputDevice("id", "Headphones (Arctis)", OutputKind.Headphones, false, false, null, [], null, "Headphones", "Arctis");
    Check(device.SameAs(device with { Playing = new List<string>() }), "an equal copy is the same");
    Check(!device.SameAs(device with { IsCalls = true }), "gaining calls redraws");
    Check(!device.SameAs(device with { HasMicrophone = true }), "a microphone appearing redraws");
    Check(!device.SameAs(device with { IsMicrophone = true }), "its mic becoming the default redraws");
}

void ShortcutRules()
{
    var chat = Shortcut.DefaultTowardChat;
    Check(Shortcut.Problem(new Shortcut(0, 0x41), null) == ShortcutProblem.NoModifier, "a plain A is refused");
    Check(Shortcut.Problem(new Shortcut(Shortcut.Control, 0x11), null) == ShortcutProblem.NoKey, "Ctrl alone is refused");
    Check(Shortcut.Problem(chat, chat) == ShortcutProblem.SameAsOther, "the same as the other shortcut is refused");
    Check(Shortcut.Problem(new Shortcut(Shortcut.Alt, 0x75), chat) == null, "Alt+F6 is fine");
}

void ShortcutNames()
{
    var all = new Shortcut(Shortcut.Shift | Shortcut.Alt | Shortcut.Control | Shortcut.Win, 0x41);
    Check(all.Describe(_ => "A") == "Win+Ctrl+Alt+Shift+A", "modifiers in Windows' order");
    Check(Shortcut.DefaultTowardChat.Describe(_ => "=") == "Ctrl+Shift+=", "the default reads as the keyboard names its key");
}

void ShortcutSteps()
{
    Check(SliderMix.Step(0, +1) == 10 && SliderMix.Step(0, -1) == -10, "one step each way from the middle");
    Check(SliderMix.Step(-5, +1) == 0 && SliderMix.Step(4, -1) == 0, "passing through the middle stops at it");
    Check(SliderMix.Step(12, -1) == 0 && SliderMix.Step(13, -1) == 3, "a step ending within the detent lands on the middle");
    Check(SliderMix.Step(95, +1) == SliderMix.Max && SliderMix.Step(-100, -1) == SliderMix.Min, "the ends stop it");
}

void SliderShowsWheel()
{
    Check(SliderMix.PositionOf(new MixLevels(100, 100)) == 0, "the middle is 0");
    Check(SliderMix.PositionOf(new MixLevels(66, 100)) == 34, "game 66 is 34 toward chat");
    Check(SliderMix.PositionOf(new MixLevels(100, 45)) == -55, "chat 45 is 55 toward game");
    foreach (int p in new[] { -100, -37, 0, 12, 100 })
    {
        Check(SliderMix.PositionOf(SliderMix.LevelsAt(p)) == p, $"position {p} survives the round trip");
    }
}

void OrderApplies()
{
    var order = DeviceOrder.Apply(["a", "b", "c", "d"], ["c", "gone", "a"]);
    Check(order.SequenceEqual(["c", "a", "b", "d"]), "saved first, then new ones in Windows' order; absent ones skipped");
}

void OrderSaveKeepsAbsent()
{
    // Saved: tv (not connected now), soundbar, headset. The user drags headset above soundbar.
    var saved = DeviceOrder.Save(["headset", "soundbar"], ["tv", "soundbar", "headset"]);
    Check(saved.SequenceEqual(["tv", "headset", "soundbar"]), "the TV keeps its first place for when it returns");

    var fresh = DeviceOrder.Save(["b", "a", "new"], ["a", "b"]);
    Check(fresh.SequenceEqual(["b", "a", "new"]), "a device seen for the first time is added at the end");
}

void PreferredDevice()
{
    string[] order = ["gen2", "7x", "soundbar", "tv"];
    var on = new HashSet<string> { "soundbar", "tv" };
    Check(DeviceOrder.Preferred(order, on.Contains) == "soundbar", "both headsets off: the soundbar");
    on.Add("7x");
    Check(DeviceOrder.Preferred(order, on.Contains) == "7x", "the 7X turns on and is higher: the 7X");
    on.Add("gen2");
    Check(DeviceOrder.Preferred(order, on.Contains) == "gen2", "the Gen 2 is first: the Gen 2");
    Check(DeviceOrder.Preferred(order, _ => false) == null, "nothing ready: no switch");
}

void HeadsetPowerChanges()
{
    Check(!HeadsetPower.IsChange(HeadsetPower.Before(null, connectedLate: false), true), "found at start, on: no switch");
    Check(HeadsetPower.IsChange(HeadsetPower.Before(null, connectedLate: true), true), "plugged in (or its hub) with the headset on: turned on");
    Check(!HeadsetPower.IsChange(HeadsetPower.Before(null, connectedLate: true), false), "plugged in with the headset off: no switch");
    Check(HeadsetPower.IsChange(HeadsetPower.Before(true, connectedLate: false), false), "a known headset turning off: turned off");
    Check(!HeadsetPower.IsChange(HeadsetPower.Before(true, connectedLate: true), true), "a later status answer that it's still on: no switch");
}

void HeadsetReadiness()
{
    Check(HeadsetPower.IsReady(receiverGone: false, isHeadset: true, on: true), "a headset that is on: ready");
    Check(!HeadsetPower.IsReady(receiverGone: false, isHeadset: true, on: false), "a headset that is off: not ready");
    Check(!HeadsetPower.IsReady(receiverGone: false, isHeadset: true, on: null), "a headset not heard from yet: not ready");
    Check(HeadsetPower.IsReady(receiverGone: false, isHeadset: false, on: null), "a speaker: always ready");

    // From a real log: the receiver went with the headset off, Windows still listed its playback device
    // for ten seconds, and the TV in use went away in between.
    Check(!HeadsetPower.IsReady(receiverGone: true, isHeadset: false, on: null), "its receiver unplugged, still listed: not ready");
}

void HeadsetReturnsOff()
{
    var early = HeadsetPower.ReturnSettle - TimeSpan.FromSeconds(1);
    var settled = HeadsetPower.ReturnSettle;
    var late = HeadsetPower.ReturnWindow + TimeSpan.FromSeconds(1);

    Check(HeadsetPower.Returned(settled, on: false, inUse: true) == ReturnVerdict.SwitchAway, "back, off and in use: switch away");
    Check(HeadsetPower.Returned(early, on: false, inUse: true) == ReturnVerdict.Wait, "off just after it appears may still be linking: wait");
    Check(HeadsetPower.Returned(early, on: true, inUse: true) == ReturnVerdict.Leave, "it linked, so it is on: leave it");
    Check(HeadsetPower.Returned(settled, on: null, inUse: true) == ReturnVerdict.Wait, "its receiver hasn't answered: wait");
    Check(HeadsetPower.Returned(settled, on: false, inUse: false) == ReturnVerdict.Wait, "Windows may still move to it: wait");
    Check(HeadsetPower.Returned(late, on: false, inUse: true) == ReturnVerdict.Leave, "picked by hand later on: the pick sticks");
    Check(HeadsetPower.Returned(late, on: null, inUse: true) == ReturnVerdict.Leave, "a speaker is never switched away from");
}

void WheelPopupIgnoresFlicker()
{
    // Resting at game 82 (as in a real log), settled by the status answer when the headset came on.
    var state = MixPopup.Settled(new MixLevels(82, 100));
    var t = TimeSpan.FromSeconds(100);

    // Flicker a step or two either way, and back, at any pace: never shown.
    foreach (int game in new[] { 81, 82, 83, 81, 80, 82 })
    {
        t += TimeSpan.FromSeconds(3);
        (bool show, state) = MixPopup.Turned(state, new MixLevels(game, 100), t);
        Check(!show, $"flicker to game {game} stays hidden");
    }

    // A slow turn, one step per report: shows from the third step, then follows every step.
    var shown = new List<bool>();
    foreach (int game in new[] { 81, 80, 79, 78, 77, 76, 75 })
    {
        t += TimeSpan.FromMilliseconds(100);
        (bool show, state) = MixPopup.Turned(state, new MixLevels(game, 100), t);
        shown.Add(show);
    }

    Check(shown.SequenceEqual([false, false, true, true, true, true, true]), "a turn shows from its third step and follows each one after");

    // Once the popup has gone, the turn's end is where flicker is measured from.
    t += TimeSpan.FromSeconds(5);
    (bool after, state) = MixPopup.Turned(state, new MixLevels(74, 100), t);
    Check(!after, "a step from the turn's end, later, stays hidden");

    // Across the middle, the larger side counts: game 99 to chat 99 is one step each, not a turn.
    var middle = MixPopup.Settled(new MixLevels(99, 100));
    Check(!MixPopup.Turned(middle, new MixLevels(100, 99), t).Show, "a flicker across the middle stays hidden");
    Check(MixPopup.Turned(null, new MixLevels(50, 100), t).Show, "with nothing known, a turn shows");
}

void WheelPopupFlickerAfterTurn()
{
    var state = MixPopup.Settled(new MixLevels(100, 100));
    var t = TimeSpan.FromSeconds(10);
    (bool show, state) = MixPopup.Turned(state, new MixLevels(100, 90), t);
    Check(show, "a turn of ten steps shows");

    // The wheel then flickers between 89 and 90 every 200 ms: shown while the popup is up, then never
    // again, because the flicker doesn't extend its hold.
    var lastShown = t;
    for (int i = 0; i < 30; i++)
    {
        t += TimeSpan.FromMilliseconds(200);
        (show, state) = MixPopup.Turned(state, new MixLevels(100, i % 2 == 0 ? 89 : 90), t);
        if (show)
        {
            lastShown = t;
        }
    }

    Check(lastShown < TimeSpan.FromSeconds(10) + MixPopup.Hold, "flicker stops showing once the turn's hold runs out");

    // A status answer (the headset turned off and on, say) settles the wheel where it now is.
    state = MixPopup.Settled(new MixLevels(100, 70));
    Check(!MixPopup.Turned(state, new MixLevels(100, 71), t).Show, "flicker after a status answer is measured from it, and stays hidden");
}

void DeviceChangesSwitch()
{
    // The user's order: two headsets (off), the TV, the soundbar; the soundbar is in use.
    string[] order = ["gen2", "7x", "tv", "soundbar"];
    var ready = new HashSet<string> { "tv", "soundbar" };
    string? preferred = DeviceOrder.Preferred(order, ready.Contains);
    Check(DeviceChanges.ArrivalTarget(preferred, ["tv"]) == "tv", "the TV turns on above the soundbar: the TV");
    Check(DeviceChanges.ArrivalTarget(preferred, ["TV"]) == "tv", "ids compare without case, as Windows' do");
    Check(DeviceChanges.ArrivalTarget(preferred, []) == null, "nothing appeared: no switch");

    // A monitor lower in the order wakes: the TV is still preferred, and the manual pick sticks.
    Check(DeviceChanges.ArrivalTarget(preferred, ["monitor"]) == null, "a device that isn't first: no switch");
    Check(DeviceChanges.ArrivalTarget(null, ["tv"]) == null, "nothing ready: no switch");

    Check(DeviceChanges.InUseWentAway("tv", ["TV"]), "the TV in use was turned off: switch");
    Check(!DeviceChanges.InUseWentAway("tv", []), "moved off the TV by hand, the TV still there: no switch");
    Check(!DeviceChanges.InUseWentAway("sonar", ["monitor"]), "moved off a device ChatMixr never lists: the pick sticks");
    Check(!DeviceChanges.InUseWentAway(null, ["tv"]), "a device not in use went away: no switch");
}

void OrderMove()
{
    string[] order = ["a", "b", "c"];
    Check(DeviceOrder.Move(order, "b", -1).SequenceEqual(["b", "a", "c"]), "up swaps with the one above");
    Check(DeviceOrder.Move(order, "b", 1).SequenceEqual(["a", "c", "b"]), "down swaps with the one below");
    Check(DeviceOrder.Move(order, "a", -1).SequenceEqual(order), "the first can't go up");
}

void ShortcutProgram()
{
    Check(AppSearch.ProgramOf(@"C:\Users\me\AppData\Local\Discord\Update.exe", "--processStart Discord.exe") == "Discord", "Discord's shortcut starts Discord");
    Check(AppSearch.ProgramOf(@"C:\x\Update.exe", "--processStart \"Slack App.exe\" --flag") == "Slack App", "a quoted name with a space");
    Check(AppSearch.ProgramOf(@"C:\Program Files\Mumble\client\mumble.exe", null) == "mumble", "a plain program");
    Check(AppSearch.ProgramOf(@"C:\docs\readme.txt", null) == null, "a document is not a program");
    Check(AppSearch.IsNotAnApp("Uninstall Discord", "Update") && AppSearch.IsNotAnApp("Zoom", "unins000"), "uninstallers are left out");
}

void SearchRanking()
{
    InstalledApp[] apps =
    [
        new("Microsoft Teams", "ms-teams"),
        new("TeamSpeak 3 Client", "ts3client_win64"),
        new("Steam", "steam"),
        new("Discord", "Discord"),
        new("Teamviewer", "TeamViewer"),
    ];

    var team = AppSearch.Find(apps, "team", []);
    Check(team.Select(a => a.Name).SequenceEqual(["TeamSpeak 3 Client", "Teamviewer", "Microsoft Teams", "Steam"]), "name starts, then word starts, then anywhere");
    Check(AppSearch.Find(apps, "ts3", []).Single().Program == "ts3client_win64", "program names match too");
    Check(AppSearch.Find(apps, "disc", ["Discord"]).Count == 0, "apps already on the list are left out");
    Check(AppSearch.Find(apps, "  ", []).Count == 0, "nothing typed, nothing found");
}

void MissingPresets()
{
    var missing = ChatApps.MissingPresets(ChatApps.Defaults.Where(p => p != "Discord" && p != "Zoom"));
    Check(missing.Select(p => p.Name).SequenceEqual(["Discord", "Zoom"]), "the two removed presets, in preset order");
    Check(ChatApps.PresetName("discord.exe") == "Discord" && ChatApps.PresetName("notepad") == null, "preset names by program");
}

void RecentPrograms()
{
    var recent = ChatApps.Remember(["chrome", "steam"], ["Discord.exe", "chrome"]);
    Check(recent!.SequenceEqual(["Discord", "chrome", "steam"]), "Discord is new and goes first; chrome keeps its place");
    Check(ChatApps.Remember(["chrome"], ["Chrome"]) == null, "nothing new, nothing to save");

    var many = Enumerable.Range(0, 40).Select(i => "app" + i).ToList();
    Check(ChatApps.Remember([], many)!.Count == ChatApps.RecentLimit, "the list is capped");
}

void RelayBufferOrder()
{
    var buffer = new RelayBuffer(frameBytes: 2, maxFrames: 4);
    buffer.Write([1, 1, 2, 2, 3]);   // a trailing half frame is ignored
    var out1 = new byte[2];
    Check(buffer.Read(out1) == 2 && out1.SequenceEqual(new byte[] { 1, 1 }), "oldest frame first");
    buffer.Write([3, 3, 4, 4, 5, 5]);   // wraps around the end
    var out2 = new byte[8];
    int read = buffer.Read(out2);
    Check(read == 8 && out2.SequenceEqual(new byte[] { 2, 2, 3, 3, 4, 4, 5, 5 }), "frames come out in order across the wrap");
    Check(buffer.Frames == 0 && buffer.Read(new byte[4]) == 0, "empty reads nothing; the caller plays silence");
}

void RelayBufferOverflow()
{
    var buffer = new RelayBuffer(frameBytes: 1, maxFrames: 3);
    buffer.Write([1, 2, 3]);
    buffer.Write([4, 5]);
    var all = new byte[3];
    buffer.Read(all);
    Check(all.SequenceEqual(new byte[] { 3, 4, 5 }) && buffer.DroppedFrames == 2, "the two oldest frames were dropped");
    buffer.Write([6, 7, 8, 9, 10]);
    buffer.Read(all);
    Check(all.SequenceEqual(new byte[] { 8, 9, 10 }), "a write bigger than the buffer keeps its newest part");
}

void RelayBufferTrim()
{
    var silence = new RelaySilence(16, isFloat: false);
    var buffer = new RelayBuffer(frameBytes: 2, maxFrames: 100);
    buffer.Write(new byte[2 * 30]);   // 30 silent frames
    Check(buffer.Trim(10, 50, silence.IsQuiet) == 20 && buffer.Frames == 10, "quiet excess beyond the target is skipped at once");

    var loud = new byte[2 * 30];
    for (int i = 0; i < loud.Length; i += 2)
    {
        BitConverter.GetBytes((short)8000).CopyTo(loud, i);
    }

    buffer.Clear();
    buffer.Write(loud);
    Check(buffer.Trim(10, 50, silence.IsQuiet) == 0 && buffer.Frames == 30, "loud excess under the ceiling is kept (no audible skip)");
    buffer.Write(loud);
    Check(buffer.Trim(10, 50, silence.IsQuiet) == 50 && buffer.Frames == 10, "past the ceiling it is dropped back to the target anyway");
}

void RelaySilenceLevels()
{
    var asFloat = new RelaySilence(32, isFloat: true);
    var hush = new byte[8];
    BitConverter.GetBytes(0.0005f).CopyTo(hush, 0);
    BitConverter.GetBytes(-0.0002f).CopyTo(hush, 4);
    Check(asFloat.IsQuiet(hush), "samples under -60 dB are silence");
    BitConverter.GetBytes(0.02f).CopyTo(hush, 4);
    Check(!asFloat.IsQuiet(hush), "quiet speech (-34 dB) is not");

    var pcm16 = new RelaySilence(16, isFloat: false);
    Check(pcm16.IsQuiet(BitConverter.GetBytes((short)-20)) && !pcm16.IsQuiet(BitConverter.GetBytes((short)-400)), "16-bit works the same way");
    Check(!new RelaySilence(8, isFloat: false).IsQuiet(new byte[4]), "an unknown format is never called quiet");
}

void CablePairing()
{
    var soft = ChatDevicePairing.SoftwareContainer;
    var cableIn = new AudioEndpoint("in", "CABLE Input", "VB-Audio Virtual Cable", soft);
    var cableOut = new AudioEndpoint("out", "CABLE Output", "VB-Audio Virtual Cable", soft);
    var sonarChat = new AudioEndpoint("sc", "SteelSeries Sonar - Chat", "SteelSeries Sonar Virtual Audio Device", soft);
    var sonarMic1 = new AudioEndpoint("m1", "SteelSeries Sonar - Microphone", "SteelSeries Sonar Virtual Audio Device", soft);
    var sonarMic2 = new AudioEndpoint("m2", "SteelSeries Sonar - Microphone", "SteelSeries Sonar Virtual Audio Device", soft);
    var arctis = Guid.NewGuid();
    var headphones = new AudioEndpoint("hp", "Headphones", "Arctis Nova 7X", arctis);
    var mic = new AudioEndpoint("mic", "Microphone", "Arctis Nova 7X", arctis);
    AudioEndpoint[] recording = [cableOut, sonarMic1, sonarMic2, mic];

    Check(ChatDevicePairing.ListenSideOf(cableIn, recording) == cableOut, "CABLE Input pairs with CABLE Output");
    Check(ChatDevicePairing.ListenSideOf(sonarChat, recording) == null, "Sonar's chat device beside two microphones is ambiguous");
    Check(ChatDevicePairing.ListenSideOf(headphones, recording) == null, "a real headset is never a chat device");
    Check(!ChatDevicePairing.IsVirtual(headphones) && ChatDevicePairing.IsVirtual(cableIn), "only software devices are offered");
}

void TestSounds()
{
    const int rate = 48000;
    var game = new float[rate * 3 * 2];
    var chat = new float[rate * 3 * 2];
    new TestSignal(TestChannel.Game, rate).Fill(game, 2);
    new TestSignal(TestChannel.Chat, rate).Fill(chat, 2);

    Check(game.All(v => Math.Abs(v) <= TestSignal.Level + 0.001f) && chat.All(v => Math.Abs(v) <= TestSignal.Level + 0.001f), "both stay within the test level");
    Check(Enumerable.Range(0, 6).All(s => game.Skip(s * rate).Take(rate).Any(v => Math.Abs(v) > 0.05f)), "the game hum never goes quiet");
    Check(Enumerable.Range(0, 2).All(c => chat.Skip(c * 3 * rate).Take(rate / 2).Any(v => Math.Abs(v) > 0.05f)), "the chat chime repeats every cycle");
    Check(game[0] == game[1] && chat[200] == chat[201], "every channel of a frame gets the same sample");

    // Two fills in a row continue the sound instead of restarting it.
    var signal = new TestSignal(TestChannel.Game, rate);
    var first = new float[100 * 2];
    var second = new float[100 * 2];
    signal.Fill(first, 2);
    signal.Fill(second, 2);
    Check(second[0] == game[200], "the second fill picks up where the first stopped");
}

void RenamedCablePairing()
{
    var soft = ChatDevicePairing.SoftwareContainer;
    var input = new AudioEndpoint("in", ChatDevicePairing.PlaybackName, "VB-Audio Virtual Cable", soft);
    var sixteen = new AudioEndpoint("16", "CABLE In 16ch", "VB-Audio Virtual Cable", soft);
    var output = new AudioEndpoint("out", ChatDevicePairing.RecordingName, "VB-Audio Virtual Cable", soft);
    var other = new AudioEndpoint("x", "Some Other Output", "VB-Audio Virtual Cable", soft);

    Check(ChatDevicePairing.ListenSideOf(input, [output, other]) == output, "the renamed recording side is found by its ChatMixr name");
    Check(ChatDevicePairing.Preference(input) > ChatDevicePairing.Preference(sixteen), "the renamed cable wins over the 16-channel twin");
}

void MicrophoneSuggestion()
{
    var soft = ChatDevicePairing.SoftwareContainer;
    var headset = Guid.NewGuid();
    var cable = new AudioEndpoint("c", ChatDevicePairing.RecordingName, "VB-Audio Virtual Cable", soft);
    var webcam = new AudioEndpoint("w", "Microphone", "Webcam", Guid.NewGuid());
    var headsetMic = new AudioEndpoint("h", "Microphone", "Arctis Nova 7X", headset);

    Check(ChatDevicePairing.SuggestedMicrophone([cable, webcam, headsetMic], headset) == headsetMic, "the headset in use's own microphone");
    Check(ChatDevicePairing.SuggestedMicrophone([cable, webcam], Guid.NewGuid()) == webcam, "else the first real microphone");
    Check(ChatDevicePairing.SuggestedMicrophone([cable], null) == null, "never the cable itself");
}

void BuiltInIsNotVirtual()
{
    // Device ids as measured: VB-Cable on a PC, an onboard-style sound card in the test VM (2026-11-22).
    var soft = ChatDevicePairing.SoftwareContainer;
    var cable = new AudioEndpoint("c", "CABLE Input", "VB-Audio Virtual Cable", soft, @"ROOT\MEDIA\0001");
    var swd = new AudioEndpoint("s", "Chat", "Some Virtual Device", soft, @"SWD\VIRTUALAUDIO\0001");
    var onboard = new AudioEndpoint("o", "Speakers", "High Definition Audio Device", soft,
        @"HDAUDIO\FUNC_01&VEN_1AF4&DEV_0012&SUBSYS_1AF40012&REV_1001\4&F1A043&0&0001");
    var onboardMic = new AudioEndpoint("om", "Microphone", "Realtek(R) Audio", soft, @"HDAUDIO\FUNC_01&VEN_10EC\1");
    var usb = new AudioEndpoint("u", "Headphones", "Arctis Nova 7X", Guid.NewGuid(), @"USB\VID_1038&PID_22A5&MI_00\8&1&0000");
    var unknownSoft = new AudioEndpoint("x", "CABLE Input", "VB-Audio Virtual Cable", soft);

    Check(ChatDevicePairing.IsVirtual(cable) && ChatDevicePairing.IsVirtual(swd), "root and software-enumerated devices are virtual");
    Check(!ChatDevicePairing.IsVirtual(onboard), "an onboard sound card in the PC's own container is listed");
    Check(!ChatDevicePairing.IsVirtual(usb), "a USB headset is listed");
    Check(ChatDevicePairing.IsVirtual(unknownSoft), "without a known adapter, the software container still counts as virtual");
    Check(ChatDevicePairing.ListenSideOf(onboard, [onboardMic]) == null, "onboard speakers never pair with the onboard microphone");
    Check(ChatDevicePairing.SuggestedMicrophone([cable, onboardMic], soft) == onboardMic, "the onboard microphone can be suggested");
}

void ChatAppMatching()
{
    string[] list = ["Discord", "ms-teams.exe"];
    Check(ChatApps.IsChat("discord", list), "case does not matter");
    Check(ChatApps.IsChat("Discord.EXE", list), ".exe is ignored on the program");
    Check(ChatApps.IsChat("ms-teams", list), ".exe is ignored on the list entry");
    Check(!ChatApps.IsChat("DiscordSetup", list), "a longer name is a different program");
    Check(ChatApps.Normalize("  Zoom.exe ") == "Zoom", "names are trimmed");
}

// ── Volume bookkeeping ──────────────────────────────────────────────────

void FirstSightScales()
{
    var tracker = new SessionVolumeTracker();
    float? set = tracker.Decide("s1", Key("game"), current: 0.8f, factor: 0.5f);

    Check(Near(set, 0.4f), "0.8 at half becomes 0.4");
    Check(Near(tracker.Baselines[Key("game")], 0.8f), "0.8 is remembered as the baseline");
    Check(tracker.BaselinesChanged, "the new baseline is marked for saving");
}

void WheelBackRestores()
{
    var tracker = new SessionVolumeTracker();
    tracker.Decide("s1", Key("game"), 0.8f, 0.25f);   // sets 0.2
    float? set = tracker.Decide("s1", Key("game"), 0.2f, 1f);

    Check(Near(set, 0.8f), "back at full the app returns to 0.8");
    Check(tracker.Decide("s1", Key("game"), 0.8f, 1f) == null, "nothing to do once it is right");
}

void UserChangeRebases()
{
    var tracker = new SessionVolumeTracker();
    tracker.Decide("s1", Key("game"), 1f, 0.5f);      // sets 0.5
    float? set = tracker.Decide("s1", Key("game"), 0.3f, 0.5f);   // the user dragged it to 0.3

    Check(set == null, "the user's level is left as it is");
    Check(Near(tracker.Baselines[Key("game")], 0.6f), "the baseline becomes 0.3 / 0.5 = 0.6");
    Check(Near(tracker.Decide("s1", Key("game"), 0.3f, 1f), 0.6f), "turning the wheel back gives 0.6, not 1");
}

void UserChangeAtZeroLeftAlone()
{
    var tracker = new SessionVolumeTracker();
    tracker.Decide("s1", Key("chat"), 0.9f, 0f);       // sets 0
    float? set = tracker.Decide("s1", Key("chat"), 0.4f, 0f);   // the user raised it anyway

    Check(set == null, "ChatMixr doesn't fight the user back to zero");
    Check(Near(tracker.Baselines[Key("chat")], 0.9f), "the baseline is kept, since 0.4 / 0 means nothing");
}

void SavedBaselineWins()
{
    var saved = new Dictionary<string, float> { [Key("game")] = 0.9f };
    var tracker = new SessionVolumeTracker(saved);

    // The crash left the app at 0.3; that must not become its baseline.
    float? set = tracker.Decide("s1", Key("game"), current: 0.3f, factor: 1f);
    Check(Near(set, 0.9f), "the app goes back to the saved 0.9");
}

void SecondSessionSharesBaseline()
{
    var tracker = new SessionVolumeTracker();
    tracker.Decide("s1", Key("game"), 0.6f, 0.5f);
    float? set = tracker.Decide("s2", Key("game"), current: 0.3f, factor: 0.5f);

    Check(set == null, "a second session already at baseline x factor is left alone");
    Check(Near(tracker.Baselines[Key("game")], 0.6f), "the shared baseline is still 0.6");
}

void ForgetRestored()
{
    var tracker = new SessionVolumeTracker();
    tracker.Decide("s1", Key("game"), 0.7f, 0.5f);
    tracker.Decide("s2", Key("closed"), 0.9f, 0.5f);   // an app that exits before ChatMixr does

    // On exit only the game app is still playing, so only it is put back.
    Check(tracker.RestoreTarget(Key("game")) is float target && Near(target, 0.7f), "the restore target is the baseline");
    tracker.BaselinesChanged = false;
    tracker.ForgetRestored();
    tracker.ForgetSessions();

    Check(!tracker.Baselines.ContainsKey(Key("game")) && tracker.BaselinesChanged, "the restored baseline is forgotten and marked for saving");
    Check(Near(tracker.Baselines[Key("closed")], 0.9f), "the closed app's baseline is kept, so the next start can undo its reduced volume");

    float? set = tracker.Decide("s1", Key("game"), 0.5f, 1f);
    Check(set == null && Near(tracker.Baselines[Key("game")], 0.5f), "the next run reads the restored app's level afresh");
}

// ── Game Bar widget pipe ────────────────────────────────────────────────

static void WidgetMessagesRoundTrip()
{
    var state = new WidgetState(
        "fr-FR",
        "Mixage sur 1 appareil",
        [new WidgetDevice("{0.0.0.00000000}.{a}", "Casque \"Nova\"", "\uE7F6", true, true, -40, "On · 79%", false, "Arctis Nova 7X Gen 2")],
        new WidgetVoiceChat(true, "Voice chat", "What it does.\n\nPick CABLE Input", "About Voice chat"),
        new WidgetLabels("Switch to", "In use", "Game", "Chat", "Set by the wheel"));

    string line = WidgetPipe.Encode(state);
    Check(!line.Contains('\n'), "a state is one line, so the reader can split on newlines");
    var back = WidgetPipe.DecodeState(line);
    Check(back is { Language: "fr-FR", Devices.Count: 1, VoiceChat.On: true }, "the state comes back whole");
    Check(back!.VoiceChat == state.VoiceChat, "the voice chat switch's help survives, line breaks and all");
    Check(back!.Devices[0] == state.Devices[0] && back.Labels == state.Labels, "devices and labels survive, quotes and all");
    Check(back.Devices[0].Adapter == "Arctis Nova 7X Gen 2", "the headset's own name reaches the widget, to tell two alike outputs apart");
    Check(WidgetPipe.DecodeState(WidgetPipe.Encode(state with { VoiceChat = null }))!.VoiceChat == null, "no cable means no voice chat switch");

    var slider = WidgetPipe.DecodeCommand(WidgetPipe.Encode(new WidgetCommand(WidgetCommand.Slider, "dev", -35)));
    Check(slider == new WidgetCommand(WidgetCommand.Slider, "dev", -35), "a slider command survives");
    var voice = WidgetPipe.DecodeCommand(WidgetPipe.Encode(new WidgetCommand(WidgetCommand.VoiceChat, On: true)));
    Check(voice is { Op: WidgetCommand.VoiceChat, On: true }, "a voice chat command needs no device");
}

static void WidgetRejectsBadCommands()
{
    Check(WidgetPipe.DecodeCommand("not json") == null, "text that isn't JSON is dropped");
    Check(WidgetPipe.DecodeCommand("{\"op\":\"format-disk\"}") == null, "an unknown command is dropped");
    Check(WidgetPipe.DecodeCommand("{\"op\":\"slider\",\"position\":10}") == null, "a slider command without a device is dropped");
    Check(WidgetPipe.DecodeCommand("{\"op\":\"switch\",\"deviceId\":\"\"}") == null, "a switch to an empty id is dropped");
    Check(WidgetPipe.DecodeCommand("null") == null, "a JSON null is dropped");

    string huge = "{\"op\":\"switch\",\"deviceId\":\"" + new string('x', WidgetPipe.MaxLineChars) + "\"}";
    Check(WidgetPipe.DecodeCommand(huge) == null, "a line past the limit is dropped unread");
    Check(WidgetPipe.DecodeState("[]") == null, "a state line of the wrong shape is dropped");
    Check(WidgetPipe.Name(1) != WidgetPipe.Name(2), "each Windows session has its own pipe");
}

// ── Helpers ─────────────────────────────────────────────────────────────

static MixLevels? Wheel(byte[] report) => ReceiverReport.Parse(report) is ReceiverReport.Wheel wheel ? wheel.Levels : null;

static string Key(string program) => SessionVolumeTracker.BaselineKey("{0.0.0.00000000}.{headphones}", program);

static byte[] Bytes(string hex) => hex.Split('-').Select(b => Convert.ToByte(b, 16)).ToArray();

static void AppContainerSidMatchesWindows()
{
    // Reported by Windows' DeriveAppContainerSidFromAppContainerName (outside the package) on 2026-11-22.
    const string Windows = "S-1-15-2-4252323268-1284870702-3891924070-2623001089-1217809038-424659308-2402436006";
    Check(AppContainerSid.FromName("TechnicallyReal.ChatMixr_gfb69tsnc4jnp") == Windows, "the dev package's SID matches Windows'");
    Check(AppContainerSid.FromName("technicallyreal.chatmixr_gfb69tsnc4jnp") == Windows, "case doesn't matter, as in Windows");
}
