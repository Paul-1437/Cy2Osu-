using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Input;
using osu.Framework.Input.Events;
using osu.Framework.Utils;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.UI;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

// The native overlay is generic over the ruleset's hit object type. Use Pulse
// with the same settings and circular shader as osu!standard.
public sealed partial class Cy2ModFlashlight : ModFlashlight<Pulse>
{
    private readonly OsuModFlashlight settings = new();
    public override BindableFloat SizeMultiplier => settings.SizeMultiplier;
    public override BindableBool ComboBasedSize => settings.ComboBasedSize;
    public override float DefaultFlashlightSize => settings.DefaultFlashlightSize;

    [SettingSource("Follow delay", "Milliseconds until the flashlight reaches the cursor")]
    public BindableNumber<double> FollowDelay => settings.FollowDelay;

    private Field field;

    public override void ApplyToDrawableRuleset(DrawableRuleset<Pulse> drawableRuleset)
    {
        field = (Field)drawableRuleset.Playfield;
        base.ApplyToDrawableRuleset(drawableRuleset);
    }

    protected override Flashlight CreateFlashlight() => new Spotlight(this, field);

    private sealed partial class Spotlight : Flashlight, IRequireHighFrequencyMousePosition
    {
        private readonly Field field;
        private readonly double delay;
        protected override string FragmentShader => "CircularFlashlight";

        public Spotlight(Cy2ModFlashlight mod, Field field) : base(mod)
        {
            this.field = field;
            delay = mod.FollowDelay.Value;
            FlashlightSmoothness = 1.4f;
            FlashlightSize = new Vector2(0, GetSize());
        }

        protected override bool OnMouseMove(MouseMoveEvent e)
        {
            double elapsed = Math.Min(Math.Abs(Clock.ElapsedFrameTime), delay);
            FlashlightPosition = Interpolation.ValueAt(elapsed, FlashlightPosition, e.MousePosition, 0, delay, Easing.Out);
            return base.OnMouseMove(e);
        }

        protected override void UpdateFlashlightSize(float size)
        {
            // Match standard's change of 1.875 base radii per second.
            double duration = Math.Abs(size - FlashlightSize.Y) / DefaultFlashlightSize * 1000 / 1.875;
            this.TransformTo(nameof(FlashlightSize), new Vector2(0, size), duration);
        }

        protected override void Update()
        {
            base.Update();
            FlashlightDim = field.IsHolding ? .8f : 0;
        }
    }
}
