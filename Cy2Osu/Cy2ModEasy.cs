using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Rulesets.Cy2Osu;

public sealed class Cy2ModEasy : OsuModEasy, IApplicableToBeatmapConverter
{
    public override void ApplyToDifficulty(BeatmapDifficulty difficulty)
    {
        // Mania uses circle size for its column count. Cy2Osu! sizes notes separately.
        float columns = difficulty.CircleSize;
        base.ApplyToDifficulty(difficulty);
        difficulty.CircleSize = columns;
    }

    public void ApplyToBeatmapConverter(IBeatmapConverter converter)
    {
        if (converter is not ChartConverter chart) return;
        // Layout runs before lazer applies difficulty mods to the converted chart.
        var difficulty = chart.Beatmap.Difficulty.Clone();
        ApplyToDifficulty(difficulty);
        chart.Windows = new PulseWindows(difficulty.OverallDifficulty);
        chart.Appearance = NoteAppearance.Normal.WithApproachRate(difficulty.ApproachRate) with { Diameter = 164 };
    }
}
