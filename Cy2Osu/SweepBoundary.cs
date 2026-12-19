using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osuTK;
using osuTK.Graphics;

namespace osu.Game.Rulesets.Cy2Osu;

public partial class SweepBoundary : Container
{
    public SweepBoundary(bool top)
    {
        RelativeSizeAxes = Axes.X;
        RelativePositionAxes = Axes.Y;
        Origin = Anchor.CentreLeft;
        Y = top ? Sweep.Margin : 1 - Sweep.Margin;
        Height = 32;
        var tint = new Color4(.55f, .95f, .94f, .14f);
        var clear = new Color4(.55f, .95f, .94f, 0);
        AddRange(new Drawable[]
        {
            new Box { RelativeSizeAxes = Axes.Both, Height = .5f, Colour = ColourInfo.GradientVertical(clear, tint) },
            new Box { RelativeSizeAxes = Axes.Both, Height = .5f, Anchor = Anchor.BottomLeft,
                Origin = Anchor.BottomLeft, Colour = ColourInfo.GradientVertical(tint, clear) },
            new Box { RelativeSizeAxes = Axes.X, Height = 1, Anchor = Anchor.CentreLeft,
                Origin = Anchor.CentreLeft, Colour = Color4.Aquamarine, Alpha = .26f }
        });
        for (int i = 1; i < 32; i++)
            Add(new Box
            {
                RelativePositionAxes = Axes.X, X = i / 32f, Anchor = Anchor.CentreLeft,
                Origin = Anchor.Centre, Size = new Vector2(1.5f, i % 4 == 0 ? 7 : 4),
                Colour = Color4.LightCyan, Alpha = .48f
            });
    }
}
