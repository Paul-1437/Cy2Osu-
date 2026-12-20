using osu.Framework.Bindables;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Framework.Testing;
using osu.Game.Localisation;
using osu.Game.Overlays;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections.Maintenance;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Cy2Osu;

internal static class ReplayMaintenance
{
    internal static void Observe(OsuGame game, DialogOverlay overlay, ScoreManager scores)
    {
        overlay.OnUpdate += _ =>
        {
            if (overlay.CurrentDialog is not MassDeleteConfirmationDialog dialog || !dialog.IsLoaded ||
                dialog.BodyText != DeleteConfirmationContentStrings.Scores) return;
            var button = game.ChildrenOfType<ScoreSettings>().SelectMany(s => s.ChildrenOfType<SettingsButtonV2>())
                .FirstOrDefault(b => b.Text == MaintenanceSettingsStrings.DeleteAllScores);
            if (button != null)
                Attach(dialog, button, () => scores.Query(s => !s.DeletePending) == null, () =>
                {
                    LocalReplays.DeleteAll();
                    if (game.ScreenStack.CurrentScreen is ReplayBrowser browser) browser.Refresh();
                });
        };
    }

    internal static void Attach(MassDeleteConfirmationDialog dialog, SettingsButtonV2 button, Func<bool> empty, Action clear)
    {
        if (dialog.BodyText != DeleteConfirmationContentStrings.Scores) return;
        var confirm = dialog.Buttons.OfType<PopupDialogDangerousButton>().FirstOrDefault();
        if (confirm == null) return;
        dialog.BodyText = LocalisableString.Interpolate($"{dialog.BodyText}\nThis also deletes all local Cy2Osu! recordings and their timing data.");
        // Native confirmation disables the button while ScoreManager deletes asynchronously.
        confirm.Action += () =>
        {
            if (!button.Enabled.Value) button.Enabled.ValueChanged += finished;
        };

        void finished(ValueChangedEvent<bool> change)
        {
            if (!change.NewValue) return;
            button.Enabled.ValueChanged -= finished;
            try
            {
                if (empty()) clear();
            }
            catch (Exception ex) { Logger.Error(ex, "Could not finish clearing Cy2Osu! recordings."); }
        }
    }
}
