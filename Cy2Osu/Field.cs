using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.UI;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Cy2Osu;

[Cached]
public partial class Field(Sweep sweep) : Playfield, IKeyBindingHandler<Button>
{
    private readonly Box line = new() { Origin = Anchor.Centre, Colour = Color4.Aquamarine };
    private readonly Circle pointer = new() { Origin = Anchor.Centre, Size = new Vector2(18), Colour = Color4.Gold };
    private readonly SpriteText label = new() { X = 16, Font = FontUsage.Default.With(size: 18) };
    private readonly HashSet<Button> down = [];
    private int mode;
    public float Aim { get; private set; }
    public float Pin { get; private set; }
    public float Scan => sweep.At(Time.Current);
    public Vector2 Mouse => ToLocalSpace(GetContainingInputManager().CurrentState.Mouse.Position);
    public bool CatchChains => mode == 0;
    private IEnumerable<Target> active => HitObjectContainer.AliveObjects.OfType<Target>();

    [BackgroundDependencyLoader]
    private void load()
    {
        AddRangeInternal([line, HitObjectContainer, pointer, label]);
        updateLabel();
    }

    private void updateLabel() => label.Text = new[] { "SCAN", "GUIDED", "AIM" }[mode] + "   ·   SPACE to switch";

    protected override void Update()
    {
        base.Update();
        float step = (float)Math.Clamp(Time.Elapsed / 360, 0, 1);
        Aim = Math.Clamp(mode == 2 ? Aim + step : Aim - step, 0, 1);
        Pin = Math.Clamp(mode == 1 ? Pin + step : Pin - step, 0, 1);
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
        active.Where(t => t.Accepts(Time.Current)).OrderBy(t => t.HitObject.StartTime)
              .ThenBy(t => t.HitObject.Lane).FirstOrDefault()?.Press(e.Action);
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
    private readonly Box fill = new() { Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre, Width = 8 };
    protected override double InitialLifetimeOffset => 850;

    [BackgroundDependencyLoader]
    private void load()
    {
        Size = new Vector2(2 * hitRadius);
        Origin = Anchor.Centre;
        count.Text = HitObject.ChordSize > 1 ? HitObject.ChordSize.ToString() : "";
        AddRangeInternal([ring, new Circle { RelativeSizeAxes = Axes.Both, Colour = Color4.White }, core, fill, count]);
    }

    private bool chain => HitObject.Chain && Field.CatchChains;
    public bool Accepts(double now) => !Judged && held == null &&
        Math.Abs(now - HitObject.StartTime) <= 85 &&
        (HitObject.Duration == 0 && !HitObject.Chain || Field.Aim < .5f || (Position - Field.Mouse).Length <= hitRadius);

    public void Press(Button key)
    {
        if (HitObject.Duration > 0) held = key;
        else ApplyMaxResult();
    }

    public void Release(Button key)
    {
        if (Judged || held != key) return;
        if (Time.Current >= HitObject.EndTime - 65) ApplyMaxResult();
        else ApplyMinResult();
        held = null;
    }

    protected override void CheckForResult(bool userTriggered, double timeOffset)
    {
        double now = Time.Current;
        if (held != null)
        {
            if (now >= HitObject.EndTime) ApplyMaxResult();
        }
        else if (chain && now >= HitObject.StartTime && now <= HitObject.StartTime + 85
                 && Math.Abs(Field.Mouse.X - Position.X) <= hitRadius) ApplyMaxResult();
        else if (now > HitObject.StartTime + 85) ApplyMinResult();
    }

    protected override void Update()
    {
        base.Update();
        if (Judged) return;
        float progress = (float)Math.Clamp(1 + (Time.Current - HitObject.StartTime) / InitialLifetimeOffset, 0, 1);
        float x = HitObject.Lane + (HitObject.AimLane - HitObject.Lane) * Field.Aim;
        Position = new Vector2(x * Field.DrawWidth,
            (HitObject.Height + (Field.Scan - HitObject.Height) * Field.Pin) * Field.DrawHeight);
        count.Alpha = Field.Aim;
        ring.Alpha = Math.Max(Field.Pin, Field.Aim);
        // Accelerate into the beat, even when the sweep reverses near a note.
        float growth = .25f + .75f * progress * (.5f + .5f * progress);
        float bodyScale = growth + (1 - growth) * Field.Aim;
        Scale = new Vector2((chain ? .62f : 1) * bodyScale);
        // Keep the approach ring closing steadily while the note grows inside it.
        ring.Scale = new Vector2((1 + (1 - progress) * 1.25f) / bodyScale);
        core.Colour = chain ? Color4.Gold : HitObject.Duration > 0 ? Color4.MediumPurple : Color4.Teal;
        Alpha = Math.Min(1, progress * 3);
        fill.Height = held == null ? 0 : (Height - 8) * (float)Math.Clamp((Time.Current - HitObject.StartTime) / HitObject.Duration, 0, 1);
    }

    protected override void UpdateHitStateTransforms(ArmedState state)
    {
        if (state == ArmedState.Idle) { held = null; return; }
        this.FadeColour(state == ArmedState.Hit ? Color4.Aquamarine : Color4.Red, 60)
            .ScaleTo(state == ArmedState.Hit ? 1.4f : .6f, 150).FadeOut(150).Expire();
    }
}
