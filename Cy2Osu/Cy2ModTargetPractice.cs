using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Beatmaps;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

// Run the native beat generator on a temporary osu! chart before lazer applies
// defaults, per-object mods and scoring to the resulting Cy2Osu! targets.
public sealed class Cy2ModTargetPractice : Mod, IHasSeed, IHidesApproachCircles, IApplicableAfterBeatmapConversion,
    IApplicableToDifficulty, IApplicableToHealthProcessor, IApplicableFailOverride, IApplicableToDrawableRuleset<Pulse>
{
    private readonly OsuModTargetPractice standard = new();
    public override string Name => standard.Name;
    public override string Acronym => standard.Acronym;
    public override ModType Type => standard.Type;
    public override IconUsage? Icon => standard.Icon;
    public override LocalisableString Description => standard.Description;
    public override Type[] IncompatibleMods => [..standard.IncompatibleMods, typeof(ModDifficultyAdjust)];

    [SettingSource("Seed", "Reuse a seed to repeat the target positions.",
        SettingControlType = typeof(osu.Game.Overlays.Settings.SettingsNumberBox))]
    public Bindable<int?> Seed => standard.Seed;

    [SettingSource("Metronome", "Play a metronome on the beat.")]
    public Bindable<bool> Metronome => standard.Metronome;

    public bool PerformFail() => standard.PerformFail();
    public bool RestartOnFail => standard.RestartOnFail;
    public void ApplyToHealthProcessor(HealthProcessor processor) => standard.ApplyToHealthProcessor(processor);
    public void ApplyToDifficulty(BeatmapDifficulty difficulty) => standard.ApplyToDifficulty(difficulty);

    public void ApplyToBeatmap(IBeatmap beatmap)
    {
        if (beatmap is not Beatmap<Pulse> chart || chart.HitObjects.Count == 0) return;
        var source = new OsuBeatmap
        {
            BeatmapInfo = chart.BeatmapInfo,
            ControlPointInfo = chart.ControlPointInfo,
            Breaks = chart.Breaks
        };
        if (source.ControlPointInfo.TimingPoints.Count == 0)
        {
            // The sweep also uses 120 BPM when no timing points are available.
            source.ControlPointInfo = new ControlPointInfo();
            source.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 500 });
        }
        foreach (var note in chart.HitObjects)
            source.HitObjects.Add(new HitCircle
            {
                StartTime = note.StartTime, Position = new Vector2(note.Lane * 512, note.Height * 384),
                NewCombo = note.NewCombo, Samples = note.Samples
            });
        var last = chart.HitObjects.MaxBy(n => n.EndTime);
        if (last.EndTime > source.HitObjects[^1].StartTime)
            source.HitObjects.Add(new HitCircle { StartTime = last.EndTime, Samples = last.Samples });

        var first = source.HitObjects[0];
        standard.ApplyToBeatmap(source);
        // A map shorter than one grid interval may have no beat inside its playable span.
        if (source.HitObjects.Count == 0) source.HitObjects.Add(first);
        var sweep = new Sweep(chart.ControlPointInfo);
        var difficulty = chart.Difficulty.Clone();
        ApplyToDifficulty(difficulty);
        var appearance = chart.HitObjects[0].Appearance.WithApproachRate(difficulty.ApproachRate);
        chart.HitObjects = source.HitObjects.Select(target => new Pulse
        {
            StartTime = target.StartTime, EndTime = target.StartTime, NewCombo = target.NewCombo,
            Height = sweep.At(target.StartTime), Lane = target.Position.X / 512,
            PracticeBeatLength = source.ControlPointInfo.TimingPointAt(target.StartTime).BeatLength,
            Appearance = appearance, Samples = target.Samples
        }).ToList();
        NoteLayout.Arrange(chart.HitObjects, sweep);
    }

    public void ApplyToDrawableRuleset(DrawableRuleset<Pulse> ruleset)
    {
        if (Metronome.Value && ruleset.Beatmap.HitObjects.FirstOrDefault() is Pulse first)
            ruleset.Overlays.Add(new MetronomeBeat(first.StartTime));
    }
}
