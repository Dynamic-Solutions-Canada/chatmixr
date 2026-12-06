namespace ChatMixr.Models;

/// <summary>
/// The listed devices as the options of Home Assistant's "Output device" select, in the user's order, and the device
/// behind each option. Home Assistant needs distinct options, so a repeated name (two identical headsets) gets
/// " (2)", " (3)" and so on, in Home Assistant only, and a blank name shows as "Device". No WinUI or Windows calls,
/// so the mixing harness tests it.
/// </summary>
public sealed class DeviceOptions
{
    private readonly Dictionary<string, string> _idByOption;

    private DeviceOptions(IReadOnlyList<string> options, Dictionary<string, string> idByOption)
    {
        Options = options;
        _idByOption = idByOption;
    }

    /// <summary>The option texts, in the devices' order.</summary>
    public IReadOnlyList<string> Options { get; }

    /// <summary>Builds the options from the devices the popup lists.</summary>
    /// <param name="devices">Each device's endpoint id and the name the popup shows, in the popup's order.</param>
    public static DeviceOptions From(IEnumerable<(string Id, string Name)> devices)
    {
        var options = new List<string>();
        var ids = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (id, name) in devices)
        {
            string label = string.IsNullOrWhiteSpace(name) ? "Device" : name.Trim();
            string option = label;
            for (int n = 2; ids.ContainsKey(option); n++)
            {
                option = $"{label} ({n})";
            }

            options.Add(option);
            ids[option] = id;
        }

        return new DeviceOptions(options, ids);
    }

    /// <summary>The id of the device behind <paramref name="option"/>, or null when it is not one of these options.</summary>
    public string? IdFor(string option) => _idByOption.GetValueOrDefault(option);

    /// <summary>The option showing device <paramref name="id"/>, or null when it is not among them.</summary>
    public string? OptionFor(string? id) =>
        id == null ? null : _idByOption.FirstOrDefault(kv => string.Equals(kv.Value, id, StringComparison.OrdinalIgnoreCase)).Key;
}
