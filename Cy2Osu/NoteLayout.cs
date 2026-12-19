namespace osu.Game.Rulesets.Cy2Osu;

// Resolve positions once, before the player, autoplay and chord targeting read them.
// All distances are measured in a reference playfield, then fitted to the viewport.
public static class NoteLayout
{
    public const double Approach = 850;
    public const double Feedback = 360;
    public const float Width = 1280, Height = 590;
    private const float spacing = 100;
    private const float edge = Width * .05f;

    public static void Arrange(IEnumerable<Pulse> notes, Sweep sweep, CancellationToken token = default)
    {
        var visible = new List<Span>();
        var blockers = new List<float>();
        foreach (var note in notes)
        {
            token.ThrowIfCancellationRequested();
            visible.RemoveAll(s => s.Note.EndTime + PulseWindows.Radius + Feedback < note.StartTime - Approach);
            float y = note.Height * Height;
            float tail = y + sweep.HoldSpan(note.StartTime, note.EndTime) * Height;
            var current = new Span(note, Math.Min(y, tail), Math.Max(y, tail));
            blockers.Clear();
            foreach (var other in visible)
                if (current.VerticalGap(other) < spacing)
                    blockers.Add(other.Note.Lane * Width);

            note.Lane = nearestFree(note.Lane * Width, blockers) / Width;
            // Bound the outer approach rings and any extreme-density fallback
            // by the actual separation of two full head-to-tail rectangles.
            note.Clearance = 2 * Math.Min(note.Lane, 1 - note.Lane) * Width;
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

    private static float nearestFree(float desired, List<float> blockers)
    {
        blockers.Sort();
        float best = desired, distance = float.PositiveInfinity;
        float fallback = desired, widest = 0;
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
            // If full-size heads cannot fit, split the widest free interval.
            if (right - left > widest)
                (fallback, widest) = ((left + right) / 2, right - left);
            left = right;
        }
        return float.IsFinite(distance) ? best : fallback;
    }
}
