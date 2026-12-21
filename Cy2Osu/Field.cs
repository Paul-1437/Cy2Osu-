using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.Transforms;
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
    private readonly SpriteText label = new() { X = 16, Font = FontUsage.Default.With(size: 18) };
    private readonly SweepBoundary top = new(true), bottom = new(false);
    // A tap can disappear before its partner's window closes.
    private readonly Dictionary<(double Time, Button Key), Pulse> doubleInputs = new();
    internal bool ClaimInput(Pulse note, Button key) =>
        note.ChordSize != 2 || doubleInputs.TryAdd((note.StartTime, key), note);

    private readonly HashSet<Button> down = [];
    private readonly Dictionary<Pulse, (double Offset, HitResult Grade, double Rate)> presses = new();

    internal TimingSample[] Timings(IReadOnlyList<osu.Game.Rulesets.Objects.HitObject> notes)
    {
        var samples = new List<TimingSample>(presses.Count);
        for (int i = 0; i < notes.Count; i++)
            if (notes[i] is Pulse pulse && presses.TryGetValue(pulse, out var press))
                samples.Add(new TimingSample(i, press.Offset, press.Grade, press.Rate));
        return samples.ToArray();
    }

    public Sweep Path { get; } = sweep;
    internal float JudgementY => line.Y;
    public float SweepPosition => Path.At(Time.Current);
    public Vector2 Mouse => ToLocalSpace(GetContainingInputManager().CurrentState.Mouse.Position);
    internal bool Automated { get; init; }
    public bool CatchChains { get; private set; }

    // Old recordings start in Cy2catch and have two manual steps per cycle.
    private int? legacyStep;
    internal void StartCatchReplay(bool legacy)
    {
        legacyStep = legacy ? 0 : null;
        CatchChains = true;
        updateLabel();
    }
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
        AddRangeInternal([top, bottom, line, effects, HitObjectContainer, text, plate, label, pool]);
        RevertResult += result =>
        {
            var pulse = (Pulse)result.HitObject;
            presses.Remove(pulse);
            if (pulse.ChordSize == 2)
                foreach (var pair in doubleInputs.Where(p => p.Value == pulse).ToArray())
                    doubleInputs.Remove(pair.Key);
        };
        NewResult += (target, result) =>
        {
            if (target is Target hit && hit.PressGrade != HitResult.None && result.Type.IsHit())
                presses[hit.HitObject] = (hit.PressOffset, hit.PressGrade, result.GameplayRate ?? 1);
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

    internal void ShowReplayError(string reason) => AddInternal(new SpriteText
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre, Depth = -100,
        Text = reason + "   ·   Esc to return", Font = FontUsage.Default.With(size: 26)
    });

    private string modeHint = "M";
    internal void SetModeHint(string hint)
    {
        modeHint = hint;
        updateLabel();
    }

    private void updateLabel() => label.Text = (CatchChains ? "Cy2catch" : "Cy2") + "   ·   " + modeHint + " / TAP";

    protected override void Update()
    {
        base.Update();
        line.Position = new Vector2(DrawWidth * .5f, DrawHeight * SweepPosition);
        line.Size = new Vector2(DrawWidth, 3);
        if (TouchPlaying && contacts.Count == 0 && lastMouseX.HasValue &&
            lastMouseX != GetContainingInputManager().CurrentState.Mouse.Position.X)
            TouchPlaying = false;
        plate.Alpha = CatchChains && !TouchPlaying ? 1 : 0;
        if (CatchChains && DrawWidth > 0)
            updatePlate(Mouse.X, GetContainingInputManager().CurrentState.Mouse.Position.X);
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

    internal void SwitchMode()
    {
        if (legacyStep.HasValue) legacyStep = (legacyStep.Value + 1) % 3;
        CatchChains = legacyStep.HasValue ? legacyStep == 0 : !CatchChains;
        // A hold begun in Cy2 should not steer the plate on entering Cy2catch.
        down.RemoveWhere(key => key is >= Button.MoveLeft and <= Button.MoveRightAlt);
        lastMouseX = null;
        updateLabel();
    }

    public bool OnPressed(KeyBindingPressEvent<Button> e)
    {
        if (!down.Add(e.Action)) return true;
        if (e.Action == Button.ChangeMode)
        {
            SwitchMode();
            return true;
        }
        if (CatchChains && e.Action is >= Button.MoveLeft and <= Button.MoveRightAlt)
        {
            TouchPlaying = false;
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

public partial class Target(Pulse note, bool traceable = false) : DrawableHitObject<Pulse>(note)
{
    private static readonly Colour4 upward = Colour4.FromHex("366F9D");
    private static readonly Colour4 downward = Colour4.FromHex("43877E");
    private Colour4 directionColour;
    private Colour4? currentColour;
    private float viewportFit => Field.ViewportFit;
    internal float DisplayDiameter => HitObject.Diameter * viewportFit;
    [Resolved] private Field Field { get; set; }
    private Button? held;
    private double pressedAt;
    internal bool IsHolding => held.HasValue && !Judged;
    private readonly Circle rim = new() { RelativeSizeAxes = Axes.Both, Colour = Colour4.White };
    private readonly Circle core = new() { Anchor = Anchor.Centre, Origin = Anchor.Centre, RelativeSizeAxes = Axes.Both, Size = new Vector2(68f / 84) };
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
    internal double PressOffset => pressedAt - HitObject.StartTime;
    internal HitResult PressGrade => pressGrade;
    private HitResult pressGrade;
    private bool timedOut;
    private bool isTap => bar == null && !HitObject.Chain;
    private const double tapFadeDuration = 300;
    private const double tapFadeLead = 200;
    private const double tapFadeTail = tapFadeDuration - tapFadeLead;
    // Keep the full input lifetime even when a faster sweep shortens the visible preview.
    private double previewSpan;
    private double remainingAt(double time) => -Field.Path.VisualOffset(HitObject.StartTime, time);

    // Lazer schedules transforms in milliseconds. Map their endpoints back to
    // song time and ease by distance within the segment, even across BPM changes.
    private readonly struct SweepAnimation : IEasingFunction
    {
        private readonly Sweep path;
        private readonly double anchor, from, length;
        private readonly DefaultEasingFunction easing;
        public double Delay { get; }
        public double Duration { get; }

        public SweepAnimation(Sweep path, double anchor, double from, double to, Easing curve)
        {
            this.path = path;
            this.anchor = anchor;
            this.from = from;
            length = to - from;
            easing = new DefaultEasingFunction(curve);
            double start = path.TimeAtOffset(anchor, from);
            Delay = start - anchor;
            Duration = Math.Max(0, path.TimeAtOffset(anchor, to) - start);
        }

        public double ApplyEasing(double progress)
        {
            if (length <= 0 || progress >= 1) return 1;
            if (progress <= 0) return 0;
            double offset = path.VisualOffset(anchor, anchor + Delay + Duration * progress);
            return easing.ApplyEasing(Math.Clamp((offset - from) / length, 0, 1));
        }
    }

    private SweepAnimation animation(double to, Easing curve = Easing.None, double from = 0) =>
        new(Field.Path, Time.Current, from, to, curve);

    protected override double InitialLifetimeOffset => HitObject.PreviewDuration;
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
        previewSpan = HitObject.Appearance.Approach;
        if (HitObject.PreviewExtension > 0)
        {
            // Freeze Frame reveals the group at the first head's entrance.
            double first = HitObject.StartTime - HitObject.PreviewExtension;
            previewSpan = remainingAt(Field.Path.TimeAtOffset(first, -previewSpan));
        }
        Size = new Vector2(HitObject.Diameter);
        Origin = Anchor.Centre;
        // Use the note's beat so upcoming notes keep their colour through a reversal.
        directionColour = Field.Path.IsMovingDown(HitObject.StartTime) ? downward : upward;
        head.Children = [rim, core];
        if (!traceable) head.Add(inner = new Circle
        {
            Anchor = Anchor.Centre, Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both, Size = new Vector2(.46f)
        });
        if (HitObject.Duration > 0) bar = new HoldBar(Field.Path, HitObject, traceable) { Alpha = 0 };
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
        if (traceable && bar?.Full == true)
            AddInternal(holdProgress = new CircularProgress
            {
                Anchor = Anchor.Centre, Origin = Anchor.Centre,
                RelativeSizeAxes = Axes.Both, Size = new Vector2(.72f),
                InnerRadius = .18f, Colour = Colour4.White
            });
        if (bar?.Full == false)
        {
            AddInternal(bar);
            // Keep the centre and progress ring visible where the pill crosses the head.
            if (inner != null) AddInternal(inner.CreateProxy());
            if (holdProgress != null) AddInternal(holdProgress.CreateProxy());
        }
        AddInternal(timing);
    }

    private bool chain => HitObject.Chain && Field.CatchChains;
    public bool Accepts(double now) =>
        !Judged && held == null && Math.Abs(now - HitObject.StartTime) <= HitObject.HitRadiusMs;

    internal void CatchByTouch() => ApplyMaxResult();

    public void Press(Button key)
    {
        if (!Field.ClaimInput(HitObject, key)) return;
        pressedAt = Time.Current;
        // Input may arrive before the visual update. Preserve the current
        // approach diameter when the hit effect takes over.
        if (pressedAt >= HitObject.StartTime)
        {
            head.Scale = new Vector2((chain ? .62f : 1) * viewportFit);
            ring.Size = new Vector2(ringDiameter(head.Scale.X * Width, remainingAt(pressedAt)));
        }
        pressGrade = HitObject.HitWindows.ResultFor(PressOffset);
        showTiming(PressOffset);
        if (HitObject.Duration > 0) held = key;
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
        var grow = animation(1800, Easing.OutQuint);
        var enter = animation(150, Easing.OutQuint);
        var exit = animation(360, from: 210);
        timing.ScaleTo(scale).ScaleTo(scale * 1.2f, grow.Duration, grow);
        timing.FadeInFromZero(enter.Duration, enter).Delay(exit.Delay - enter.Duration).FadeOut(exit.Duration, exit);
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
        else if (Field.Automated && HitObject.Chain && now >= HitObject.StartTime) ApplyMaxResult();
        else if (chain && Accepts(now) && Field.TouchCovers(this)) ApplyMaxResult();
        else if (chain && now >= HitObject.StartTime && now <= HitObject.StartTime + HitObject.HitRadiusMs
                 && !Field.TouchPlaying && Field.Covers(Position.X)) ApplyMaxResult();
        else if (now > HitObject.StartTime + HitObject.HitRadiusMs)
        {
            // All untouched notes share the miss animation, even when an
            // uncaught link scores Meh. A manual Meh is still a normal hit.
            timedOut = true;
            if (HitObject.Chain) ApplyResult(HitResult.Meh);
            else ApplyMinResult();
        }
    }

    protected override void Update()
    {
        base.Update();
        Position = new Vector2(HitObject.Lane * Field.DrawWidth, HitObject.Height * Field.DrawHeight);
        float fit = viewportFit;
        if (Judged) return;
        double remaining = remainingAt(Time.Current);
        float progress = (float)Math.Clamp(1 - remaining / previewSpan, 0, 1);
        double good = HitObject.HitWindows.WindowFor(HitResult.Good);
        float entrance = ease(0, 1, (previewSpan - remaining) / HitObject.Appearance.HeadFade);
        float hidden = hideBody && !held.HasValue
            ? Math.Min(Math.Clamp(progress / .4f, 0, 1), Math.Clamp((.7f - progress) / .3f, 0, 1)) : 1;
        // On tight windows, shorten only the outgoing fade to avoid overlap.
        float tapFade = 1;
        if (isTap)
        {
            double deadline = HitObject.StartTime + HitObject.HitRadiusMs;
            double earlyGood = Field.Path.VisualOffset(deadline, HitObject.StartTime - good);
            double exitDuration = Math.Min(tapFadeDuration, tapFadeTail - earlyGood);
            tapFade = (float)Math.Clamp((tapFadeTail - Field.Path.VisualOffset(deadline, Time.Current)) / exitDuration, 0, 1);
        }
        float circleOpacity = entrance * tapFade;
        head.Alpha = traceable ? 0 : Math.Min(circleOpacity, hidden);
        if (bar != null)
        {
            double fade = bar.Full ? HitObject.Appearance.FadeIn : HitObject.Appearance.ShortBarFade;
            float opacity = ease(0, 1, (previewSpan - remaining) / fade);
            bar.Alpha = hideBody && !held.HasValue ? Math.Min(hidden, opacity) : opacity;
        }
        // Accelerate into the beat, even when the sweep reverses near a note.
        float bodyScale = approachScale(remaining);
        if (HitObject.PracticeBeatLength is double beat)
        {
            bodyScale = .5f + .5f * progress;
            head.Colour = OsuColour.Gray(.5f + .5f * (float)Math.Clamp(1 - (remaining - beat) / 96, 0, 1));
        }
        if (StartScale is float from)
            bodyScale = from + (1 - from) * MathF.Sin(MathF.PI / 2 * progress);
        float headScale = (chain ? .62f : 1) * fit;
        head.Scale = new Vector2(headScale * bodyScale);
        var appearance = HitObject.Appearance;
        float ringEntrance = ease(0, 1, (previewSpan - remaining - appearance.RingDelay)
            / (appearance.HeadFade - appearance.RingDelay));
        updateRing(headScale * Width, remaining, ringEntrance * tapFade);
        updateColours(HitObject.RhythmColour ?? (bar != null ? bar.HeadColour : chain ? Color4.Gold : directionColour));
        if (traceable && holdProgress != null)
        {
            holdProgress.Scale = head.Scale;
            holdProgress.Alpha = circleOpacity;
        }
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

    private double contractionStart => HitObject.Appearance.ContractionStart;
    private double contractionEnd => HitObject.Appearance.ContractionEnd;

    private float approachScale(double remaining)
    {
        // Keep head growth independent of the approach ring.
        double checkpoint = HitObject.Appearance.GrowthCheckpoint;
        double fullSize = isTap ? HitObject.Appearance.Approach * .05 : 0;
        double progress = remaining > checkpoint
            ? .75 * Math.Clamp((previewSpan - remaining) / (previewSpan - checkpoint), 0, 1)
            : 1 - .25 * Math.Max(0, remaining - fullSize) / (checkpoint - fullSize);
        float t = (float)progress;
        return .25f + .75f * t * (.5f + .5f * t);
    }

    private float ringDiameter(float headDiameter, double remaining)
    {
        if (remaining > contractionStart)
        {
            // Compress only the ring's expansion, keeping its peak at the same instant.
            double span = previewSpan - contractionStart;
            double fraction = Math.Clamp((remaining - contractionStart) / (span - HitObject.Appearance.RingDelay), 0, 1);
            return NoteLayout.RingRatio * headDiameter * approachScale(contractionStart + fraction * span);
        }
        if (remaining <= contractionEnd) return head.Scale.X * Width;
        // Holds are still growing when the ring reaches the rim.
        float end = headDiameter * approachScale(contractionEnd);
        float start = NoteLayout.RingRatio * headDiameter * approachScale(contractionStart);
        float progress = (float)((contractionStart - remaining) / (contractionStart - contractionEnd));
        return float.Lerp(start, end, progress * progress);
    }

    private void updateRing(float headDiameter, double remaining, float opacity)
    {
        ring.Size = new Vector2(ringDiameter(headDiameter, remaining));
        ring.InnerRadius = 4.4f * viewportFit / Math.Max(1, ring.Width);
        // Include the first frame at or beyond the closing point.
        bool showRing = traceable || remaining >= contractionEnd || remainingAt(Time.Current - Time.Elapsed) > contractionEnd;
        if (hideRing || StartScale.HasValue || HitObject.PracticeBeatLength.HasValue) showRing = false;
        ring.Alpha = showRing ? .75f * opacity : 0;
    }

    private void updateHold(double time)
    {
        if (bar == null) return;
        bar.SetProgress(Field.DrawHeight, time, viewportFit);
        if (!bar.Full)
        {
            double elapsed = Field.Path.VisualOffset(pressedAt, time);
            float highlight = !held.HasValue ? 0 : elapsed < 60
                ? ease(0, 1, elapsed / 60)
                : ease(1, 0, (elapsed - 60) / 150);
            bar.SetHighlight(highlight);
        }
        // Keep the tail visible even on holds shorter than the centre's usual radius.
        if (!bar.Full && inner != null)
            inner.Size = new Vector2(Math.Min(.46f, 1.2f * bar.Height / Math.Max(1, Width * head.Scale.X)));
        // Only long holds change width.
        bar.Scale = new Vector2(viewportFit * (bar.Full ? longHoldScale() : 1), 1);
        if (holdProgress != null)
            holdProgress.Progress = !bar.Full && bar.Height > 0
                ? bar.FilledHeight / bar.Height
                : Math.Clamp((time - HitObject.StartTime) / HitObject.Duration, 0, 1);
    }

    private float thinScale => 2f / bar.Width;

    private float longHoldScale()
    {
        // Early presses follow the same opening curve. At the beat the column
        // is already at playing width, including when the player presses late.
        const float playingWidth = 1.5f;
        double remaining = remainingAt(Time.Current);
        if (remaining > 0 || !held.HasValue)
            return ease(thinScale, playingWidth, 1 - remaining / previewSpan);

        double contact = Math.Max(pressedAt, HitObject.StartTime);
        double duration = Field.Path.VisualOffset(contact, HitObject.EndTime);
        double settle = Math.Min(240, Math.Max(0, duration / 3));
        float t = (float)Math.Clamp((Field.Path.VisualOffset(contact, Time.Current) - settle) / Math.Max(1, duration - settle), 0, 1);
        // Reserve the last quarter of the playing width for the exit transform.
        return float.Lerp(playingWidth, playingWidth * .25f, t * t * t * t);
    }

    protected override void UpdateHitStateTransforms(ArmedState state)
    {
        if (state == ArmedState.Idle)
        {
            held = null;
            pressGrade = HitResult.None;
            timedOut = false;
            timing.Alpha = 0;
            rim.Alpha = 1;
            ring.Scale = Vector2.One;
            head.Alpha = 0;
            if (bar != null) bar.Alpha = 0;
            return;
        }
        // Start from the current width on completion, early release or miss.
        bool finishSqueeze = bar?.Full == true && bar.Scale.X > viewportFit * thinScale;
        if (finishSqueeze)
        {
            var squeeze = animation(160, Easing.InOutSine);
            bar.ScaleTo(new Vector2(viewportFit * thinScale, 1), squeeze.Duration, squeeze);
        }
        if (bar?.Full == false)
        {
            // Keep both endpoints fixed and fade the last visible fill in place.
            bool missed = timedOut || state == ArmedState.Miss;
            var fade = missed ? animation(240, Easing.OutQuad) : animation(160, Easing.InOutSine);
            this.FadeOut(fade.Duration, fade).Expire();
            return;
        }
        if (timedOut && isTap)
        {
            // Finish the same linear fade after judgement, accounting for a late frame.
            double deadline = HitObject.StartTime + HitObject.HitRadiusMs;
            var tail = new SweepAnimation(Field.Path, deadline, Field.Path.VisualOffset(deadline, Time.Current), tapFadeTail, Easing.None);
            this.FadeOut(tail.Duration, tail).Expire();
            return;
        }
        if (timedOut || state == ArmedState.Miss)
        {
            // Fade the entire unplayed note together, including the rail and Traceable outlines.
            var miss = animation(240, Easing.OutQuad);
            this.FadeOut(miss.Duration, miss).Expire();
            return;
        }
        if (isTap && pressGrade is HitResult.Perfect or HitResult.Good)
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
            var shrink = animation(90, Easing.OutQuad);
            var fade = animation(90);
            ring.ScaleTo(.08f, shrink.Duration, shrink).FadeOut(fade.Duration, fade);
        }
        else ring.Alpha = 0;
        var headExit = animation(80);
        head.FadeOut(headExit.Duration, headExit);
        if (bar != null)
        {
            var barExit = finishSqueeze ? animation(210, from: 110) : animation(100);
            bar.Delay(barExit.Delay).FadeOut(barExit.Duration, barExit);
        }
        var feedback = animation(NoteLayout.Feedback, from: 210);
        this.Delay(feedback.Delay).FadeOut(feedback.Duration, feedback).Expire();
    }
}

// Keep both endpoints fixed as the head grows. Only the fill moves during a short hold.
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
        // Split the track at the fill boundary so the two translucent colours never stack.
        Masking = true;
        var hsv = HeadColour.ToHSV();
        fillColour = Colour4.FromHSV(hsv.X, hsv.Y * .5f, Math.Min(1f, hsv.Z * 1.4f), .75f);
        remaining = new Box
        {
            Anchor = Anchor.BottomCentre, Origin = Anchor.BottomCentre,
            RelativeSizeAxes = Axes.X, Colour = Colour4.White.Opacity(.75f)
        };
        fill = new Box
        {
            Anchor = Anchor.TopCentre, Origin = Anchor.TopCentre,
            RelativeSizeAxes = Axes.X,
            Colour = fillColour
        };
        Children = [remaining, fill];
    }

    private readonly Colour4 fillColour;
    private float highlight;
    internal void SetHighlight(float amount)
    {
        if (remaining == null || amount == highlight) return;
        highlight = amount;
        float alpha = .75f + .25f * amount;
        remaining.Colour = Colour4.White.Opacity(alpha);
        fill.Colour = fillColour.Opacity(alpha);
    }

    public void SetProgress(float fieldHeight, double time, float viewportFit = 1)
    {
        Y = (rail.Start - headY) * fieldHeight;
        Height = Full ? rail.Length * fieldHeight : NoteLayout.ShortHoldLength(rail, fieldHeight, viewportFit);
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
