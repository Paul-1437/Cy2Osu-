using osu.Framework.Bindables;
using osu.Framework.Graphics;
using osu.Framework.Allocation;
using osu.Framework.IO.Stores;
using System.Runtime.CompilerServices;
using osu.Game.Configuration;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.UI;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

public sealed partial class Cy2ModFlashlight : ModFlashlight<Pulse>
{
    private readonly OsuModFlashlight settings = new();
    public override BindableFloat SizeMultiplier => settings.SizeMultiplier;
    public override BindableBool ComboBasedSize => settings.ComboBasedSize;
    public override float DefaultFlashlightSize => settings.DefaultFlashlightSize;

    // Keep the serialized setting for older local replay keys.
    [SettingSource("Legacy follow delay", "Only used to match older recordings. The light stays on the judgement line.")]
    public BindableNumber<double> FollowDelay => settings.FollowDelay;

    private Field field;

    public override void ApplyToDrawableRuleset(DrawableRuleset<Pulse> drawableRuleset)
    {
        field = (Field)drawableRuleset.Playfield;
        base.ApplyToDrawableRuleset(drawableRuleset);
    }

    protected override Flashlight CreateFlashlight() => new Spotlight(this, field);

    internal sealed partial class Spotlight : Flashlight
    {
        private readonly Field field;
        private static readonly ConditionalWeakTable<osu.Framework.Game, object> registered = new();
        protected override string FragmentShader => "Cy2Oval";
        internal Vector2 Centre => FlashlightPosition;
        internal Vector2 Radii => FlashlightSize;
        public float Radius { get; set; }

        protected override void InjectDependencies(IReadOnlyDependencyContainer dependencies)
        {
            // Register before the native Flashlight loader requests the fragment shader.
            registered.GetValue(dependencies.Get<osu.Framework.Game>(), game =>
            {
                var store = new DllResourceStore(typeof(Spotlight).Assembly);
                game.Resources.AddStore(store);
                return store;
            });
            base.InjectDependencies(dependencies);
        }

        public Spotlight(Cy2ModFlashlight mod, Field field) : base(mod)
        {
            this.field = field;
            FlashlightSmoothness = 1.4f;
            Radius = GetSize();
        }

        protected override void UpdateFlashlightSize(float size)
        {
            double duration = Math.Abs(size - Radius) / DefaultFlashlightSize * 1000 / 1.875;
            this.TransformTo(nameof(Radius), size, duration);
        }

        protected override void Update()
        {
            base.Update();
            FlashlightPosition = ToLocalSpace(field.ToScreenSpace(new Vector2(field.DrawWidth / 2, field.JudgementY)));
            // Keep the ends inside the clear region even at maximum combo.
            FlashlightSize = new Vector2(field.DrawWidth * .6f, Radius);
            FlashlightDim = field.IsHolding ? .8f : 0;
        }
    }
}
