using osu.Framework.Input;
using osu.Framework.Input.Events;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

public partial class Field
{
    // Store playfield fractions so the same touches work at a different resolution.
    private readonly Dictionary<TouchSource, Vector2> contacts = new();
    private readonly HashSet<TouchSource> modeTouches = new();
    internal Action TouchChanged;
    internal bool TouchPlaying { get; private set; }
    internal Touch[] SnapshotTouches() => contacts.Count == 0 ? [] : contacts.Select(c => new Touch(c.Key, c.Value)).ToArray();

    // Negative IDs cannot collide with the positive keyboard action IDs.
    private static Button finger(TouchSource source) => (Button)(-1 - (int)source);

    internal bool InModeControl(Vector2 relative) =>
        relative.X is >= 0 and <= .2f && relative.Y is >= 0 and <= .065f;

    protected override bool OnTouchDown(TouchDownEvent e)
    {
        if (DrawWidth <= 0 || DrawHeight <= 0) return false;
        var source = e.ScreenSpaceTouch.Source;
        var position = ToLocalSpace(e.ScreenSpaceTouch.Position);
        var relative = new Vector2(position.X / DrawWidth, position.Y / DrawHeight);
        contacts[source] = relative;
        TouchPlaying = true;
        TouchChanged?.Invoke();

        // Hit only the closest eligible head, never the first note in another lane.
        var target = active.Where(t => t.Accepts(Time.Current) && intersects(t, position, position))
            .OrderBy(t => (t.Position - position).LengthSquared)
            .ThenBy(t => t.HitObject.StartTime).FirstOrDefault();
        if (target != null)
        {
            if (CatchChains && target.HitObject.Chain) target.CatchByTouch();
            else target.Press(finger(source));
        }
        else if (InModeControl(relative))
        {
            modeTouches.Add(source);
            SwitchMode();
        }
        return true;
    }

    protected override void OnTouchMove(TouchMoveEvent e)
    {
        var source = e.ScreenSpaceTouch.Source;
        if (!contacts.TryGetValue(source, out var previous) || DrawWidth <= 0 || DrawHeight <= 0) return;
        var position = ToLocalSpace(e.ScreenSpaceTouch.Position);
        contacts[source] = new Vector2(position.X / DrawWidth, position.Y / DrawHeight);
        TouchChanged?.Invoke();
        if (!CatchChains || modeTouches.Contains(source)) return;

        // A fast swipe can pass completely through a link between two samples.
        foreach (var target in active)
            if (target.HitObject.Chain && target.Accepts(Time.Current) && intersects(target, previous * DrawSize, position))
                target.CatchByTouch();
    }

    protected override void OnTouchUp(TouchUpEvent e)
    {
        var source = e.ScreenSpaceTouch.Source;
        if (!contacts.Remove(source)) return;
        modeTouches.Remove(source);
        TouchChanged?.Invoke();
        foreach (var target in active) target.Release(finger(source));
    }

    internal bool TouchCovers(Target target)
    {
        foreach (var contact in contacts)
        {
            if (modeTouches.Contains(contact.Key)) continue;
            var position = contact.Value * DrawSize;
            if (intersects(target, position, position)) return true;
        }
        return false;
    }

    private bool intersects(Target target, Vector2 from, Vector2 to)
    {
        var delta = to - from;
        float t = delta.LengthSquared == 0 ? 0 : Math.Clamp(Vector2.Dot(target.Position - from, delta) / delta.LengthSquared, 0, 1);
        float radius = target.DisplayDiameter * (CatchChains && target.HitObject.Chain ? .31f : .5f);
        return (from + t * delta - target.Position).LengthSquared <= radius * radius;
    }
}
