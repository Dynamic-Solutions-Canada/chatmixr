namespace ChatMixr.Models;

/// <summary>
/// An active audio endpoint (playback or recording), as the mix engine reads it from Windows or from the
/// capture demo's fake devices. Kept apart from the Core Audio code so the Linux harness can link it.
/// </summary>
/// <param name="Id">Windows' endpoint id, stable while the device stays on the same port.</param>
/// <param name="Name">The name Windows shows, for example "Headphones (Arctis Nova 7X)".</param>
/// <param name="ContainerId">The physical device it belongs to (matches a receiver's HID container), or null.</param>
/// <param name="Kind">What kind of device it is.</param>
/// <param name="EndpointName">The endpoint's own name, for example "Headphones" or "CABLE Input".</param>
/// <param name="AdapterName">The device it belongs to, for example "Arctis Nova 7X".</param>
/// <param name="AdapterDevice">That device's Windows instance id, for example "ROOT\MEDIA\0001"; null when unknown.</param>
public sealed record OutputInfo(string Id, string Name, Guid? ContainerId, OutputKind Kind, string EndpointName, string AdapterName, string? AdapterDevice)
{
    /// <summary>The endpoint as the chat device pairing sees it.</summary>
    public AudioEndpoint ForPairing => new(Id, EndpointName, AdapterName, ContainerId, AdapterDevice);

    /// <summary>
    /// The full name Windows builds from an endpoint's own name and its device's: "Headphones (Arctis
    /// Nova 7X)", or the endpoint's name alone when the device has none.
    /// </summary>
    public static string FullName(string endpointName, string adapterName) =>
        adapterName.Length > 0 ? $"{endpointName} ({adapterName})" : endpointName;
}

/// <summary>One app's audio on an endpoint, valid only during the visit that handed it out.</summary>
public interface IAppSession
{
    /// <summary>Windows' identifier for this session instance.</summary>
    string SessionId { get; }

    /// <summary>The program's name without ".exe", for example "Discord".</summary>
    string ProgramName { get; }

    /// <summary>The session's own volume, 0 to 1.</summary>
    float Volume { get; set; }

    /// <summary>True while the app is playing sound; false for a session it opened and left idle.</summary>
    bool IsPlaying { get; }
}
