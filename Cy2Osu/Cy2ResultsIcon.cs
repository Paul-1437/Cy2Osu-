using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics.Containers;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;

namespace osu.Game.Rulesets.Cy2Osu;

// The classic results panel looks up DifficultyIcon by online ID. Local rulesets
// have no online ID, so lazer substitutes a question mark and skips CreateIcon.
public static class Cy2ResultsIcon
{
    internal static void Attach(Player player, Func<ReplayEntry> save, Func<TimingSample[]> timings)
    {
        player.OnShowingResults += () => watchNextScreen(player, save(), timings());
    }

    private static void watchNextScreen(Player player, ReplayEntry entry, TimingSample[] timings)
    {
        var stack = player.FindClosestParent<ScreenStack>();
        if (stack == null) return;
        stack.ScreenPushed += onPush;

        void onPush(IScreen previous, IScreen next)
        {
            stack.ScreenPushed -= onPush;
            if (previous == player && next is ResultsScreen results)
            {
                TimingDistribution.Attach(results.Score, timings);
                watchForBadge(results);
                if (entry != null) ReplayControls.Attach(results, entry);
            }
        }
    }

    private static void watchForBadge(ResultsScreen results)
    {
        // The expanded score panel loads asynchronously. Stop once it appears
        // or after five seconds on layouts without this badge.
        double? deadline = null;
        double nextCheck = double.NegativeInfinity;
        results.OnUpdate += update;

        void update(Drawable screen)
        {
            double now = screen.Clock.CurrentTime;
            if (now < nextCheck) return;
            nextCheck = now + 50;
            deadline ??= now + 5000;
            if (now >= deadline || screen.ChildrenOfType<ScorePanel>().Any(panel =>
                panel.Score.Ruleset.ShortName == Cy2Ruleset.Name &&
                panel.ChildrenOfType<DifficultyIcon>().Any(ReplaceFallback)))
                results.OnUpdate -= update;
        }
    }

    public static bool ReplaceFallback(DifficultyIcon badge)
    {
        var slot = badge.ChildrenOfType<ConstrainedIconContainer>().FirstOrDefault();
        if (slot?.Icon is not SpriteIcon sprite || !sprite.Icon.Equals(FontAwesome.Regular.QuestionCircle))
            return false;
        slot.Icon = new Cy2Icon();
        return true;
    }
}
