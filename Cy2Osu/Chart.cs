using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Osu.Scoring;

namespace osu.Game.Rulesets.Cy2Osu;

internal enum SweepLength { Double = 2, Normal = 4, Half = 8 }

// Integrate tempo changes so the sweep never jumps when BPM changes.
public sealed class Sweep
{
    private readonly double[] times, lengths, beats;
    private readonly bool inverted;

    internal static Sweep For(IBeatmap map, bool inverted = false) =>
        new(map.ControlPointInfo, inverted, (map as Cy2Beatmap)?.Length ?? SweepLength.Normal);

    public Sweep(ControlPointInfo info, bool inverted = false, bool doubleLength = false)
        : this(info, inverted, doubleLength ? SweepLength.Double : SweepLength.Normal) { }

    internal Sweep(ControlPointInfo info, bool inverted, SweepLength length)
    {
        this.inverted = inverted;
        beatsPerSweep = (int)length;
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

    // Map signed travel to the equivalent point on the original four-beat
    // sweep. Unfolded beats keep advancing through turns and vertical mirrors.
    private double mapTravel(double anchor, double time, double factor)
    {
        if (factor == 1) return time;
        if (times.Length == 0) return anchor + (time - anchor) * factor;
        double origin = BeatAt(anchor);
        double beat = origin + (BeatAt(time) - origin) * factor;
        int i = Array.BinarySearch(beats, beat);
        if (i < 0) i = Math.Max(0, ~i - 1);
        return times[i] + (beat - beats[i]) * lengths[i];
    }

    internal double VisualOffset(double anchor, double time) =>
        mapTravel(anchor, time, 4 / beatsPerSweep) - anchor;

    internal double TimeAtOffset(double anchor, double offset) =>
        mapTravel(anchor, anchor + offset, beatsPerSweep / 4);

    internal bool SlowerThanNormal => beatsPerSweep > 4;

    public const float Margin = .08f;
    private const float travel = 1 - 2 * Margin;
    private readonly double beatsPerSweep;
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
        double firstTurn = SweepAtStart(start) + 1;
        double lastTurn = Math.Ceiling(BeatAt(end - rounding) / beatsPerSweep) - 1;
        if (firstTurn > lastTurn)
            return new Rail(At(start), At(end), false);

        // A turn needs visible travel beyond the head on both sides. Use the
        // layout reference so window size and Hard Rock cannot change the chart.
        double clearance = NoteAppearance.Normal.Diameter / (2 * NoteLayout.Height * travel);
        double before = firstTurn - BeatAt(start) / beatsPerSweep;
        double after = BeatAt(end) / beatsPerSweep - lastTurn;
        bool down = (firstTurn % 2 != 0) != inverted;
        float boundary = down ? 1 - Margin : Margin;

        if (firstTurn == lastTurn && Math.Min(before, after) <= clearance)
        {
            // Keep the head fixed. Equal excursions would give identical endpoints,
            // so use the incoming leg on ties and let the short bar reach the turn.
            return new Rail(At(start), before >= after ? boundary : At(end), false);
        }

        // Two obscured turns can bracket a single visible edge-to-edge sweep.
        if (lastTurn == firstTurn + 1 && before <= clearance && after <= clearance)
            return new Rail(At(start), down ? Margin : 1 - Margin, false);

        return down ? new Rail(Margin, 1 - Margin, true) : new Rail(1 - Margin, Margin, true);
    }
}

public class Pulse : HitObject, IHasDuration
{
    public float Lane, Height;
    public NoteAppearance Appearance = NoteAppearance.Normal;
    public float Diameter => Appearance.Diameter;
    public int ChordSize = 1;
    public bool Chain;
    internal bool NewCombo;
    internal double PreviewExtension;
    internal Sweep SlowSweep;
    internal double PreviewDuration
    {
        get
        {
            double first = StartTime - PreviewExtension;
            return SlowSweep == null ? Appearance.Approach + PreviewExtension
                : StartTime - SlowSweep.TimeAtOffset(first, -Appearance.Approach);
        }
    }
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
    internal SweepLength Length { get; init; } = SweepLength.Normal;

    public override IEnumerable<BeatmapStatistic> GetStatistics()
    {
        var sweep = Sweep.For(this);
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

    internal bool HoldOff { get; set; }
    internal SweepLength Length { get; set; } = SweepLength.Normal;

    protected override Beatmap<Pulse> CreateBeatmap() => new Cy2Beatmap { Length = Length };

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
        var sweep = Sweep.For(chart);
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
        if (original.BeatmapInfo.Ruleset?.ShortName == "osu")
            addDoubles(notes, sweep, original.ControlPointInfo.TimingPoints.Count > 0, token);

        // Preserve the original starts, doubles and links. Remove tails before
        // layout so converted holds behave like ordinary taps in both modes.
        if (HoldOff)
            foreach (var note in notes)
                if (note.Duration > 0) note.EndTime = note.StartTime;

        // Classify chains from musical patterns before resolving visual collisions.
        NoteLayout.Arrange(notes, sweep, token);
        foreach (var chord in notes.GroupBy(n => n.StartTime))
        {
            int size = chord.Count();
            foreach (var n in chord) n.ChordSize = size;
        }

        return chart;
    }

    // Evaluate the original sequence so adding a partner never changes later eligibility.
    private static void addDoubles(List<Pulse> notes, Sweep sweep, bool timed, CancellationToken token)
    {
        const double clearance = 180;
        double previousEnd = double.NegativeInfinity, lastDouble = double.NegativeInfinity;
        var result = new List<Pulse>(notes.Count);
        for (int i = 0; i < notes.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            var note = notes[i];
            result.Add(note);
            double beat = sweep.BeatAt(note.StartTime);
            double next = i + 1 < notes.Count ? notes[i + 1].StartTime : double.PositiveInfinity;
            bool isolated = note.StartTime - previousEnd >= clearance && next - note.EndTime >= clearance;
            previousEnd = Math.Max(previousEnd, note.EndTime);
            bool accent = note.NewCombo || (timed && Math.Abs(beat - 8 * Math.Round(beat / 8)) <= .01);
            if (!isolated || note.Chain || !accent || beat - lastDouble < 3.99) continue;

            lastDouble = beat;
            result.Add(new Pulse
            {
                StartTime = note.StartTime, EndTime = note.EndTime, Height = note.Height,
                Lane = note.Lane < .5f ? note.Lane + .4f : note.Lane - .4f,
                Appearance = note.Appearance, HitWindows = note.HitWindows
            });
        }
        notes.Clear();
        notes.AddRange(result);
    }
}
