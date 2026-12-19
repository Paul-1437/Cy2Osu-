using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

// Keep both gaps transparent so the icon can be tinted on any song-select background.
public sealed partial class Cy2Icon : CompositeDrawable
{
    public Cy2Icon()
    {
        InternalChild = new Container
        {
            Anchor = Anchor.Centre, Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both, FillMode = FillMode.Fit,
            Children =
            [
                arc(-83), arc(97),
                new CircularContainer
                {
                    Anchor = Anchor.Centre, Origin = Anchor.Centre, Masking = true,
                    RelativeSizeAxes = Axes.Both, Size = new Vector2(1, .048f),
                    Child = new Box { RelativeSizeAxes = Axes.Both }
                }
            ]
        };
    }

    private static CircularProgress arc(float rotation) => new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre,
        RelativeSizeAxes = Axes.Both, Size = new Vector2(.86f),
        Rotation = rotation, Progress = 166d / 360, InnerRadius = .11f
    };
}
