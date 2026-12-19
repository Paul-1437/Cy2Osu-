using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Mania.Objects;
using osu.Game.Rulesets.Objects;
using osu.Game.Rulesets.Objects.Types;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Rulesets.Cy2Osu;

// Integrate tempo changes so the scan never jumps when BPM changes.
public sealed class Sweep
{
    private readonly double[] times, lengths, beats;

    public Sweep(ControlPointInfo info)
    {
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

    private double phase(double ms)
    {
        double cycle = BeatAt(ms) / (2 * beatsPerSweep);
        return cycle - Math.Floor(cycle);
    }

    public float At(double ms) => Margin + travel * (float)(1 - Math.Abs(2 * phase(ms) - 1));

    // Unfold the sweep at turnarounds. Subtracting the two Y positions would
    // make a hold that ends at its starting height disappear.
    public float HoldSpan(double start, double end)
    {
        float length = travel * (float)((BeatAt(end) - BeatAt(start)) / beatsPerSweep);
        float y = At(start);
        bool down = phase(start) < .5;
        float room = down ? 1 - y : y;
        if (length > room && room < .5f)
        {
            down = !down;
            room = 1 - room;
        }
        return Math.Min(length, room) * (down ? 1 : -1);
    }
}

public class Pulse : HitObject, IHasDuration
{
    public float Lane, Height;
    public float Clearance = float.PositiveInfinity;
    public float MaxDiameter(float width, float height) =>
        Clearance * .94f * Math.Min(width / NoteLayout.Width, height / NoteLayout.Height);
    public float[] ChordHoldLanes = [];
    public int ChordSize = 1;
    public bool Chain;
    public double EndTime { get; set; }
    public double Duration { get => EndTime - StartTime; set => EndTime = StartTime + value; }
    public override Judgement CreateJudgement() => new Judgement();
    protected override HitWindows CreateHitWindows() => new PulseWindows();
}

// Lazer's HUD discovers the meter range from the playable hit objects.
public sealed class PulseWindows : HitWindows
{
    public const double Radius = 85;
    public override bool IsHitResultAllowed(HitResult result) => result is HitResult.Miss or HitResult.Meh or HitResult.Good or HitResult.Perfect;
    public override void SetDifficulty(double difficulty) { }
    public override double WindowFor(HitResult result) => result switch
    {
        HitResult.Perfect => 30,
        HitResult.Good => 60,
        HitResult.Meh or HitResult.Miss => Radius,
        _ => 0
    };
}

public class ChartConverter(IBeatmap source, Ruleset ruleset) : BeatmapConverter<Pulse>(source, ruleset)
{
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
            Lane = Math.Clamp(x, .05f, .95f),
            StartTime = original.StartTime,
            EndTime = original is IHasDuration d ? Math.Max(d.EndTime, original.StartTime) : original.StartTime,
            Samples = original.Samples
        };
    }

    protected override Beatmap<Pulse> ConvertBeatmap(IBeatmap original, CancellationToken token)
    {
        var chart = base.ConvertBeatmap(original, token);
        var sweep = new Sweep(original.ControlPointInfo);
        var ends = new List<double>(4);
        var notes = chart.HitObjects;
        // Keep earlier columns first. Reserve a key until each long note ends.
        notes.RemoveAll(n =>
        {
            token.ThrowIfCancellationRequested();
            ends.RemoveAll(t => t < n.StartTime);
            if (ends.Count == 4) return true;
            ends.Add(n.EndTime);
            n.Height = sweep.At(n.StartTime);
            return false;
        });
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
