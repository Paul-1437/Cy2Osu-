using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.UI;
using osu.Game.Rulesets.Scoring;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Cy2Osu;

[Cached]
public partial class Field(Sweep sweep) : Playfield, IKeyBindingHandler<Button>
{
    private readonly Box line = new() { Origin = Anchor.Centre, Colour = Color4.Aquamarine };
    private readonly Circle pointer = new() { Origin = Anchor.Centre, Size = new Vector2(18), Colour = Color4.Gold };
    private readonly SpriteText label = new() { X = 16, Font = FontUsage.Default.With(size: 18) };
    private readonly SweepBoundary top = new(true), bottom = new(false);
    private readonly HashSet<Button> down = [];
    private int mode;
    public float Aim { get; private set; }
    public float Guide { get; private set; }
    public Sweep Path { get; } = sweep;
    public float Scan => Path.At(Time.Current);
    public Vector2 Mouse => ToLocalSpace(GetContainingInputManager().CurrentState.Mouse.Position);
    public bool CatchChains => mode == 0;
    private IEnumerable<Target> active => HitObjectContainer.AliveObjects.OfType<Target>();

    [BackgroundDependencyLoader]
    private void load()
    {
        AddRangeInternal([top, bottom, line, HitObjectContainer, pointer, label]);
        updateLabel();
    }

    private void updateLabel() => label.Text = new[] { "SCAN", "GUIDED", "AIM" }[mode] + "   ·   SPACE to switch";

    protected override void Update()
    {
        base.Update();
        float step = (float)Math.Clamp(Time.Elapsed / 360, 0, 1);
        Aim = Math.Clamp(mode == 2 ? Aim + step : Aim - step, 0, 1);
        Guide = Math.Clamp(mode == 1 ? Guide + step : Guide - step, 0, 1);
        top.Alpha = bottom.Alpha = 1 - Aim;
        var start = new Vector2(DrawWidth * .5f, DrawHeight * Scan);
        line.Position = Vector2.Lerp(start, Mouse, Aim);
        line.Size = new Vector2(DrawWidth * (1 - Aim), 3);
        pointer.Position = Vector2.Lerp(new Vector2(Mouse.X, start.Y), Mouse, Aim);
        pointer.Alpha = CatchChains ? 1 : Aim;
    }

    public bool OnPressed(KeyBindingPressEvent<Button> e)
    {
        if (!down.Add(e.Action)) return true;
        if (e.Action == Button.ChangeMode)
        {
            mode = (mode + 1) % 3;
            updateLabel();
            return true;
        }
        var target = active.Where(t => t.Accepts(Time.Current)).OrderBy(t => t.HitObject.StartTime)
                           .ThenBy(t => t.HitObject.Lane).FirstOrDefault();
        target?.Press(e.Action);
        return true;
    }

    public void OnReleased(KeyBindingReleaseEvent<Button> e)
    {
        down.Remove(e.Action);
        foreach (var target in active)
            target.Release(e.Action);
    }
}

public partial class Target(Pulse note) : DrawableHitObject<Pulse>(note)
{
    private const float hitRadius = 42;
    [Resolved] private Field Field { get; set; }
    private Button? held;
    private readonly Circle core = new() { Anchor = Anchor.Centre, Origin = Anchor.Centre, Size = new Vector2(68) };
    private readonly SpriteText count = new() { Anchor = Anchor.Centre, Origin = Anchor.Centre };
    private readonly Circle ring = new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre, RelativeSizeAxes = Axes.Both,
        Masking = true, BorderThickness = 2, BorderColour = Color4.White,
        Colour = Color4.White, Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = .01f }
    };
    private readonly Container head = new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre, RelativeSizeAxes = Axes.Both
    };
    private HoldBar bar;
    private readonly OsuSpriteText grade = new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre, Alpha = 0,
        Font = FontUsage.Default.With(size: 24), Shadow = true
    };
    private readonly OsuSpriteText timing = new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.TopCentre, Alpha = 0,
        Font = FontUsage.Default.With(size: 16), Shadow = true
    };
    private HitResult pressGrade;
    protected override double InitialLifetimeOffset => NoteLayout.Approach;

    [BackgroundDependencyLoader]
    private void load()
    {
        Size = new Vector2(2 * hitRadius);
        Origin = Anchor.Centre;
        count.Text = HitObject.ChordSize > 1 ? HitObject.ChordSize.ToString() : "";
        head.Children = [ring, new Circle { RelativeSizeAxes = Axes.Both, Colour = Color4.White }, core];
        AddInternal(head);
        if (HitObject.Duration > 0)
            AddInternal(bar = new HoldBar(Field.Path, HitObject));
        AddInternal(count);
        AddInternal(grade);
        AddInternal(timing);
    }

    private bool chain => HitObject.Chain && Field.CatchChains;
    public bool Accepts(double now)
    {
        if (Judged || held != null || Math.Abs(now - HitObject.StartTime) > PulseWindows.Radius) return false;
        if (Field.Aim < .5f || (HitObject.Duration == 0 && !HitObject.Chain)) return true;

        var mouse = Field.Mouse;
        if ((Position - mouse).Length <= hitRadius) return true;
        // A single cursor can cover any of the simultaneous hold heads.
        foreach (float lane in HitObject.ChordHoldLanes)
            if ((new Vector2(lane * Field.DrawWidth, Position.Y) - mouse).Length <= hitRadius) return true;
        return false;
    }

    public void Press(Button key)
    {
        double offset = Time.Current - HitObject.StartTime;
        pressGrade = HitObject.HitWindows.ResultFor(offset);
        showTiming(offset);
        if (HitObject.Duration > 0) held = key;
        else ApplyResult(pressGrade);
    }

    private void showTiming(double offset)
    {
        int ms = (int)Math.Round(offset);
        var (text, colour) = ms switch
        {
            < -15 => ($"Early  {-ms} ms", Color4.LightSkyBlue),
            > 15 => ($"Late  {ms} ms", Color4.Orange),
            _ => ("On time", Color4.Aquamarine)
        };
        timing.Text = text;
        timing.Colour = colour;
        timing.Y = bar == null ? 13 : -30;
        timing.FadeIn().Delay(210).FadeOut(150);
    }

    public void Release(Button key)
    {
        if (Judged || held != key) return;
        if (Time.Current >= HitObject.EndTime - 65) ApplyResult(pressGrade);
        else ApplyMinResult();
        held = null;
    }

    protected override void CheckForResult(bool userTriggered, double timeOffset)
    {
        double now = Time.Current;
        if (held != null)
        {
            if (now >= HitObject.EndTime) ApplyResult(pressGrade);
        }
        else if (chain && now >= HitObject.StartTime && now <= HitObject.StartTime + PulseWindows.Radius
                 && Math.Abs(Field.Mouse.X - Position.X) <= hitRadius) ApplyMaxResult();
        else if (now > HitObject.StartTime + PulseWindows.Radius) ApplyMinResult();
    }

    protected override void Update()
    {
        base.Update();
        Position = new Vector2(HitObject.Lane * Field.DrawWidth, HitObject.Height * Field.DrawHeight);
        float limit = HitObject.MaxDiameter(Field.DrawWidth, Field.DrawHeight);
        float fit = Math.Min(1, limit / Width);
        grade.Scale = timing.Scale = count.Scale = new Vector2(fit);
        if (Judged) return;
        float progress = (float)Math.Clamp(1 + (Time.Current - HitObject.StartTime) / InitialLifetimeOffset, 0, 1);
        count.Alpha = Field.Aim;
        ring.Alpha = Math.Max(Field.Guide, Field.Aim);
        // Accelerate into the beat, even when the sweep reverses near a note.
        float growth = .25f + .75f * progress * (.5f + .5f * progress);
        float bodyScale = growth + (1 - growth) * Field.Aim;
        float headScale = (chain ? .62f : 1) * fit;
        head.Scale = new Vector2(headScale * bodyScale);
        float outer = Math.Min(headScale * (1 + (1 - progress) * 1.25f), limit / Width);
        ring.Scale = new Vector2(outer / Math.Max(.001f, head.Scale.X));
        if (bar != null) bar.Scale = new Vector2(fit, 1);
        core.Colour = chain ? Color4.Gold : HitObject.Duration > 0 ? Color4.MediumPurple : Color4.Teal;
        Alpha = Math.Min(1, progress * 3);
        bar?.SetProgress(Field.DrawHeight, held.HasValue ? Time.Current : HitObject.StartTime);
    }

    protected override void UpdateHitStateTransforms(ArmedState state)
    {
        if (state == ArmedState.Idle)
        {
            held = null;
            pressGrade = HitResult.None;
            grade.Alpha = timing.Alpha = 0;
            head.Alpha = 1;
            if (bar != null) bar.Alpha = 1;
            return;
        }
        if (state == ArmedState.Hit) bar?.SetProgress(Field.DrawHeight, HitObject.EndTime);
        var (text, colour) = Result.Type switch
        {
            HitResult.Perfect => ("Perfect", Color4.Gold),
            HitResult.Good => ("Good", Color4.Aquamarine),
            HitResult.Meh => ("Meh", Color4.LightSkyBlue),
            _ => ("Miss", Color4.Salmon)
        };
        grade.Text = text;
        grade.Colour = colour;
        head.FadeOut(80);
        count.FadeOut(40);
        bar?.FadeOut(100);
        grade.FadeInFromZero(45);
        this.Delay(210).FadeOut(NoteLayout.Feedback - 210).Expire();
    }
}

// The rail is a sibling of the growing head so its endpoints never move.
public partial class HoldBar : Container
{
    private readonly Sweep path;
    private readonly double startBeat, durationBeats;
    private readonly float span;
    private readonly Box fill = new()
    {
        Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Width = 28, Colour = Color4.Aquamarine
    };
    public float FilledHeight => fill.Height;

    public HoldBar(Sweep path, Pulse note)
    {
        this.path = path;
        startBeat = path.BeatAt(note.StartTime);
        durationBeats = path.BeatAt(note.EndTime) - startBeat;
        span = path.HoldSpan(note.StartTime, note.EndTime);
        Anchor = Anchor.Centre;
        Origin = Anchor.TopCentre;
        Width = 36;
        Rotation = span < 0 ? 180 : 0;
        Children =
        [
            new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.FromHex("DAC9FF") },
            new Box { RelativeSizeAxes = Axes.Y, X = 3, Width = 30, Colour = Colour4.FromHex("6342AB") },
            fill,
            new Box { Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre, Width = 42, Height = 5 },
            new Box { Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre, Width = 42, Height = 4 }
        ];
    }

    public void SetProgress(float fieldHeight, double time)
    {
        Height = Math.Abs(span) * fieldHeight;
        fill.Height = Height * (float)Math.Clamp((path.BeatAt(time) - startBeat) / durationBeats, 0, 1);
    }
}
