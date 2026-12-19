using osu.Framework.Graphics;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.UI;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

public class Cy2Ruleset : Ruleset
{
    public override string Description => "Cy2Osu!";
    public override string ShortName => "cy2osu";
    public override string RulesetAPIVersionSupported => CURRENT_RULESET_API_VERSION;
    public override Drawable CreateIcon() => new SpriteIcon { Icon = FontAwesome.Solid.WaveSquare };
    public override IBeatmapConverter CreateBeatmapConverter(IBeatmap map) => new ChartConverter(map, this);
    public override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap map) => new Difficulty(RulesetInfo, map);
    public override DrawableRuleset CreateDrawableRulesetWith(IBeatmap map, IReadOnlyList<Mod> mods = null)
        => new Stage(this, map, mods);
    public override IEnumerable<Mod> GetModsFor(ModType type) => type == ModType.Automation ? [new Cy2ModAutoplay()] : [];
    public override IEnumerable<KeyBinding> GetDefaultKeyBindings(int variant = 0) =>
    [
        new(InputKey.D, Button.One), new(InputKey.F, Button.Two),
        new(InputKey.J, Button.Three), new(InputKey.K, Button.Four),
        new(InputKey.Space, Button.ChangeMode)
    ];

    private class Difficulty(IRulesetInfo info, IWorkingBeatmap map) : DifficultyCalculator(info, map)
    {
        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills) => new(mods, 0);
        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods) => [];
        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods) => [];
    }
}

public enum Button { One, Two, Three, Four, ChangeMode }

public partial class Controls(RulesetInfo info) : RulesetInputManager<Button>(info, 0, SimultaneousBindingMode.Unique);

public partial class Stage(Cy2Ruleset ruleset, IBeatmap map, IReadOnlyList<Mod> mods)
    : DrawableRuleset<Pulse>(ruleset, map, mods)
{
    public override PlayfieldAdjustmentContainer CreatePlayfieldAdjustmentContainer() => new Frame();
    protected override osu.Game.Input.Handlers.ReplayInputHandler CreateReplayInputHandler(osu.Game.Replays.Replay replay)
        => new AutoInput(replay, x => new Vector2(x * Playfield.DrawWidth, Playfield.DrawHeight * .5f));
    protected override Playfield CreatePlayfield() => new Field(new Sweep(Beatmap.ControlPointInfo));
    public override DrawableHitObject<Pulse> CreateDrawableRepresentation(Pulse h) => new Target(h);
    protected override PassThroughInputManager CreateInputManager() => new Controls(Ruleset.RulesetInfo);

    private partial class Frame : PlayfieldAdjustmentContainer
    {
        public Frame()
        {
            Anchor = Origin = Anchor.Centre;
            Size = new Vector2(1, .82f);
        }
    }
}
