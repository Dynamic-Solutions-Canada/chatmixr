namespace ChatMixr.Models;

/// <summary>
/// The capture demo's sound devices, in memory: what <c>AudioSessions</c> and <c>AudioPolicy</c> read
/// and change instead of Windows while the demo is on. Built once from a <see cref="DemoFixture"/>;
/// every change (defaults, names, visibility, device and app volumes) lives here only, so nothing a
/// capture does reaches the PC's own sound settings. Never calls Windows, so the Linux harness tests it.
/// <para>
/// Thread-safe: the engine's audio thread does almost all of it, but a lock keeps a stray call from
/// another thread from seeing a half-made change. Visits (<see cref="ForEachSession"/>) run outside the
/// lock, so a visit may set a session's volume.
/// </para>
/// </summary>
public sealed class DemoAudio
{
    /// <summary>Windows' roles (ERole): console (games and system sounds), multimedia, and communications (calls).</summary>
    public const int RoleConsole = 0, RoleMultimedia = 1, RoleCommunications = 2;

    private readonly object _gate = new();
    private readonly List<Endpoint> _playback;
    private readonly List<Endpoint> _recording;
    private readonly List<Session> _sessions;

    /// <summary>The default endpoint id per direction and role.</summary>
    private readonly Dictionary<(bool Recording, int Role), string> _defaults = new();

    private DemoAudio(List<Endpoint> playback, List<Endpoint> recording, List<Session> sessions)
    {
        _playback = playback;
        _recording = recording;
        _sessions = sessions;
    }

    /// <summary>
    /// Build the devices, sessions and defaults a fixture describes. The fixture should have no
    /// <see cref="DemoFixture.Problems"/>; a default naming no device is left unset.
    /// </summary>
    public static DemoAudio From(DemoFixture fixture)
    {
        var playback = fixture.Playback.Select(e => new Endpoint(e)).ToList();
        var recording = fixture.Recording.Select(e => new Endpoint(e)).ToList();
        var sessions = fixture.Sessions
            .Select((s, index) => new Session($"capture-demo-session-{index}", s.Program, s.Endpoint, s.Volume / 100f, s.Playing))
            .ToList();
        var audio = new DemoAudio(playback, recording, sessions);
        audio.SetStartingDefaults(fixture.Defaults);
        return audio;
    }

    /// <summary>
    /// The defaults at start: games and media on <see cref="DemoDefaults.Output"/>, calls on
    /// <see cref="DemoDefaults.Calls"/> (else with games and media), the microphone for every role;
    /// each one missing falls back to the first device of its direction.
    /// </summary>
    private void SetStartingDefaults(DemoDefaults defaults)
    {
        string? output = defaults.Output ?? _playback.FirstOrDefault()?.Info.Id;
        string? calls = defaults.Calls ?? output;
        string? microphone = defaults.Microphone ?? _recording.FirstOrDefault()?.Info.Id;
        if (output != null)
        {
            SetDefault(output, [RoleConsole, RoleMultimedia]);
        }

        if (calls != null)
        {
            SetDefault(calls, [RoleCommunications]);
        }

        if (microphone != null)
        {
            SetDefault(microphone, [RoleConsole, RoleMultimedia, RoleCommunications]);
        }
    }

    // ── Reads ───────────────────────────────────────────────────────────
    /// <summary>The playback endpoints shown in Windows, in the fixture's order.</summary>
    public List<OutputInfo> ListOutputs() => List(_playback, visible: true);

    /// <summary>The playback endpoints hidden (disabled) through <see cref="SetVisible"/>.</summary>
    public List<OutputInfo> ListDisabledOutputs() => List(_playback, visible: false);

    /// <summary>The recording endpoints shown in Windows.</summary>
    public List<OutputInfo> ListRecording() => List(_recording, visible: true);

    private List<OutputInfo> List(List<Endpoint> endpoints, bool visible)
    {
        lock (_gate)
        {
            return endpoints.Where(e => e.Visible == visible).Select(e => e.Info).ToList();
        }
    }

    /// <summary>The default endpoint for a direction and role, or null when there is none.</summary>
    /// <param name="recording">True for the microphone side, false for playback.</param>
    /// <param name="role">One of the role constants.</param>
    public string? DefaultId(bool recording, int role)
    {
        lock (_gate)
        {
            return _defaults.GetValueOrDefault((recording, role));
        }
    }

    /// <summary>A device's own volume (0 to 1) and mute, or null for an unknown device.</summary>
    public (float Volume, bool Muted)? DeviceVolume(string endpointId)
    {
        lock (_gate)
        {
            return FindAny(endpointId) is { } endpoint ? (endpoint.Volume, endpoint.Muted) : null;
        }
    }

    /// <summary>
    /// Visit every app session on a playback endpoint. Each session keeps its volume here, so the
    /// engine's scaling is seen on the next visit like a real app's.
    /// </summary>
    public void ForEachSession(string endpointId, Action<IAppSession> visit)
    {
        List<Session> on;
        lock (_gate)
        {
            on = _sessions.Where(s => Same(s.EndpointId, endpointId)).ToList();
        }

        foreach (var session in on)
        {
            visit(session);
        }
    }

    /// <summary>True when any session on the endpoint is playing.</summary>
    public bool AnyActiveSession(string endpointId)
    {
        lock (_gate)
        {
            return _sessions.Any(s => Same(s.EndpointId, endpointId) && s.IsPlaying);
        }
    }

    // ── Changes (in memory only) ────────────────────────────────────────
    /// <summary>Set a device's own volume, 0 to 1 (clamped). Nothing happens for an unknown device.</summary>
    public void SetDeviceVolume(string endpointId, float level)
    {
        lock (_gate)
        {
            if (FindAny(endpointId) is { } endpoint)
            {
                endpoint.Volume = Math.Clamp(level, 0f, 1f);
            }
        }
    }

    /// <summary>Mute or unmute a device. Nothing happens for an unknown device.</summary>
    public void SetDeviceMute(string endpointId, bool muted)
    {
        lock (_gate)
        {
            if (FindAny(endpointId) is { } endpoint)
            {
                endpoint.Muted = muted;
            }
        }
    }

    /// <summary>
    /// Make an endpoint the default for the given roles in its own direction (playback or recording,
    /// found from the id, as Windows does). False for an unknown endpoint.
    /// </summary>
    public bool SetDefault(string endpointId, IEnumerable<int> roles)
    {
        lock (_gate)
        {
            bool isRecording;
            if (Find(_playback, endpointId) != null)
            {
                isRecording = false;
            }
            else if (Find(_recording, endpointId) != null)
            {
                isRecording = true;
            }
            else
            {
                return false;
            }

            foreach (int role in roles)
            {
                _defaults[(isRecording, role)] = endpointId;
            }

            return true;
        }
    }

    /// <summary>Rename an endpoint's own name; its full name follows, as in Windows. False for an unknown endpoint.</summary>
    public bool Rename(string endpointId, string name)
    {
        lock (_gate)
        {
            if (FindAny(endpointId) is not { } endpoint)
            {
                return false;
            }

            endpoint.Info = endpoint.Info with
            {
                EndpointName = name,
                Name = OutputInfo.FullName(name, endpoint.Info.AdapterName),
            };
            return true;
        }
    }

    /// <summary>Show or hide (disable) an endpoint. False for an unknown endpoint.</summary>
    public bool SetVisible(string endpointId, bool visible)
    {
        lock (_gate)
        {
            if (FindAny(endpointId) is not { } endpoint)
            {
                return false;
            }

            endpoint.Visible = visible;
            return true;
        }
    }

    // ── Helpers ─────────────────────────────────────────────────────────
    private Endpoint? FindAny(string endpointId) => Find(_playback, endpointId) ?? Find(_recording, endpointId);

    private static Endpoint? Find(List<Endpoint> endpoints, string endpointId) =>
        endpoints.FirstOrDefault(e => Same(e.Info.Id, endpointId));

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    /// <summary>One endpoint and the state Windows would keep for it.</summary>
    private sealed class Endpoint(DemoEndpoint fixture)
    {
        public OutputInfo Info { get; set; } = new(
            fixture.Id,
            OutputInfo.FullName(fixture.EndpointName, fixture.AdapterName),
            fixture.ContainerId,
            fixture.Kind,
            fixture.EndpointName,
            fixture.AdapterName,
            fixture.AdapterDevice);

        public float Volume { get; set; } = fixture.Volume / 100f;

        public bool Muted { get; set; } = fixture.Muted;

        public bool Visible { get; set; } = true;
    }

    /// <summary>One app's session; its volume is kept here and clamped as Windows clamps it.</summary>
    private sealed class Session(string sessionId, string programName, string endpointId, float volume, bool isPlaying) : IAppSession
    {
        private float _volume = Math.Clamp(volume, 0f, 1f);

        public string SessionId { get; } = sessionId;

        public string ProgramName { get; } = programName;

        public string EndpointId { get; } = endpointId;

        public bool IsPlaying { get; } = isPlaying;

        public float Volume
        {
            get => Volatile.Read(ref _volume);
            set => Volatile.Write(ref _volume, Math.Clamp(value, 0f, 1f));
        }
    }
}
