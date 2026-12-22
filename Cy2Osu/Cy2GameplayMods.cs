using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Graphics;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Screens.Edit;

namespace osu.Game.Rulesets.Cy2Osu;

public sealed class Cy2ModDoubleLength : Mod, IApplicableToBeatmapConverter
{
    public override Type[] IncompatibleMods => [typeof(Cy2ModHalfLength)];
    public override string Name => "Double Length";
    public override string Acronym => "DL";
    public override bool Ranked => true;
    public override ModType Type => ModType.Conversion;
    public override IconUsage? Icon => ModIcons.DoubleLength;
    public override LocalisableString Description => "The judgement line crosses the field in two beats instead of four.";

    public void ApplyToBeatmapConverter(IBeatmapConverter converter)
    {
        if (converter is ChartConverter chart) chart.Length = SweepLength.Double;
    }
}

public sealed class Cy2ModHalfLength : Mod, IApplicableToBeatmapConverter
{
    public override string Name => "Half Length";
    public override string Acronym => "HL";
    public override ModType Type => ModType.Fun;
    public override IconUsage? Icon => ModIcons.HalfLength;
    public override Type[] IncompatibleMods => [typeof(Cy2ModDoubleLength)];
    public override LocalisableString Description => "The judgement line takes eight beats to cross the field. Music speed stays the same.";

    public void ApplyToBeatmapConverter(IBeatmapConverter converter)
    {
        if (converter is ChartConverter chart) chart.Length = SweepLength.Half;
    }
}

public sealed class Cy2ModHoldOff : Mod, IApplicableToBeatmapConverter
{
    private static readonly Mania.Mods.ManiaModHoldOff reference = new();
    public override string Name => reference.Name;
    public override string Acronym => reference.Acronym;
    public override ModType Type => reference.Type;
    public override IconUsage? Icon => reference.Icon;
    public override LocalisableString Description => reference.Description;

    public void ApplyToBeatmapConverter(IBeatmapConverter converter)
    {
        if (converter is ChartConverter chart) chart.HoldOff = true;
    }
}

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
            note.Lane = 1 - note.Lane;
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
        var sweep = Sweep.For(beatmap);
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
