using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Cy2Osu;

// Use lazer's HP and OD settings, plus AR. Circle size belongs to mania conversion.
public sealed class Cy2ModDifficultyAdjust : ModDifficultyAdjust, IApplicableToBeatmapConverter
{
    [SettingSource("Approach Rate", "Higher values make notes appear closer to the beat.",
        LAST_SETTING_ORDER + 1, SettingControlType = typeof(DifficultyAdjustSettingsControl))]
    public DifficultyBindable ApproachRate { get; } = new()
    {
        Precision = .1f, MinValue = 0, MaxValue = 10, ExtendedMinValue = -10, ExtendedMaxValue = 11,
        ReadCurrentFromDifficulty = d => d.ApproachRate
    };

    public override string ExtendedIconInformation => ApproachRate.IsDefault ? base.ExtendedIconInformation :
        IsExactlyOneSettingChanged(DrainRate, OverallDifficulty, ApproachRate) ? $"AR{ApproachRate.Value:0.0}" : string.Empty;

    public override IEnumerable<(LocalisableString setting, LocalisableString value)> SettingDescription
    {
        get
        {
            foreach (var setting in base.SettingDescription) yield return setting;
            if (ApproachRate.Value is float ar) yield return ("Approach rate", $"{ar:N1}");
        }
    }

    protected override void ApplySettings(BeatmapDifficulty difficulty)
    {
        base.ApplySettings(difficulty);
        if (ApproachRate.Value is float ar) difficulty.ApproachRate = ar;
    }

    public void ApplyToBeatmapConverter(IBeatmapConverter converter)
    {
        if (converter is not ChartConverter chart) return;
        if (OverallDifficulty.Value is float od) chart.Windows = new PulseWindows(od);
        if (ApproachRate.Value is float ar)
        {
            double approach = IBeatmapDifficultyInfo.DifficultyRangeInt(ar, OsuHitObject.PREEMPT_RANGE);
            chart.Appearance = NoteAppearance.Normal with
            {
                Approach = approach,
                FadeIn = Math.Min(NoteAppearance.Normal.FadeIn, approach * .8)
            };
        }
    }
}
