namespace osu.Game.Rulesets.Cy2Osu;

public readonly record struct NoteAppearance(float Diameter, double Approach, double FadeIn)
{
    public static readonly NoteAppearance Normal = new(136, 850, 360);
    public static readonly NoteAppearance HardRock = new(84, 550, 115);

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
    public const float SidePadding = .05f;
    private static readonly float spacing = NoteAppearance.Normal.Diameter + 10;
    private static readonly float edge = Width * SidePadding + spacing / 2;

    public static void Arrange(IEnumerable<Pulse> notes, Sweep sweep, CancellationToken token = default)
    {
        var visible = new List<Span>();
        var blockers = new List<float>();
        foreach (var note in notes)
        {
            token.ThrowIfCancellationRequested();
            visible.RemoveAll(s => s.Note.EndTime + PulseWindows.Radius + Feedback < note.StartTime - NoteAppearance.Normal.Approach);
            var rail = sweep.HoldRail(note.StartTime, note.EndTime);
            var current = new Span(note, Math.Min(rail.Start, rail.End) * Height, Math.Max(rail.Start, rail.End) * Height);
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
                x = nearestFree(desired, blockers);
                if (first < visible.Count && visible[first].Note.StartTime == note.StartTime) break;
            }
            note.Lane = (x ?? desired) / Width;
            // Approach rings can contract in crowded passages. Heads stay full size.
            note.Clearance = 2 * (Math.Min(note.Lane, 1 - note.Lane) - SidePadding) * Width;
            foreach (var other in visible)
            {
                float gap = Math.Max(current.VerticalGap(other), Math.Abs(note.Lane - other.Note.Lane) * Width);
                note.Clearance = Math.Min(note.Clearance, gap);
                other.Note.Clearance = Math.Min(other.Note.Clearance, gap);
            }
            visible.Add(current);
        }
    }

    private readonly record struct Span(Pulse Note, float Top, float Bottom)
    {
        public float VerticalGap(Span other) => Math.Max(Top - other.Bottom, other.Top - Bottom);
    }

    private static float? nearestFree(float desired, List<float> blockers)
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
