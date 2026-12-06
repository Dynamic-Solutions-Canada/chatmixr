using ChatMixr.Models;
using ChatMixr.Services;
using WinUIAppKit.EspHome;

namespace ChatMixr.Classes;

/// <summary>
/// ChatMixr's side of Home Assistant control (Settings, off by default): which entities the PC shows as an ESPHome
/// device, what they read, and what Home Assistant's commands do. The kit's <see cref="EspHomeHost"/> runs the
/// connection; this class only maps the popup's state to entities and carries commands out through
/// <see cref="DeviceActions"/> and <see cref="AppOptions"/>, as the popup and the Game Bar widget do, so the same rules
/// hold (a wheel sets its own mix, Switch to brings calls and the microphone along, an off headset can't be picked).
/// <list type="bullet">
/// <item>Output device (select): the devices the popup lists, in its order; the one in use is selected, and picking
/// another is the popup's Switch to.</item>
/// <item>Game-Chat mix (number, -100 all game to 100 all chat): the slider of the device in use, or where its wheel
/// is; unknown until a wheel has been read. A wheel device ignores it.</item>
/// <item>In-game voice chat (switch): listed only while a virtual cable is installed.</item>
/// <item>Auto-switch headsets (switch): the General page's switch of the same name.</item>
/// </list>
/// Entity names are fixed English, never translated, because Home Assistant builds entity ids from them.
/// </summary>
internal sealed class HomeAssistantLink : IEspHomeEntitySource, IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    // Keys and names are permanent once shipped: Home Assistant identifies each entity by them.
    private const uint DeviceKey = 1, MixKey = 2, VoiceChatKey = 3, AutoSwitchKey = 4;

    /// <summary>ChatMixr's own port in the family's block, 6720 to 6729 (TRAY-12, D-136).</summary>
    public const int PreferredPort = 6722;

    private readonly MixEngine _engine;
    private bool _started;

    /// <summary>The setting last handed to the host, so a failed start isn't retried on every mix change.</summary>
    private bool? _applied;

    /// <summary>
    /// Every option name a device has had while ChatMixr runs. Until Home Assistant re-reads the list after a rename,
    /// it still offers the old name; a pick of it must still find the device.
    /// </summary>
    private readonly Dictionary<string, string> _knownOptions = new(StringComparer.Ordinal);

    /// <summary>Creates the link and its host, turned off until the engine has looked at the devices.</summary>
    /// <param name="engine">The mixer whose snapshot the entities show.</param>
    /// <param name="dispatcher">The UI thread's dispatcher.</param>
    public HomeAssistantLink(MixEngine engine, Microsoft.UI.Dispatching.DispatcherQueue dispatcher)
    {
        _engine = engine;
        var options = new EspHomeHostOptions(
            SettingsManager.Credentials,
            "home-assistant",
            NodePrefix: "chatmixr",
            ProductName: "ChatMixr",
            Manufacturer: "Dynamic Solutions",
            PreferredPort: PreferredPort);
        Host = new EspHomeHost(dispatcher, options, this);

        _engine.Changed += Sync;
        DeviceActions.HiddenChanged += Sync;
        DeviceActions.InGameVoiceChatChanged += Sync;
        AppOptions.Changed += Sync;
        SettingsManager.WasReset += Sync;
    }

    /// <summary>The connection, for the Settings page's Home Assistant row.</summary>
    public EspHomeHost Host { get; }

    /// <summary>
    /// Follows the setting and the mix. The host starts only once the engine has looked at the devices, so Home
    /// Assistant's first read lists them rather than an empty select it would have to re-read moments later.
    /// </summary>
    public void Sync()
    {
        if (!_started && !_engine.Snapshot.HasScanned)
        {
            return;
        }

        _started = true;
        bool wanted = SettingsManager.Current.HomeAssistant;
        if (_applied != wanted)
        {
            _applied = wanted;
            Host.SetEnabled(wanted);
        }

        Host.Refresh();
    }

    /// <summary>Stops listening and withdraws the advertisement. Part of the exit steps.</summary>
    public void Dispose()
    {
        _engine.Changed -= Sync;
        DeviceActions.HiddenChanged -= Sync;
        DeviceActions.InGameVoiceChatChanged -= Sync;
        AppOptions.Changed -= Sync;
        SettingsManager.WasReset -= Sync;
        Host.Dispose();
    }

    // ── IEspHomeEntitySource (UI thread) ───────────────────────────────

    public IReadOnlyList<EspHomeEntity> Entities
    {
        get
        {
            var entities = new List<EspHomeEntity>
            {
                new EspHomeSelect(DeviceKey, "output_device", "Output device", "mdi:speaker", Devices().Options),
                new EspHomeNumber(MixKey, "game_chat_mix", "Game-Chat mix", "mdi:tune-variant", SliderMix.Min, SliderMix.Max, 1, ""),
            };

            if (_engine.Snapshot.CableName != null)
            {
                entities.Add(new EspHomeSwitch(VoiceChatKey, "in_game_voice_chat", "In-game voice chat", "mdi:account-voice"));
            }

            entities.Add(new EspHomeSwitch(AutoSwitchKey, "auto_switch_headsets", "Auto-switch headsets", "mdi:headset"));
            return entities;
        }
    }

    public IReadOnlyList<EspHomeState> States
    {
        get
        {
            var inUse = InUse();
            var states = new List<EspHomeState>
            {
                new EspHomeSelectState(DeviceKey, Devices().OptionFor(inUse?.Id)),
                new EspHomeNumberState(MixKey, inUse == null ? null : PositionOf(inUse)),
                new EspHomeSwitchState(AutoSwitchKey, SettingsManager.Current.AutoSwitchHeadsets),
            };

            if (_engine.Snapshot.CableName != null)
            {
                states.Add(new EspHomeSwitchState(VoiceChatKey, SettingsManager.Current.InGameVoiceChat));
            }

            return states;
        }
    }

    /// <summary>Home Assistant picked an output device: the popup's Switch to, offered the same way.</summary>
    public void Select(uint key, string option)
    {
        if (key != DeviceKey)
        {
            return;
        }

        string? id = Devices().IdFor(option) ?? _knownOptions.GetValueOrDefault(option);
        var device = Listed().FirstOrDefault(d => string.Equals(d.Id, id, StringComparison.OrdinalIgnoreCase));
        if (device == null)
        {
            Logger.Info("Home Assistant picked '{Option}', which isn't listed now; ignored", option);
            return;
        }

        if (device.IsDefault || device.Headset is { On: false })
        {
            return;   // already in use, or a headset that's off (the popup offers no Switch to for either)
        }

        Logger.Info("Home Assistant switched to '{Device}'", device.EndpointName);
        DeviceActions.SwitchTo(device.Id, SwitchScope.Follow);
    }

    /// <summary>Home Assistant moved the mix: the slider of the device in use, unless its wheel sets it.</summary>
    public void SetNumber(uint key, float value)
    {
        if (key != MixKey || InUse() is not { } device || device.HasWheel || float.IsNaN(value))
        {
            return;
        }

        int position = SliderMix.Snap((int)Math.Round(Math.Clamp(value, SliderMix.Min, SliderMix.Max)));
        DeviceActions.SetSlider(device.Id, position);
    }

    /// <summary>Home Assistant turned in-game voice chat or headset auto-switching on or off.</summary>
    public void SetSwitch(uint key, bool on)
    {
        switch (key)
        {
            case VoiceChatKey when _engine.Snapshot.CableName != null:
                DeviceActions.SetInGameVoiceChat(on);
                break;

            case AutoSwitchKey:
                AppOptions.SetAutoSwitch(on);
                break;
        }
    }

    // ── Helpers ────────────────────────────────────────────────────────

    /// <summary>The devices the popup lists, in its order.</summary>
    private List<OutputDevice> Listed() => DeviceList.Visible(_engine.Snapshot);

    /// <summary>The select's options as they are now, remembering each name for <see cref="Select"/>.</summary>
    private DeviceOptions Devices()
    {
        var options = DeviceOptions.From(Listed().Select(d => (d.Id, d.EndpointName)));
        foreach (string option in options.Options)
        {
            _knownOptions[option] = options.IdFor(option)!;
        }

        return options;
    }

    /// <summary>The device Windows sends games and media to, when the popup lists it.</summary>
    private OutputDevice? InUse() => Listed().FirstOrDefault(d => d.IsDefault);

    /// <summary>Where the device's mix sits: its saved slider, or its wheel; null for a wheel not read yet.</summary>
    private static float? PositionOf(OutputDevice device)
    {
        if (device.HasWheel)
        {
            return device.Levels is { } levels ? SliderMix.PositionOf(levels) : null;
        }

        return SettingsManager.Current.SliderPositions.GetValueOrDefault(device.Id);
    }
}
