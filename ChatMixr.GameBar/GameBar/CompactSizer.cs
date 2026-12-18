using System.Globalization;
using Microsoft.Gaming.XboxGameBar;
using Windows.Storage;
using Windows.UI.Core;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace ChatMixr.GameBar;

/// <summary>
/// Sizes the widget in Game Bar's compact mode, where the user can't resize widgets: Game Bar's own
/// panel width, and the height of what the widget shows (scrolling past <see cref="MaxHeight"/>).
/// Desktop mode is left alone, so the user's own size stands there.
/// <para>
/// Game Bar opens a widget at a size it remembers from the manifest as first installed (seen: the
/// old 340 x 360 after the manifest changed), so on each showing this asks at once for the height
/// that fitted last time, then measures again only once ChatMixr's devices are showing. That keeps
/// the wrong size to a brief flash, and the "not running" message at the usual size.
/// </para>
/// </summary>
internal sealed class CompactSizer
{
    /// <summary>Game Bar's compact panels' width (its compact minimum), which its own panels use.</summary>
    private const double Width = 464;

    /// <summary>The height's range: it fits what the widget shows, scrolling past the top.</summary>
    private const double MinHeight = 200, MaxHeight = 720;

    /// <summary>The height asked for before any has fitted: two headsets, two more devices and the voice chat switch.</summary>
    private const double FirstHeight = 580;

    /// <summary>How often per showing the height is asked for again when Game Bar doesn't keep it.</summary>
    private const int Retries = 3;

    /// <summary>Where the height that last fitted is kept, in the widget's own local settings.</summary>
    private const string SavedHeightKey = "compactHeight";

    private readonly XboxGameBarWidget _widget;
    private readonly Page _page;
    private readonly FrameworkElement _content;
    private readonly Func<bool> _showingMix;

    // The height last asked for, so an unchanged layout doesn't ask again.
    private double _asked = double.NaN;
    private int _retriesLeft = Retries;
    private bool _visible;

    // The height last saved, so states that change nothing don't write the settings again.
    private double _saved = double.NaN;

    /// <param name="widget">Game Bar's widget, which reports compact mode and takes the size.</param>
    /// <param name="page">The widget's page, whose height is the widget's.</param>
    /// <param name="content">The page's content, measured for the height it needs.</param>
    /// <param name="showingMix">True while ChatMixr's devices are showing, the only content measured.</param>
    public CompactSizer(XboxGameBarWidget widget, Page page, FrameworkElement content, Func<bool> showingMix)
    {
        _widget = widget;
        _page = page;
        _content = content;
        _showingMix = showingMix;
        _visible = widget.Visible;

        // Game Bar's events can arrive off the UI thread.
        widget.CompactModeEnabledChanged += (_, _) => OnUi(Show);
        widget.VisibleChanged += (_, _) => OnUi(OnVisibleChanged);
        page.Loaded += (_, _) => Show();
        page.SizeChanged += (_, _) => AskAgainIfNotKept();
    }

    /// <summary>What the widget shows changed: measure it once this layout is done.</summary>
    public void ContentChanged() => _ = _page.Dispatcher.RunAsync(CoreDispatcherPriority.Low, Fit);

    /// <summary>
    /// The widget is being shown (opened, compact mode turned on, or shown again): ask at once for
    /// the height that fitted last time, then fit what it shows.
    /// </summary>
    private void Show()
    {
        _retriesLeft = Retries;
        if (!_widget.CompactModeEnabled)
        {
            return;
        }

        Ask(SavedHeight());
        Fit();
    }

    /// <summary>Only a change to shown counts: Game Bar may lay the widget out again when it reappears.</summary>
    private void OnVisibleChanged()
    {
        bool visible = _widget.Visible;
        if (visible && !_visible)
        {
            Show();
        }

        _visible = visible;
    }

    /// <summary>Ask for the height ChatMixr's devices need, when they are showing.</summary>
    private void Fit()
    {
        if (!_widget.CompactModeEnabled || !_showingMix())
        {
            return;
        }

        double height = Math.Clamp(Math.Ceiling(ContentHeight()), MinHeight, MaxHeight);
        Ask(height);
        if (height != _saved)
        {
            _saved = height;
            Save(height);
        }
    }

    /// <summary>
    /// Game Bar sized the page to something other than what was asked for: ask again, a few times
    /// per showing at most, so a size Game Bar keeps overriding (a short screen) can't loop.
    /// </summary>
    private void AskAgainIfNotKept()
    {
        if (!_widget.CompactModeEnabled || double.IsNaN(_asked) || _retriesLeft <= 0 || _page.ActualHeight <= 0)
        {
            return;
        }

        if (Math.Abs(_page.ActualHeight - _asked) < 2)
        {
            return;
        }

        _retriesLeft--;
        WidgetLog.Info($"compact size not kept ({_page.ActualHeight:0} shown, {_asked} asked); asking again");
        double height = _asked;
        _asked = double.NaN;
        Ask(height);
    }

    /// <summary>Ask Game Bar for this height at the compact width, unless it was the last asked for.</summary>
    private async void Ask(double height)
    {
        // Runs from UI callbacks, where an exception would end the whole package.
        try
        {
            if (Math.Abs(height - _asked) < 1)
            {
                return;
            }

            _asked = height;
            bool resized = await _widget.TryResizeWindowAsync(new Windows.Foundation.Size(Width, height));
            WidgetLog.Info($"compact size {Width} x {height} {(resized ? "asked" : "declined")}; page {_page.ActualWidth:0} x {_page.ActualHeight:0}");
            if (!resized)
            {
                // Not remembered, so the next change asks again.
                _asked = double.NaN;
            }
        }
        catch (Exception ex)
        {
            WidgetLog.Error("sizing the widget for compact mode", ex);
        }
    }

    /// <summary>
    /// The height the content needs at the compact width, unscrolled: measured with no height limit
    /// (the device list's scroller then asks for its whole list), then left to lay out as before. The
    /// compact width, not the page's, since the page may still be at another size.
    /// </summary>
    private double ContentHeight()
    {
        _content.Measure(new Windows.Foundation.Size(Width, double.PositiveInfinity));
        double height = _content.DesiredSize.Height;
        _content.InvalidateMeasure();
        return height;
    }

    /// <summary>The height that fitted last time, or <see cref="FirstHeight"/>.</summary>
    private static double SavedHeight()
    {
        try
        {
            // Kept as text: a boxed number read back through the AOT projection is one more cast to trust.
            if (ApplicationData.Current.LocalSettings.Values[SavedHeightKey] is string text
                && double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double height))
            {
                return Math.Clamp(height, MinHeight, MaxHeight);
            }
        }
        catch (Exception ex)
        {
            WidgetLog.Error("reading the saved compact height", ex);
        }

        return FirstHeight;
    }

    /// <summary>Remember the height that fitted, for the next showing.</summary>
    private static void Save(double height)
    {
        try
        {
            ApplicationData.Current.LocalSettings.Values[SavedHeightKey] = height.ToString(CultureInfo.InvariantCulture);
        }
        catch (Exception ex)
        {
            WidgetLog.Error("saving the compact height", ex);
        }
    }

    /// <summary>Run on the page's UI thread.</summary>
    private void OnUi(Action action) => _ = _page.Dispatcher.RunAsync(CoreDispatcherPriority.Normal, () => action());
}
