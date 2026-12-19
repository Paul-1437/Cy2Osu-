using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Graphics.UserInterface;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

public sealed partial class Cy2Icon : CompositeDrawable
{
    private const float diameter = .86f;
    private const float stroke = 10f / 90;
    private const float gap = 5f / 90;
    private const float arcHeight = (diameter - stroke) / 2 - gap;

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
                arc(Anchor.TopCentre),
                arc(Anchor.BottomCentre),
                new Circle
                {
                    Anchor = Anchor.Centre, Origin = Anchor.Centre,
                    RelativeSizeAxes = Axes.Both, Size = new Vector2(1, stroke)
                }
            ]
        };
    }

    // Clip parallel to the scan line so both gaps stay transparent on any background.
    private static Container arc(Anchor edge) => new()
    {
        Anchor = Anchor.Centre, Origin = edge,
        RelativePositionAxes = Axes.Y, Y = edge == Anchor.TopCentre ? -diameter / 2 : diameter / 2,
        RelativeSizeAxes = Axes.Both, Size = new Vector2(diameter, arcHeight),
        Masking = true,
        Child = new CircularProgress
        {
            Anchor = edge, Origin = edge,
            RelativeSizeAxes = Axes.Both, Size = new Vector2(1, diameter / arcHeight),
            Progress = 1, InnerRadius = 2 * stroke / diameter
        }
    };
}
