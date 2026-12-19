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
    public override IEnumerable<KeyBinding> GetDefaultKeyBindings(int variant = 0)
    {
        yield return new(InputKey.D, Button.One);
        yield return new(InputKey.F, Button.Two);
        yield return new(InputKey.J, Button.Three);
        yield return new(InputKey.K, Button.Four);
        yield return new(InputKey.Space, Button.ChangeMode);

        // Separate actions let any two keys form a chord or hold independently.
        foreach (var action in Enum.GetValues<Button>())
            if (action > Button.ChangeMode)
                yield return new((InputKey)action, action);
    }

    private class Difficulty(IRulesetInfo info, IWorkingBeatmap map) : DifficultyCalculator(info, map)
    {
        protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills) => new(mods, 0);
        protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods) => [];
        protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods) => [];
    }
}

public enum Button
{
    // Keep the original action IDs for saved bindings and autoplay.
    One = 0, Two = 1, Three = 2, Four = 3, ChangeMode = 4,

    // Remaining action IDs match the physical key. Leave system shortcuts,
    // modifiers, Tab, Escape and the function row to the client.
    A = InputKey.A, B = InputKey.B, C = InputKey.C, E = InputKey.E,
    G = InputKey.G, H = InputKey.H, I = InputKey.I, L = InputKey.L,
    M = InputKey.M, N = InputKey.N, O = InputKey.O, P = InputKey.P,
    Q = InputKey.Q, R = InputKey.R, S = InputKey.S, T = InputKey.T,
    U = InputKey.U, V = InputKey.V, W = InputKey.W, X = InputKey.X,
    Y = InputKey.Y, Z = InputKey.Z,
    Number0 = InputKey.Number0, Number1 = InputKey.Number1, Number2 = InputKey.Number2,
    Number3 = InputKey.Number3, Number4 = InputKey.Number4, Number5 = InputKey.Number5,
    Number6 = InputKey.Number6, Number7 = InputKey.Number7, Number8 = InputKey.Number8,
    Number9 = InputKey.Number9,
    Tilde = InputKey.Tilde, Minus = InputKey.Minus, Plus = InputKey.Plus,
    BracketLeft = InputKey.BracketLeft, BracketRight = InputKey.BracketRight,
    Semicolon = InputKey.Semicolon, Quote = InputKey.Quote, Comma = InputKey.Comma,
    Period = InputKey.Period, Slash = InputKey.Slash, BackSlash = InputKey.BackSlash,
    NonUSBackSlash = InputKey.NonUSBackSlash,
    Up = InputKey.Up, Down = InputKey.Down, Left = InputKey.Left, Right = InputKey.Right,
    Enter = InputKey.Enter, BackSpace = InputKey.BackSpace, Insert = InputKey.Insert,
    Delete = InputKey.Delete, PageUp = InputKey.PageUp, PageDown = InputKey.PageDown,
    Home = InputKey.Home, End = InputKey.End,
    Keypad0 = InputKey.Keypad0, Keypad1 = InputKey.Keypad1, Keypad2 = InputKey.Keypad2,
    Keypad3 = InputKey.Keypad3, Keypad4 = InputKey.Keypad4, Keypad5 = InputKey.Keypad5,
    Keypad6 = InputKey.Keypad6, Keypad7 = InputKey.Keypad7, Keypad8 = InputKey.Keypad8,
    Keypad9 = InputKey.Keypad9, KeypadDivide = InputKey.KeypadDivide,
    KeypadMultiply = InputKey.KeypadMultiply, KeypadSubtract = InputKey.KeypadSubtract,
    KeypadAdd = InputKey.KeypadAdd, KeypadDecimal = InputKey.KeypadDecimal,
    KeypadEnter = InputKey.KeypadEnter
}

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
