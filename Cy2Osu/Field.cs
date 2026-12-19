using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using CircularProgress = osu.Framework.Graphics.UserInterface.CircularProgress;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Skinning.Argon;
using osu.Game.Rulesets.UI;
using osu.Game.Rulesets.Scoring;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Cy2Osu;

[Cached]
public partial class Field(Sweep sweep, float? catcherWidth = null) : Playfield, IKeyBindingHandler<Button>
{
    private readonly Box line = new() { Origin = Anchor.Centre, Colour = Color4.White };
    private readonly Circle plate = new() { Origin = Anchor.Centre, Colour = Color4.Gold };
    private float plateLane = .5f;
    private float? lastMouseX;
    private const float fieldWidthsPerSecond = 1.5f;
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
    internal float ViewportFit => Math.Min(1, Math.Min(DrawWidth / NoteLayout.Width, DrawHeight / NoteLayout.Height));
    internal bool Covers(float x) => Math.Abs(plate.X - x) <= plate.Width / 2;
    private IEnumerable<Target> active => HitObjectContainer.AliveObjects.OfType<Target>();
    internal bool IsHolding => active.Any(t => t.IsHolding);

    [BackgroundDependencyLoader]
    private void load()
    {
        // As in osu!standard, the explosion is behind the notes and the text is above them.
        var effects = new JudgementContainer<Cy2Judgement> { RelativeSizeAxes = Axes.Both };
        var text = new Container { RelativeSizeAxes = Axes.Both };
        var pool = new JudgementPooler<Cy2Judgement>(
            [HitResult.Perfect, HitResult.Good, HitResult.Meh, HitResult.Miss],
            j => text.Add(j.ProxiedAboveHitObjectsContent));
        AddRangeInternal([top, bottom, line, effects, HitObjectContainer, text, plate, pointer, label, pool]);
        NewResult += (target, result) =>
        {
            if (!DisplayJudgements.Value || !target.DisplayResult || target is not Target note) return;
            var judgement = pool.Get(result.Type, j =>
            {
                j.Apply(result, target);
                j.Position = target.Position;
                j.Scale = new Vector2(note.DisplayDiameter / j.Width);
            });
            if (judgement == null) return;
            effects.Add(judgement);
            text.ChangeChildDepth(judgement.ProxiedAboveHitObjectsContent, -(float)result.TimeAbsolute);
        };
        updateLabel();
    }

    private sealed partial class Cy2Judgement : DrawableJudgement
    {
        protected override Drawable CreateDefaultJudgement(HitResult result) => new ArgonJudgementPiece(result);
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
        var screenMouse = GetContainingInputManager().CurrentState.Mouse.Position;
        var mouse = ToLocalSpace(screenMouse);
        line.Position = Vector2.Lerp(start, mouse, Aim);
        line.Size = new Vector2(DrawWidth * (1 - Aim), 3);
        pointer.Position = Vector2.Lerp(new Vector2(mouse.X, start.Y), mouse, Aim);
        pointer.Alpha = CatchChains ? 0 : Aim;
        plate.Alpha = CatchChains ? 1 : 0;
        if (CatchChains && DrawWidth > 0) updatePlate(mouse.X, screenMouse.X);
    }

    private void updatePlate(float mouseX, float screenX)
    {
        bool left = down.Contains(Button.MoveLeft) || down.Contains(Button.MoveLeftAlt);
        bool right = down.Contains(Button.MoveRight) || down.Contains(Button.MoveRightAlt);
        // Only new horizontal mouse input takes over when the steering keys are released.
        if (lastMouseX == null || (!left && !right && screenX != lastMouseX))
            plateLane = mouseX / DrawWidth;
        lastMouseX = screenX;
        if (left != right)
            plateLane += (right ? 1 : -1) * fieldWidthsPerSecond * (float)Math.Max(0, Time.Elapsed / 1000);

        plate.Size = new Vector2(catcherWidth ?? NoteAppearance.Normal.Diameter, 10) * ViewportFit;
        float margin = plate.Width / (2 * DrawWidth);
        plateLane = Math.Clamp(plateLane, margin, 1 - margin);
        plate.Position = new Vector2(plateLane * DrawWidth, line.Y);
    }

    public bool OnPressed(KeyBindingPressEvent<Button> e)
    {
        if (!down.Add(e.Action)) return true;
        if (e.Action == Button.ChangeMode)
        {
            mode = (mode + 1) % 3;
            // A hold begun in Aim should not start moving the plate on entering Scan.
            down.RemoveWhere(key => key is >= Button.MoveLeft and <= Button.MoveRightAlt);
            lastMouseX = null;
            updateLabel();
            return true;
        }
        if (CatchChains && e.Action is >= Button.MoveLeft and <= Button.MoveRightAlt) return true;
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

public partial class Target(Pulse note, bool traceable = false) : DrawableHitObject<Pulse>(note)
{
    private static readonly Colour4 upward = Colour4.FromHex("366F9D");
    private static readonly Colour4 downward = Colour4.FromHex("43877E");
    private Colour4 directionColour;
    private Colour4? currentColour;
    private float viewportFit => Field.ViewportFit;
    internal float DisplayDiameter => HitObject.Diameter * viewportFit;
    private float hitRadius => DisplayDiameter / 2;
    [Resolved] private Field Field { get; set; }
    private Button? held;
    private double pressedAt;
    internal bool IsHolding => held.HasValue && !Judged;
    private readonly Circle rim = new() { RelativeSizeAxes = Axes.Both, Colour = Colour4.White };
    private readonly Circle core = new() { Anchor = Anchor.Centre, Origin = Anchor.Centre, RelativeSizeAxes = Axes.Both, Size = new Vector2(68f / 84) };
    private readonly SpriteText count = new() { Anchor = Anchor.Centre, Origin = Anchor.Centre };
    private readonly CircularProgress ring = new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre, Progress = 1, Colour = Colour4.White
    };
    private readonly Container head = new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre, RelativeSizeAxes = Axes.Both
    };
    private HoldBar bar;
    private Circle inner;
    private CircularProgress holdProgress;
    private readonly OsuSpriteText timing = new()
    {
        // Match ArgonJudgementPiece.CreateJudgementText without spawning a second explosion.
        Anchor = Anchor.Centre, Origin = Anchor.Centre, Alpha = 0,
        Font = OsuFont.Default.With(size: 20, weight: FontWeight.Bold),
        Spacing = new Vector2(5, 0), Blending = BlendingParameters.Additive
    };
    private HitResult pressGrade;
    protected override double InitialLifetimeOffset => HitObject.Appearance.Approach + HitObject.PreviewExtension;
    private bool hideRing, hideBody;
    internal float? StartScale { get; set; }

    internal void HideApproach(bool ringOnly, bool firstVisible)
    {
        hideRing = !firstVisible;
        hideBody = !ringOnly;
    }

    [BackgroundDependencyLoader]
    private void load()
    {
        Size = new Vector2(HitObject.Diameter);
        Origin = Anchor.Centre;
        count.Text = HitObject.ChordSize > 1 ? HitObject.ChordSize.ToString() : "";
        // Use the note's beat so upcoming notes keep their colour through a reversal.
        directionColour = Field.Path.IsMovingDown(HitObject.StartTime) ? downward : upward;
        head.Children = [rim, core];
        if (!traceable) head.Add(inner = new Circle
        {
            Anchor = Anchor.Centre, Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both, Size = new Vector2(.46f)
        });
        if (HitObject.Duration > 0) bar = new HoldBar(Field.Path, HitObject, traceable);
        if (bar != null)
        {
            if (bar.Full) AddInternal(bar);
            if (!traceable) head.Add(holdProgress = new CircularProgress
            {
                Anchor = Anchor.Centre, Origin = Anchor.Centre,
                // Keep progress inside the coloured centre, clear of the white rim.
                RelativeSizeAxes = Axes.Both, Size = new Vector2(.72f),
                InnerRadius = .18f, Colour = Colour4.White
            });
        }
        AddInternal(head);
        // The tap outline crosses the filled centre during a successful press.
        AddInternal(ring);
        if (bar?.Full == false)
        {
            AddInternal(bar);
            // Keep the centre and progress ring visible where the pill crosses the head.
            if (inner != null) AddInternal(inner.CreateProxy());
            if (holdProgress != null) AddInternal(holdProgress.CreateProxy());
        }
        AddInternal(count);
        AddInternal(timing);
    }

    private bool chain => HitObject.Chain && Field.CatchChains;
    public bool Accepts(double now)
    {
        if (Judged || held != null || Math.Abs(now - HitObject.StartTime) > HitObject.HitRadiusMs) return false;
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
        if (HitObject.Duration > 0)
        {
            pressedAt = Time.Current;
            held = key;
        }
        else ApplyResult(pressGrade);
    }

    private void showTiming(double offset)
    {
        if (bar != null && pressGrade != HitResult.Meh) return;
        int ms = (int)Math.Round(offset);
        if (bar == null && Math.Abs(ms) <= 15)
        {
            timing.Text = "ON TIME";
            timing.Colour = Color4.Aquamarine;
        }
        else
        {
            string side = offset < 0 ? "EARLY" : "LATE";
            timing.Text = bar != null ? side : $"{side} {Math.Abs(ms)} MS";
            timing.Colour = offset < 0 ? Color4.LightSkyBlue : Color4.Orange;
        }
        float scale = DisplayDiameter / 128;
        timing.Y = (bar == null ? 29 : -29) * scale;
        timing.ScaleTo(scale).ScaleTo(scale * 1.2f, 1800, Easing.OutQuint);
        timing.FadeInFromZero(150, Easing.OutQuint).Delay(60).FadeOut(150);
    }

    public void Release(Button key)
    {
        if (Judged || held != key) return;
        double now = Time.Current;
        updateHold(now);
        // Credit only time inside the hold. Pressing early cannot buy a better release grade.
        double heldMs = now - Math.Max(pressedAt, HitObject.StartTime);
        ApplyResult(now >= HitObject.EndTime ? pressGrade : EarlyReleaseGrade(pressGrade, heldMs / HitObject.Duration));
        held = null;
    }

    // A partial hold can lower the initial timing grade, never improve it.
    public static HitResult EarlyReleaseGrade(HitResult press, double fractionHeld)
    {
        if (fractionHeld <= .5 || press == HitResult.Miss) return HitResult.Miss;
        if (fractionHeld < .9) return HitResult.Meh;
        return press == HitResult.Perfect ? HitResult.Good : press;
    }

    protected override void CheckForResult(bool userTriggered, double timeOffset)
    {
        double now = Time.Current;
        if (held != null)
        {
            if (now >= HitObject.EndTime)
            {
                updateHold(HitObject.EndTime);
                ApplyResult(pressGrade);
            }
        }
        else if (chain && now >= HitObject.StartTime && now <= HitObject.StartTime + HitObject.HitRadiusMs
                 && Field.Covers(Position.X)) ApplyMaxResult();
        else if (now > HitObject.StartTime + HitObject.HitRadiusMs)
        {
            // The view controls catching via 'chain'. The chart's Chain flag controls scoring in every view.
            if (HitObject.Chain) ApplyResult(HitResult.Meh);
            else ApplyMinResult();
        }
    }

    protected override void Update()
    {
        base.Update();
        Position = new Vector2(HitObject.Lane * Field.DrawWidth, HitObject.Height * Field.DrawHeight);
        float fit = viewportFit;
        count.Scale = new Vector2(fit);
        if (Judged) return;
        double remaining = HitObject.StartTime - Time.Current;
        float progress = (float)Math.Clamp(1 - remaining / InitialLifetimeOffset, 0, 1);
        // The head and the separate, masked hold rectangle share one fade curve.
        float approachOpacity = HitObject.Appearance.Opacity(remaining - HitObject.PreviewExtension);
        float opacity = approachOpacity;
        if (hideBody && !held.HasValue)
            opacity = Math.Min(Math.Clamp(progress / .4f, 0, 1), Math.Clamp((.7f - progress) / .3f, 0, 1));
        head.Alpha = traceable ? 0 : opacity;
        if (bar != null) bar.Alpha = opacity;
        count.Alpha = traceable ? 0 : Field.Aim * opacity;
        // Accelerate into the beat, even when the sweep reverses near a note.
        float growth = .25f + .75f * progress * (.5f + .5f * progress);
        float bodyScale = growth + (1 - growth) * Field.Aim;
        if (HitObject.PracticeBeatLength is double beat)
        {
            bodyScale = .5f + .5f * progress;
            head.Colour = OsuColour.Gray(.5f + .5f * (float)Math.Clamp(1 - (remaining - beat) / 96, 0, 1));
        }
        if (StartScale is float from)
            bodyScale = from + (1 - from) * MathF.Sin(MathF.PI / 2 * progress);
        float headScale = (chain ? .62f : 1) * fit;
        head.Scale = new Vector2(headScale * bodyScale);
        updateRing(headScale * Width, remaining, approachOpacity);
        updateColours(HitObject.RhythmColour ?? (bar != null ? bar.HeadColour : chain ? Color4.Gold : directionColour));
        updateHold(held.HasValue ? Time.Current : HitObject.StartTime);
    }

    private void updateColours(Colour4 colour)
    {
        // A chain can change colour mid-approach when the view changes.
        if (currentColour == colour) return;
        currentColour = colour;
        // Both discs inherit the head's fade. Extra alpha here would expose the rail behind them.
        core.Colour = colour.Opacity(1f);
        if (inner == null) return;
        var hsv = colour.ToHSV();
        inner.Colour = Colour4.FromHSV(hsv.X, hsv.Y * .5f, Math.Min(1f, hsv.Z * 1.5f), 1);
    }

    private static float ease(float from, float to, double fraction)
    {
        float t = (float)Math.Clamp(fraction, 0, 1);
        return float.Lerp(from, to, t * t * (3 - 2 * t));
    }

    private void updateRing(float headDiameter, double remaining, float opacity)
    {
        // Scan and Guided spawn at quarter size. Aim starts at full size.
        float spawn = headDiameter * (.25f + .75f * Field.Aim);
        float peak = Math.Min(headDiameter * 2.25f, HitObject.RingDiameter * viewportFit);
        float start = Math.Min(1.5f * spawn, peak);
        double closeTime = Math.Min(110, InitialLifetimeOffset * .3);
        float diameter = remaining > closeTime
            ? ease(start, peak, (InitialLifetimeOffset - remaining) / (InitialLifetimeOffset - closeTime))
            : ease(peak, headDiameter * .65f, 1 - remaining / closeTime);
        ring.Size = new Vector2(diameter);
        ring.InnerRadius = 5.2f * viewportFit / Math.Max(1, ring.Width);
        bool showRing = traceable || (remaining > 0 && !held.HasValue);
        if (hideRing || StartScale.HasValue || HitObject.PracticeBeatLength.HasValue) showRing = false;
        ring.Alpha = showRing ? opacity : 0;
    }

    private void updateHold(double time)
    {
        if (bar == null) return;
        bar.SetProgress(Field.DrawHeight, time);
        // Keep the tail visible even on holds shorter than the centre's usual radius.
        if (!bar.Full && inner != null)
            inner.Size = new Vector2(Math.Min(.46f, 1.2f * bar.Height / Math.Max(1, Width * head.Scale.X)));
        // Short pills fade at a fixed width. Neither animation moves the endpoints.
        bar.Scale = new Vector2(viewportFit * (bar.Full ? longHoldScale() : 1), 1);
        if (holdProgress != null)
            holdProgress.Progress = !bar.Full && bar.Height > 0
                ? bar.FilledHeight / bar.Height
                : Math.Clamp((time - HitObject.StartTime) / HitObject.Duration, 0, 1);
    }

    private float thinScale => 2f / bar.Width;

    private float longHoldScale()
    {
        // Open over the entire approach. An early press continues from that exact width.
        double openingTime = held.HasValue ? pressedAt : Time.Current;
        float opening = ease(thinScale, 1, 1 + (openingTime - HitObject.StartTime) / InitialLifetimeOffset);
        if (!held.HasValue) return opening;

        double duration = HitObject.EndTime - pressedAt;
        double elapsed = Time.Current - pressedAt;
        // A very short reversal may have too little time for a separate widening phase.
        if (duration < 240) return ease(opening, thinScale, elapsed / Math.Max(160, duration));
        double rise = Math.Min(240, duration / 3);
        return elapsed < rise
            ? ease(opening, 1.5f, elapsed / rise)
            : ease(1.5f, thinScale, (elapsed - rise) / (duration - rise));
    }

    protected override void UpdateHitStateTransforms(ArmedState state)
    {
        if (state == ArmedState.Idle)
        {
            held = null;
            pressGrade = HitResult.None;
            timing.Alpha = 0;
            rim.Alpha = 1;
            ring.Scale = Vector2.One;
            head.Alpha = 0;
            if (bar != null) bar.Alpha = 0;
            return;
        }
        // A miss or early release can leave the column partway through either phase.
        bool finishSqueeze = bar?.Full == true && bar.Scale.X > viewportFit * thinScale;
        if (finishSqueeze)
            bar.ScaleTo(new Vector2(viewportFit * thinScale, 1), 160, Easing.InOutSine);
        if (bar?.Full == false && pressGrade != HitResult.None)
        {
            // Even an early release that scores Miss was pressed. Keep only its feedback.
            head.Alpha = bar.Alpha = count.Alpha = ring.Alpha = 0;
            this.Delay(NoteLayout.Feedback).Expire();
            return;
        }
        if (state == ArmedState.Miss || (HitObject.Chain && Result.Type == HitResult.Meh && pressGrade == HitResult.None))
        {
            // Fade the entire unplayed note together, including the rail and Traceable outlines.
            this.FadeOut(240, Easing.OutQuad).Expire();
            return;
        }
        if (bar == null && !HitObject.Chain && pressGrade is HitResult.Perfect or HitResult.Good)
        {
            rim.Alpha = 0;
            // An early tap continues the visible approach ring from its current size.
            // Once it has disappeared, use the head's rim for the hit effect.
            if (ring.Alpha == 0)
            {
                ring.Size = new Vector2(head.DrawWidth * head.Scale.X);
                ring.InnerRadius = 1 - core.Width;
            }
            ring.Alpha = 1;
            ring.ScaleTo(.08f, 90, Easing.OutQuad).FadeOut(90);
        }
        else ring.Alpha = 0;
        head.FadeOut(80);
        count.FadeOut(40);
        if (finishSqueeze) bar.Delay(110).FadeOut(100);
        else bar?.FadeOut(100);
        this.Delay(210).FadeOut(NoteLayout.Feedback - 210).Expire();
    }
}

// The rail is a sibling of the growing head so its endpoints never move.
public partial class HoldBar : Container
{
    private readonly Sweep path;
    private readonly double startBeat, durationBeats;
    private readonly Sweep.Rail rail;
    private readonly float headY;
    public bool Full => rail.Full;
    public Colour4 HeadColour { get; }
    private readonly Box fill, remaining;
    public float FilledHeight => fill?.Height ?? 0;

    public HoldBar(Sweep path, Pulse note, bool outlineOnly = false)
    {
        this.path = path;
        startBeat = path.BeatAt(note.StartTime);
        durationBeats = path.BeatAt(note.EndTime) - startBeat;
        rail = path.HoldRail(note.StartTime, note.EndTime);
        headY = path.At(note.StartTime);
        Anchor = Anchor.Centre;
        Origin = Anchor.TopCentre;
        Width = 48;
        Rotation = rail.End < rail.Start ? 180 : 0;
        HeadColour = note.RhythmColour ?? Colour4.FromHex(Full ? "FFBD38" : rail.End < rail.Start ? "A15A8B" : "904948");
        if (outlineOnly)
        {
            Masking = true;
            BorderColour = Colour4.FromHex(Full ? "FFD451" : "DAC9FF");
            BorderThickness = 3;
            // The mask draws the border over this transparent surface in Traceable.
            Child = new Box { RelativeSizeAxes = Axes.Both, Alpha = 0, AlwaysPresent = true };
            return;
        }
        if (Full)
        {
            var stripes = new Container
            {
                Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre,
                RelativeSizeAxes = Axes.Y, Width = Width - 10, Masking = true
            };
            stripes.Add(new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.FromHex("754320") });
            for (int i = -2; i <= 38; i++)
                stripes.Add(new Box
                {
                    Anchor = Anchor.TopCentre, Origin = Anchor.Centre, RelativePositionAxes = Axes.Y,
                    Y = i / 36f, Rotation = -50, Size = new Vector2(68, 5), Colour = Colour4.FromHex("FFD451")
                });
            Children = [new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.FromHex("FFF6CE") }, stripes];
            return;
        }
        // Split the track at the sweep so the two translucent colours never stack.
        Masking = true;
        var hsv = HeadColour.ToHSV();
        remaining = new Box
        {
            Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre,
            RelativeSizeAxes = Axes.X, Colour = Colour4.White.Opacity(.75f)
        };
        fill = new Box
        {
            Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre,
            RelativeSizeAxes = Axes.X,
            Colour = Colour4.FromHSV(hsv.X, hsv.Y * .5f, Math.Min(1f, hsv.Z * 1.4f), .75f)
        };
        Children = [remaining, fill];
    }

    public void SetProgress(float fieldHeight, double time)
    {
        Y = (rail.Start - headY) * fieldHeight;
        Height = rail.Length * fieldHeight;
        if (!Full)
        {
            CornerRadius = Math.Min(Width, Height) / 2;
            if (fill == null) BorderThickness = Math.Min(3, Height / 4);
        }
        if (fill != null)
        {
            fill.Height = Height * (float)Math.Clamp((path.BeatAt(time) - startBeat) / durationBeats, 0, 1);
            remaining.Height = Height - fill.Height;
        }
    }
}
