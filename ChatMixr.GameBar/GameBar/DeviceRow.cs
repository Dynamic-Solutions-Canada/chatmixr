using ChatMixr.Models;
using Windows.UI.Text;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Automation;
using Windows.UI.Xaml.Controls;
using Windows.UI.Xaml.Controls.Primitives;

namespace ChatMixr.GameBar;

/// <summary>The styles a <see cref="DeviceRow"/> is built with, from WidgetPage.xaml.</summary>
/// <param name="Card">The card's surface.</param>
/// <param name="Indicator">The bar at the card's left edge.</param>
/// <param name="IndicatorCurrent">That bar on the device in use.</param>
/// <param name="Icon">The kind icon.</param>
/// <param name="IconCurrent">That icon on the device in use.</param>
/// <param name="Secondary">The caption under the name.</param>
/// <param name="Tertiary">The device the output belongs to.</param>
internal sealed record DeviceRowStyles(Style Card, Style Indicator, Style IndicatorCurrent, Style Icon, Style IconCurrent, Style Secondary, Style Tertiary);

/// <summary>
/// One device in the widget, as a card like the popup's: the indicator bar (accent on the device in
/// use), its icon, its name with the device it belongs to and its caption under it, Switch to, and its
/// Game-to-Chat slider, read-only on a headset whose wheel sets it. Updated in place, so a drag in
/// progress isn't interrupted by the state it causes.
/// </summary>
internal sealed class DeviceRow
{
    /// <summary>
    /// After the user moves the slider, ChatMixr's states keep repeating the position until it has
    /// applied the move; for this long the slider keeps the user's position instead.
    /// </summary>
    private static readonly TimeSpan LocalHold = TimeSpan.FromSeconds(1);

    private readonly DeviceRowStyles _styles;
    private readonly Border _indicator = new();
    private readonly FontIcon _icon = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _name = new() { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _adapter = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _caption = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Button _switch = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _game = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _chat = new() { FontSize = 12, VerticalAlignment = VerticalAlignment.Center };
    private readonly Slider _slider = new()
    {
        Minimum = SliderMix.Min,
        Maximum = SliderMix.Max,
        StepFrequency = 1,
        SmallChange = SliderMix.KeyStep,
        LargeChange = SliderMix.KeyStep,
        TickFrequency = SliderMix.Max,
        TickPlacement = TickPlacement.Outside,
        ThumbToolTipValueConverter = new LevelsBubble(),   // the levels while dragging, not -100 to 100
        Margin = new Thickness(8, 0, 8, 0),
    };

    private readonly Action<WidgetCommand> _send;
    private bool _updating;
    private DateTime _lastLocalMove;

    /// <summary>The device's endpoint id.</summary>
    public string DeviceId { get; private set; } = "";

    /// <summary>The row's content, to add to the list.</summary>
    public UIElement View { get; }

    /// <param name="send">Sends a command to ChatMixr.</param>
    /// <param name="styles">The page's styles for the card and its parts.</param>
    public DeviceRow(Action<WidgetCommand> send, DeviceRowStyles styles)
    {
        _send = send;
        _styles = styles;
        _adapter.Style = styles.Tertiary;
        _caption.Style = styles.Secondary;

        // The name, then the device it belongs to, then the caption, as the popup's card lists them.
        var text = new StackPanel { Spacing = 1, Margin = new Thickness(12, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(_name);
        text.Children.Add(_adapter);
        text.Children.Add(_caption);

        var header = new Grid();
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(text, 1);
        Grid.SetColumn(_switch, 2);
        header.Children.Add(_icon);
        header.Children.Add(text);
        header.Children.Add(_switch);

        var mix = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        mix.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        mix.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        mix.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_slider, 1);
        Grid.SetColumn(_chat, 2);
        mix.Children.Add(_game);
        mix.Children.Add(_slider);
        mix.Children.Add(_chat);

        var content = new StackPanel();
        content.Children.Add(header);
        content.Children.Add(mix);

        // The indicator bar down the left edge, then everything else.
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(content, 1);
        body.Children.Add(_indicator);
        body.Children.Add(content);

        View = new Border { Style = styles.Card, Child = body };
        SetCurrent(false);

        _switch.Click += (_, _) => _send(new WidgetCommand(WidgetCommand.Switch, DeviceId));
        _slider.ValueChanged += OnSliderMoved;
    }

    /// <summary>Show a device's latest state.</summary>
    public void Update(WidgetDevice device, WidgetLabels labels)
    {
        DeviceId = device.Id;
        _icon.Glyph = device.Glyph;
        _name.Text = device.Name;
        _adapter.Text = device.Adapter;
        _adapter.Visibility = device.Adapter.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        _caption.Text = device.Caption;
        _caption.Visibility = device.Caption.Length > 0 ? Visibility.Visible : Visibility.Collapsed;

        // The device in use is marked by the accent bar and icon, as in the popup; screen readers hear
        // "In use" with its name instead.
        SetCurrent(device.InUse);
        string fullName = device.Adapter.Length > 0 ? $"{device.Name} ({device.Adapter})" : device.Name;
        AutomationProperties.SetName(_name, device.InUse ? $"{fullName}, {labels.InUse}" : fullName);

        _switch.Content = labels.SwitchTo;
        _switch.IsEnabled = device.CanSwitch;
        _switch.Visibility = device.InUse ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(_switch, $"{labels.SwitchTo}: {fullName}");

        _game.Text = labels.Game;
        _chat.Text = labels.Chat;
        _slider.IsEnabled = !device.HasWheel;
        ToolTipService.SetToolTip(_slider, device.HasWheel ? labels.WheelSets : null);
        AutomationProperties.SetName(_slider, $"{fullName}: {labels.Game} / {labels.Chat}");

        // Keep the user's own position while ChatMixr catches up with it.
        if (DateTime.UtcNow - _lastLocalMove > LocalHold)
        {
            _updating = true;
            _slider.Value = device.Position;
            _updating = false;
        }
    }

    /// <summary>Mark the card as the device in use (accent bar and icon) or not.</summary>
    private void SetCurrent(bool current)
    {
        _indicator.Style = current ? _styles.IndicatorCurrent : _styles.Indicator;
        _icon.Style = current ? _styles.IconCurrent : _styles.Icon;
    }

    /// <summary>The user moved the slider: snap to the middle near it, as the popup does, and tell ChatMixr.</summary>
    private void OnSliderMoved(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_updating)
        {
            return;
        }

        int position = SliderMix.Snap((int)Math.Round(e.NewValue));
        _lastLocalMove = DateTime.UtcNow;
        if (position != (int)Math.Round(e.NewValue))
        {
            _updating = true;
            _slider.Value = position;
            _updating = false;
        }

        _send(new WidgetCommand(WidgetCommand.Slider, DeviceId, position));
    }
}
