using osu.Game.Beatmaps;
using osu.Game.Rulesets.Osu.Objects;

namespace osu.Game.Rulesets.Cy2Osu;

public readonly record struct NoteAppearance(float Diameter, double Approach)
{
    public static readonly NoteAppearance Normal = new(136, 1000);
    public static readonly NoteAppearance HardRock = new(84, 550);

    public double FadeIn => Approach * .36;
    public double ShortBarFade => Approach * .72;
    public double HeadFade => Approach * .90;
    public double RingDelay => Approach * .20;
    public double GrowthCheckpoint => Approach * .23;
    public double ContractionStart => Approach * .18;
    public double ContractionEnd => Approach * .02;

    public NoteAppearance WithApproachRate(float ar)
    {
        double approach = IBeatmapDifficultyInfo.DifficultyRangeInt(ar, OsuHitObject.PREEMPT_RANGE);
        return this with { Approach = approach };
    }

    public float Opacity(double timeUntilHit)
    {
        float t = (float)Math.Clamp((Approach - timeUntilHit) / FadeIn, 0, 1);
        return t * t * (3 - 2 * t);
    }
}

// Reserve space for normal notes so enabling Hard Rock never changes the chart.
public static class NoteLayout
{
    public const double Feedback = 360;
    public const float Width = 1280, Height = 590;
    public const float ShortHoldExtension = 32;
    public const float RingRatio = 2f;
    public const float SidePadding = .05f;

    // Measure from the fixed head to the boundary in the direction of travel.
    internal static float ShortHoldLength(Sweep.Rail rail, float fieldHeight, float viewportFit)
    {
        float boundary = rail.End < rail.Start ? Sweep.Margin : 1 - Sweep.Margin;
        float available = Math.Abs(boundary - rail.Start) * fieldHeight;
        return Math.Min(rail.Length * fieldHeight + ShortHoldExtension * viewportFit, available);
    }

    public static void Arrange(IEnumerable<Pulse> notes, Sweep sweep, CancellationToken token = default)
    {
        var visible = new List<Span>();
        var blockers = new List<float>();
        foreach (var note in notes)
        {
            token.ThrowIfCancellationRequested();
            // Slower sweeps keep heads and feedback on screen longer, including across tempo changes.
            note.SlowSweep = sweep.SlowerThanNormal ? sweep : null;
            double entrance = note.StartTime - note.PreviewDuration;
            visible.RemoveAll(s => s.Exit < entrance);
            var rail = sweep.HoldRail(note.StartTime, note.EndTime);
            float tail = rail.End * Height;
            if (!rail.Full && note.Duration > 0)
            {
                float length = ShortHoldLength(rail, Height, 1);
                tail = rail.Start * Height + (rail.End < rail.Start ? -length : length);
            }
            double deadline = note.EndTime + note.HitRadiusMs;
            double exit = note.SlowSweep?.TimeAtOffset(deadline, Feedback) ?? deadline + Feedback;
            var current = new Span(note, exit, Math.Min(rail.Start * Height, tail), Math.Max(rail.Start * Height, tail));
            float spacing = Math.Max(NoteAppearance.Normal.Diameter, note.Diameter) + 10;
            float edge = Width * SidePadding + spacing / 2;
            // Prefer a clear gap. If the screen is saturated, relax spacing
            // for the oldest different-time notes first, never for this chord.
            float desired = Math.Clamp(note.Lane * Width, edge, Width - edge);
            float? x = null;
            for (int first = 0; first <= visible.Count && x == null; first++)
            {
                blockers.Clear();
                for (int i = first; i < visible.Count; i++)
                    if (current.VerticalGap(visible[i]) < spacing)
                        blockers.Add(visible[i].Note.Lane * Width);
                x = nearestFree(desired, blockers, spacing, edge);
                if (first < visible.Count && visible[first].Note.StartTime == note.StartTime) break;
            }
            note.Lane = (x ?? desired) / Width;
            visible.Add(current);
        }
    }

    private readonly record struct Span(Pulse Note, double Exit, float Top, float Bottom)
    {
        public float VerticalGap(Span other) => Math.Max(Top - other.Bottom, other.Top - Bottom);
    }

    private static float? nearestFree(float desired, List<float> blockers, float spacing, float edge)
    {
        blockers.Sort();
        float best = desired, distance = float.PositiveInfinity;
        float left = edge;
        for (int i = 0; i <= blockers.Count; i++)
        {
            float right = i == blockers.Count ? Width - edge : blockers[i];
            float min = left + (i == 0 ? 0 : spacing);
            float max = right - (i == blockers.Count ? 0 : spacing);
            if (min <= max)
            {
                float candidate = Math.Clamp(desired, min, max);
                float delta = Math.Abs(candidate - desired);
                if (delta < distance) (best, distance) = (candidate, delta);
            }
            left = right;
        }
        return float.IsFinite(distance) ? best : null;
    }
}
