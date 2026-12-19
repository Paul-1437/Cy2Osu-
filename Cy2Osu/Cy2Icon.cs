using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

// Keep both gaps transparent so the icon can be tinted on any song-select background.
public sealed partial class Cy2Icon : CompositeDrawable
{
    // The built-in ruleset icons have an 8-pixel outer stroke on a 90-pixel canvas.
    private const float stroke = 8f / 90;
    private const float diameter = .86f;
    private const float gapAngle = 15;

    public Cy2Icon()
    {
        // Lazer's ConstrainedIconContainer scales the intrinsic draw size to its slot.
        Size = new Vector2(32);
        InternalChild = new Container
        {
            Anchor = Anchor.Centre, Origin = Anchor.Centre,
            RelativeSizeAxes = Axes.Both, FillMode = FillMode.Fit,
            Children =
            [
                arc(-90 + gapAngle), arc(90 + gapAngle),
                new CircularContainer
                {
                    Anchor = Anchor.Centre, Origin = Anchor.Centre, Masking = true,
                    RelativeSizeAxes = Axes.Both, Size = new Vector2(1, stroke),
                    Child = new Box { RelativeSizeAxes = Axes.Both }
                }
            ]
        };
    }

    private static CircularProgress arc(float rotation) => new()
    {
        Anchor = Anchor.Centre, Origin = Anchor.Centre,
        RelativeSizeAxes = Axes.Both, Size = new Vector2(diameter),
        Rotation = rotation, Progress = (180 - 2 * gapAngle) / 360d, InnerRadius = 2 * stroke / diameter
    };
}
