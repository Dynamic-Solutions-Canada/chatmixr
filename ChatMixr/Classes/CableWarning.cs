using ChatMixr.Models;
using ChatMixr.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using WinUIAppKit.Localization;

namespace ChatMixr.Classes;

/// <summary>
/// The warning shown while VB-Cable is installed but Windows can't start its driver (often after a
/// Windows update), so in-game voice chat has nowhere to go. Shaped like <see cref="MicrophoneWarning"/>:
/// what is wrong, then what to do. Repair (<see cref="CableRepair"/>) comes first everywhere; the tray
/// popup has room for it alone, and once it has failed, its button opens the Chat apps page, which also
/// has a PC restart and VB-Audio's page for a reinstall.
/// </summary>
internal static class CableWarning
{
    /// <summary>The warning for a snapshot, or null when the cable isn't broken.</summary>
    /// <param name="snapshot">The engine's latest snapshot.</param>
    /// <param name="openChatApps">
    /// In the tray popup: closes the popup and opens the Chat apps page. Null on that page, which shows
    /// every step itself.
    /// </param>
    public static UIElement? Create(MixSnapshot snapshot, Action? openChatApps)
    {
        if (snapshot.CableFault is not { } fault)
        {
            return null;
        }

        var panel = new StackPanel { Spacing = 6 };
        panel.Children.Add(EmptyState.Create(fault.IsDisabled
            ? UiText.Get("cable-fault.disabled-warning")
            : UiText.Format("cable-fault.warning", ("code", fault.ProblemCode))));

        bool repairFailed = CableRepair.LastOutcome is CableRepairOutcome.StillBroken or CableRepairOutcome.Failed;
        if (repairFailed)
        {
            panel.Children.Add(EmptyState.Create(UiText.Get("cable-fault.repair-failed")));
        }

        var actions = new StackPanel { Spacing = 8, HorizontalAlignment = HorizontalAlignment.Left };
        panel.Children.Add(actions);

        // In the popup, one button: Repair, or once that has failed, the page with the other fixes.
        if (openChatApps != null)
        {
            actions.Children.Add(repairFailed
                ? CardRow.TextButton(UiText.Get("cable-fault.open"), UiText.Get("cable-fault.open"), null, openChatApps)
                : RepairButton(fault));
            return panel;
        }

        // On the page: Repair, then a PC restart (nothing downloaded), then VB-Audio's page for a
        // reinstall, which VB-Audio recommends when the driver stays broken.
        actions.Children.Add(RepairButton(fault));
        actions.Children.Add(CardRow.IconTextButton("\uE777", UiText.Get("cable-setup.restart"), () => _ = ChatDeviceSetup.RestartAsync()));
        actions.Children.Add(CardRow.IconTextButton("\uE8A7", UiText.Get("cable-fault.reinstall"), () => _ = ChatDeviceSetup.OpenDownloadPageAsync()));
        return panel;
    }

    /// <summary>Repair, with the shield glyph Windows uses for actions that ask for administrator rights; "Repairing…" and disabled while it runs.</summary>
    private static Button RepairButton(CableFault fault)
    {
        string label = UiText.Get(CableRepair.Running ? "cable-fault.repairing" : "cable-fault.repair");
        var button = CardRow.IconTextButton("\uEA18", label, () => _ = CableRepair.RunAsync(fault));
        button.IsEnabled = !CableRepair.Running;
        ToolTipService.SetToolTip(button, UiText.Get("cable-fault.repair-tip"));
        return button;
    }
}
