using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Osu.Mods;

namespace osu.Game.Rulesets.Cy2Osu;

public class Cy2ModHardRock : ModHardRock, IApplicableToHitObject
{
    // Match standard's OD adjustment without changing mania columns or the custom approach.
    public override void ApplyToDifficulty(BeatmapDifficulty difficulty)
    {
        var adjusted = difficulty.Clone();
        new OsuModHardRock().ApplyToDifficulty(adjusted);
        difficulty.OverallDifficulty = adjusted.OverallDifficulty;
    }

    public void ApplyToHitObject(HitObject hitObject)
    {
        if (hitObject is Pulse note) note.Appearance = NoteAppearance.HardRock;
    }
}
