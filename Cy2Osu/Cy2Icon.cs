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
    // Leave a clear gap between the rounded ends and the centre stroke.
    private static readonly float halfArc = MathF.Acos((stroke + gap) / ((diameter - stroke) / 2)) * 180 / MathF.PI;

    // The toolbar loads before song selection, including when LR is the first play.
    [osu.Framework.Allocation.BackgroundDependencyLoader(true)]
    private void load(osu.Framework.Platform.Storage storage, OsuGame game)
    {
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
        InnerRadius = 2 * stroke / diameter, RoundedCaps = true
    };
}
