using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Osu.Scoring;

namespace osu.Game.Rulesets.Cy2Osu;

// Integrate tempo changes so the scan never jumps when BPM changes.
public sealed class Sweep
{
    private readonly double[] times, lengths, beats;
    private readonly bool inverted;

    public Sweep(ControlPointInfo info, bool inverted = false)
    {
        this.inverted = inverted;
        var points = info.TimingPoints;
        times = points.Select(p => p.Time).ToArray();
        lengths = points.Select(p => Math.Max(1, p.BeatLength)).ToArray();
        beats = new double[times.Length];
        for (int i = 1; i < times.Length; i++)
            beats[i] = beats[i - 1] + (times[i] - times[i - 1]) / lengths[i - 1];
    }

    public double BeatAt(double ms)
    {
        int i = Array.BinarySearch(times, ms);
        if (i < 0) i = Math.Max(0, ~i - 1);
        return times.Length == 0 ? ms / 500 : beats[i] + (ms - times[i]) / lengths[i];
    }

    public const float Margin = .08f;
    private const float travel = 1 - 2 * Margin;
    private const double beatsPerSweep = 4;
    private const double rounding = .5;

    private double phase(double ms)
    {
        double cycle = BeatAt(ms) / (2 * beatsPerSweep);
        return cycle - Math.Floor(cycle);
    }

    public float At(double ms)
    {
        float y = Margin + travel * (float)(1 - Math.Abs(2 * phase(ms) - 1));
        return inverted ? 1 - y : y;
    }

    // Notes at a reversal belong to the outgoing sweep, including rounded timestamps.
    internal double SweepAtStart(double ms) => Math.Floor(BeatAt(ms + rounding) / beatsPerSweep);
    public bool IsMovingDown(double ms) => (SweepAtStart(ms) % 2 == 0) != inverted;

    public readonly record struct Rail(float Start, float End, bool Full)
    {
        public float Length => Math.Abs(End - Start);
    }

    public Rail HoldRail(double start, double end)
    {
        if (end <= start) return new Rail(At(start), At(start), false);
        // Require motion on both sides of a turn. Legacy timestamps are rounded
        // to milliseconds, so a turn within half a millisecond of an endpoint counts as contact.
        double firstTurn = SweepAtStart(start) + 1;
        if (firstTurn >= BeatAt(end - rounding) / beatsPerSweep)
            return new Rail(At(start), At(end), false);

        bool down = (firstTurn % 2 != 0) != inverted;
        return down ? new Rail(Margin, 1 - Margin, true) : new Rail(1 - Margin, Margin, true);
    }
}

public class Pulse : HitObject, IHasDuration
{
    public float Lane, Height;
    public NoteAppearance Appearance = NoteAppearance.Normal;
    public float Diameter => Appearance.Diameter;
    public float Clearance = float.PositiveInfinity;
    public float RingDiameter => Math.Max(Diameter, Clearance * .94f);
    public float[] ChordHoldLanes = [];
    public int ChordSize = 1;
    public bool Chain;
    internal bool NewCombo;
    internal double PreviewExtension;
    internal osu.Framework.Graphics.Colour4? RhythmColour;
    internal double? PracticeBeatLength;
    public double HitRadiusMs => HitWindows?.WindowFor(HitResult.Meh) ?? PulseWindows.DefaultRadius;
    public double EndTime { get; set; }
    public double Duration { get => EndTime - StartTime; set => EndTime = StartTime + value; }
    public override Judgement CreateJudgement() => new Judgement();
    protected override HitWindows CreateHitWindows() => new PulseWindows();
}

// Lazer's HUD discovers the meter range from the playable hit objects.
public sealed class PulseWindows : HitWindows
{
    private readonly OsuHitWindows standard = new();
    public static readonly double DefaultRadius = new PulseWindows().WindowFor(HitResult.Meh);

    public PulseWindows(double accuracy = 5) => SetDifficulty(accuracy);

    public override bool IsHitResultAllowed(HitResult result) => result is HitResult.Miss or HitResult.Meh or HitResult.Good or HitResult.Perfect;
    public override void SetDifficulty(double difficulty) => standard.SetDifficulty(difficulty);
    public override double WindowFor(HitResult result) => result switch
    {
        HitResult.Perfect => standard.WindowFor(HitResult.Great),
        HitResult.Good => standard.WindowFor(HitResult.Ok),
        HitResult.Meh or HitResult.Miss => standard.WindowFor(result),
        _ => 0
    };
}

public sealed class Cy2Beatmap : Beatmap<Pulse>
{
    public override IEnumerable<BeatmapStatistic> GetStatistics()
    {
        var sweep = new Sweep(ControlPointInfo);
        int taps = 0, shortHolds = 0, longHolds = 0;
        foreach (var note in HitObjects)
        {
            if (note.Duration <= 0) taps++;
            else if (sweep.HoldRail(note.StartTime, note.EndTime).Full) longHolds++;
            else shortHolds++;
        }

        int total = Math.Max(1, HitObjects.Count);
        yield return statistic("Taps", taps, BeatmapStatisticsIconType.Circles);
        yield return statistic("Short Holds", shortHolds, BeatmapStatisticsIconType.Sliders);
        yield return statistic("Long Holds", longHolds, BeatmapStatisticsIconType.Spinners);

        BeatmapStatistic statistic(string name, int count, BeatmapStatisticsIconType icon) => new()
        {
            Name = name, Content = count.ToString(), BarDisplayLength = (float)count / total,
            CreateIcon = () => new BeatmapStatisticIcon(icon)
        };
    }
}

public class ChartConverter(IBeatmap source, Ruleset ruleset) : BeatmapConverter<Pulse>(source, ruleset)
{
    public NoteAppearance Appearance { get; set; } = NoteAppearance.Normal;
    public PulseWindows Windows { get; set; } = new(source.Difficulty.OverallDifficulty);

    protected override Beatmap<Pulse> CreateBeatmap() => new Cy2Beatmap();

    public override bool CanConvert() => Beatmap.HitObjects.All(h => h is ManiaHitObject or IHasPosition);

    protected override IEnumerable<Pulse> ConvertHitObject(HitObject original, IBeatmap beatmap, CancellationToken token)
    {
        float x = original is ManiaHitObject m
            ? (m.Column + .5f) / Math.Max(1, MathF.Round(beatmap.Difficulty.CircleSize))
            : ((IHasPosition)original).X / 512;
        // Lazer can provide raw legacy objects before the native mania converter runs.
        if (original is not ManiaHitObject && beatmap.BeatmapInfo.Ruleset?.ShortName == "mania")
        {
            float columns = Math.Max(1, MathF.Round(beatmap.Difficulty.CircleSize));
            x = (Math.Clamp(MathF.Floor(x * columns), 0, columns - 1) + .5f) / columns;
        }
        yield return new Pulse
        {
            Appearance = Appearance,
            HitWindows = Windows,
            Lane = Math.Clamp(x, .05f, .95f),
            StartTime = original.StartTime,
            NewCombo = original is IHasComboInformation { NewCombo: true },
            EndTime = original is IHasDuration d ? Math.Max(d.EndTime, original.StartTime) : original.StartTime,
            Samples = original.Samples
        };
    }

    // Only simultaneous starts share the four-note limit. An earlier hold
    // can continue through a chord without removing any of its notes.
    public static void LimitChords(List<Pulse> notes)
    {
        double last = double.NaN;
        int count = 0;
        notes.RemoveAll(note =>
        {
            if (note.StartTime != last)
            {
                last = note.StartTime;
                count = 0;
            }
            return ++count > 4;
        });
    }

    protected override Beatmap<Pulse> ConvertBeatmap(IBeatmap original, CancellationToken token)
    {
        var chart = base.ConvertBeatmap(original, token);
        var sweep = new Sweep(original.ControlPointInfo);
        var notes = chart.HitObjects;
        LimitChords(notes);
        foreach (var note in notes)
        {
            token.ThrowIfCancellationRequested();
            note.Height = sweep.At(note.StartTime);
        }
        int run = 0;
        for (int i = 0; i < notes.Count; i++)
        {
            var n = notes[i];
            bool single = n.Duration == 0 && (i == 0 || notes[i-1].StartTime != n.StartTime)
                && (i + 1 == notes.Count || notes[i+1].StartTime != n.StartTime);
            if (!single) { run = 0; continue; }
            run = run > 0 && n.StartTime - notes[i-1].StartTime <= 140
                && Math.Abs(n.Lane - notes[i-1].Lane) <= .30f ? run + 1 : 1;
            if (run >= 4) n.Chain = notes[i-1].Chain = notes[i-2].Chain = notes[i-3].Chain = true;
        }
        // Classify chains from musical patterns before resolving visual collisions.
        NoteLayout.Arrange(notes, sweep, token);
        // Cache the final lanes for Target.Accepts so Aim tests the positions players see.
        foreach (var chord in notes.GroupBy(n => n.StartTime))
        {
            if (chord.Count() == 1) continue;
            var holds = chord.Where(n => n.Duration > 0).Select(n => n.Lane).ToArray();
            foreach (var n in chord)
            {
                n.ChordHoldLanes = holds;
                n.ChordSize = chord.Count();
            }
        }

        return chart;
    }
}
