using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;

namespace osu.Game.Rulesets.Cy2Osu;

public class Cy2ModHardRock : ModHardRock, IApplicableToHitObject
{
    public override LocalisableString Description => "Smaller notes appear 550 ms before the beat.";

    // Circle size encodes the source mania column count. Leave it and the timing windows intact.
    public override void ApplyToDifficulty(BeatmapDifficulty difficulty) { }

    public void ApplyToHitObject(HitObject hitObject)
    {
        if (hitObject is Pulse note) note.Appearance = NoteAppearance.HardRock;
    }
}
