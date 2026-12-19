using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Screens.Edit;

namespace osu.Game.Rulesets.Cy2Osu;

public sealed class Cy2ModMuted : ModMuted<Pulse>;

// Keep lazer's settings and incompatibilities. Redirect the object hooks to
// Pulse and Target because the standard implementations expect osu! circles.
public sealed class Cy2ModMirror : OsuModMirror, IApplicableToHitObject
{
    internal bool Vertical => Reflection.Value is MirrorType.Vertical or MirrorType.Both;

    void IApplicableToHitObject.ApplyToHitObject(HitObject hitObject)
    {
        if (hitObject is not Pulse note) return;
        if (Vertical) note.Height = 1 - note.Height;
        if (Reflection.Value is MirrorType.Horizontal or MirrorType.Both)
        {
            note.Lane = 1 - note.Lane;
            // A chord shares its original lane array.
            note.ChordHoldLanes = note.ChordHoldLanes.Select(x => 1 - x).ToArray();
        }
    }
}

public sealed class Cy2ModSynesthesia : ModSynesthesia, IApplicableToBeatmap
{
    public void ApplyToBeatmap(IBeatmap beatmap)
    {
        var colours = new OsuColour();
        foreach (var note in beatmap.HitObjects.OfType<Pulse>())
            note.RhythmColour = BindableBeatDivisor.GetColourFor(beatmap.ControlPointInfo.GetClosestBeatDivisor(note.StartTime), colours);
    }
}

public sealed class Cy2ModFreezeFrame : OsuModFreezeFrame, IApplicableToBeatmap
{
    void IApplicableToBeatmap.ApplyToBeatmap(IBeatmap beatmap)
    {
        var sweep = new Sweep(beatmap.ControlPointInfo);
        var notes = beatmap.HitObjects.OfType<Pulse>();
        bool useCombos = notes.Skip(1).Any(n => n.NewCombo);
        double? start = null;
        double lastSweep = double.NaN;
        foreach (var note in notes)
        {
            // Maps without combo markers (including mania) reveal one sweep at a time.
            double current = sweep.SweepAtStart(note.StartTime);
            if (start == null || (useCombos ? note.NewCombo : current != lastSweep))
                start = note.StartTime;
            note.PreviewExtension = note.StartTime - start.Value;
            lastSweep = current;
        }
    }
}

public sealed class Cy2ModHidden : OsuModHidden
{
    protected override void ApplyIncreasedVisibilityState(DrawableHitObject drawable, ArmedState state)
    {
        if (drawable is Target target) target.HideApproach(OnlyFadeApproachCircles.Value, true);
    }

    protected override void ApplyNormalVisibilityState(DrawableHitObject drawable, ArmedState state)
    {
        if (drawable is Target target) target.HideApproach(OnlyFadeApproachCircles.Value, false);
    }
}

public sealed class Cy2ModGrow : OsuModGrow
{
    protected override void ApplyIncreasedVisibilityState(DrawableHitObject drawable, ArmedState state)
        => ApplyNormalVisibilityState(drawable, state);

    protected override void ApplyNormalVisibilityState(DrawableHitObject drawable, ArmedState state)
    {
        if (drawable is Target target) target.StartScale = StartScale.Value;
    }
}

public sealed class Cy2ModDeflate : OsuModDeflate
{
    protected override void ApplyIncreasedVisibilityState(DrawableHitObject drawable, ArmedState state)
        => ApplyNormalVisibilityState(drawable, state);

    protected override void ApplyNormalVisibilityState(DrawableHitObject drawable, ArmedState state)
    {
        if (drawable is Target target) target.StartScale = StartScale.Value;
    }
}
