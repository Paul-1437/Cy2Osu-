using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osu.Framework.Graphics.Sprites;
using osu.Framework.IO.Stores;
using System.Runtime.CompilerServices;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

internal static class ModIcons
{
    public static readonly IconUsage DoubleLength = new('\uE000', "Cy2Mods");
    public static readonly IconUsage HalfLength = new('\uE001', "Cy2Mods");
    public static readonly IconUsage LocalReplay = new('\uE002', "Cy2Mods");

    private static readonly ConditionalWeakTable<FontStore, GlyphStore> stores = new();

    internal static void Register(FontStore fonts)
    {
        lock (stores)
        {
            if (stores.TryGetValue(fonts, out _)) return;
            var resources = new ResourceStore<byte[]>(new DllResourceStore(typeof(ModIcons).Assembly));
            var glyphs = new GlyphStore(resources, "Resources/Fonts/Cy2Mods");
            fonts.AddTextureSource(glyphs);
            stores.Add(fonts, glyphs);
        }
    }
}

public sealed partial class Cy2Icon : CompositeDrawable
{
    // Reference toolbar screenshot: 56 px outer circle and 5 px rim on a 61 px line.
    private const float diameter = 56f / 61;
    private const float rim = 5f / 61;
    private const float stroke = 10f / 90;
    private const float gap = 5f / 90;
    // Leave a clear gap between the rounded ends and the centre stroke.
    private static readonly float halfArc = MathF.Acos((stroke + rim + 2 * gap) / (diameter - rim)) * 180 / MathF.PI;

    // The toolbar loads before song selection, including when LR is the first play.
    [osu.Framework.Allocation.BackgroundDependencyLoader(true)]
    private void load(osu.Framework.Platform.Storage storage, OsuGame game, FontStore fonts)
    {
        if (fonts != null) ModIcons.Register(fonts);
        if (game == null) return;
        LocalReplays.Configure(storage);
        Schedule(() => ReplayControls.Observe(game.ScreenStack));
    }

    public Cy2Icon(bool enlarge = false)
    {
        // ConstrainedIconContainer needs a non-zero intrinsic size to scale the icon.
        Size = new Vector2(32);
        InternalChild = new Container
        {
            Anchor = Anchor.Centre, Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both, FillMode = FillMode.Fit,
            // Enlarge the drawing inside the toolbar slot without changing button spacing.
            Scale = new Vector2(enlarge ? 1.1f : 1),
            Children =
            [
                arc(0),
                arc(180),
                new Circle
                {
                    Anchor = Anchor.Centre, Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both, Size = new Vector2(1, stroke)
                }
            ]
        };
    }

    private static CircularProgress arc(float centreAngle) => new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre,
        RelativeSizeAxes = Axes.Both, Size = new Vector2(diameter),
        Rotation = centreAngle - halfArc, Progress = halfArc / 180,
        InnerRadius = 2 * rim / diameter, RoundedCaps = true
    };
}
