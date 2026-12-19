using System.ComponentModel;
using osu.Framework.Graphics;
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Game.Beatmaps;
using osu.Game.Input.Bindings;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Objects.Drawables;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.UI;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

public class Cy2Ruleset : Ruleset
{
    public const string Name = "cy2osu";
    public override string Description => "Cy2Osu!";
    public override string ShortName => Name;
    public override string RulesetAPIVersionSupported => CURRENT_RULESET_API_VERSION;
    public override Drawable CreateIcon() => new Cy2Icon(enlarge: true);

    public override IEnumerable<RulesetBeatmapAttribute> GetBeatmapAttributesForDisplay(IBeatmapInfo beatmap, IReadOnlyCollection<Mod> mods)
    {
        foreach (var attribute in base.GetBeatmapAttributesForDisplay(beatmap, mods))
        {
            if (attribute.Acronym != "OD")
            {
                yield return attribute;
                continue;
            }

            var windows = new PulseWindows(attribute.AdjustedValue);
            // The gameplay clock already accounts for speed. Show wall-clock time in the tooltip.
            double rate = osu.Game.Utils.ModUtils.CalculateRateWithMods(mods);
            yield return new RulesetBeatmapAttribute(attribute.Label, attribute.Acronym,
                attribute.OriginalValue, attribute.AdjustedValue, attribute.MaxValue)
            {
                AdditionalMetrics = new[] { HitResult.Perfect, HitResult.Good, HitResult.Meh }
                    .Select(result => new RulesetBeatmapAttribute.AdditionalMetric(
                        $"{result} hit window", $"±{windows.WindowFor(result) / rate:0.#} ms", null)).ToArray()
            };
        }
    }

    public override IBeatmapConverter CreateBeatmapConverter(IBeatmap map) => new ChartConverter(map, this);
    public override DifficultyCalculator CreateDifficultyCalculator(IWorkingBeatmap map) => new Cy2DifficultyCalculator(RulesetInfo, map);
    public override ScoreMultiplierCalculator CreateScoreMultiplierCalculator(ScoreMultiplierContext context)
        => new Cy2ScoreMultiplierCalculator(context);
    public override DrawableRuleset CreateDrawableRulesetWith(IBeatmap map, IReadOnlyList<Mod> mods = null)
        => new Stage(this, map, mods);
    public override IEnumerable<Mod> GetModsFor(ModType type) => type switch
    {
        ModType.Conversion => [new Cy2ModDifficultyAdjust(), new Cy2ModTargetPractice(), new Cy2ModMirror()],
        ModType.Automation => [new Cy2ModAutoplay(), new Cy2ModCinema()],
        ModType.DifficultyReduction => [new Cy2ModEasy(), new Cy2ModNoFail(), new Cy2ModHalfTime()],
        ModType.DifficultyIncrease => [new Cy2ModHardRock(), new Cy2ModDoubleTime(), new Cy2ModHidden(),
            new OsuModTraceable(), new Cy2ModFlashlight(), new OsuModAccuracyChallenge()],
        ModType.Fun => [new Cy2ModMuted(), new Cy2ModFreezeFrame(), new Cy2ModSynesthesia(), new Cy2ModGrow(), new Cy2ModDeflate()],
        _ => []
    };
    public override IEnumerable<KeyBinding> GetDefaultKeyBindings(int variant = 0)
    {
        yield return new(InputKey.D, Button.One);
        yield return new(InputKey.F, Button.Two);
        yield return new(InputKey.J, Button.Three);
        yield return new(InputKey.K, Button.Four);
        yield return new(InputKey.Space, Button.ChangeMode);
        foreach (var binding in MovementBindings()) yield return binding;
    }

    internal static IEnumerable<KeyBinding> MovementBindings()
    {
        yield return new(InputKey.Z, Button.MoveLeft);
        yield return new(InputKey.X, Button.MoveRight);
        yield return new(InputKey.Left, Button.MoveLeftAlt);
        yield return new(InputKey.Right, Button.MoveRightAlt);
    }
}

// Lazer provides the failure override, mod settings UI, clock and audio adjustments.
public sealed class Cy2ModNoFail : ModNoFail;
public sealed class Cy2ModHalfTime : ModHalfTime;
public sealed class Cy2ModDoubleTime : ModDoubleTime;

public enum Button
{
    // Keep the original action IDs for saved bindings and autoplay.
    One = 0, Two = 1, Three = 2, Four = 3, ChangeMode = 4,
    // Separate actions keep both keys usable for chords outside Scan.
    [Description("Move left")] MoveLeft = 5,
    [Description("Move right")] MoveRight = 6,
    [Description("Move left (alternate)")] MoveLeftAlt = 7,
    [Description("Move right (alternate)")] MoveRightAlt = 8
}

// The additional keys are runtime inputs, not configurable shortcut rows.
// Keep their action IDs distinct for simultaneous presses and independent holds.
public partial class Controls(RulesetInfo info) : RulesetInputManager<Button>(info, 0, SimultaneousBindingMode.Unique)
{
    protected override KeyBindingContainer<Button> CreateKeyBindingContainer(RulesetInfo ruleset, int variant, SimultaneousBindingMode mode)
        => new GameplayBindings(ruleset, variant, mode);

    public partial class GameplayBindings(RulesetInfo info, int variant, SimultaneousBindingMode mode)
        : RulesetKeyBindingContainer(info, variant, mode)
    {
        protected override void ReloadMappings(IQueryable<RealmKeyBinding> mappings)
        {
            // Ignore legacy A-to-A rows that can still exist in older profiles.
            base.ReloadMappings(mappings.Where(b => b.ActionInt >= 0 && b.ActionInt <= (int)Button.MoveRightAlt));
            var configured = KeyBindings.ToList();
            // Older profiles predate steering. Preserve existing assignments on those keys.
            // Realm can box an action as Int32. Compare both as Button to recognise rebindings.
            foreach (var binding in Cy2Ruleset.MovementBindings())
                if (!configured.Any(b => (Button)b.Action == (Button)binding.Action || b.KeyCombination.Equals(binding.KeyCombination)))
                    configured.Add(binding);
            KeyBindings = WithHitKeys(configured).ToList();
        }
    }

    public static IEnumerable<IKeyBinding> WithHitKeys(IEnumerable<IKeyBinding> configured)
    {
        var used = new HashSet<InputKey>();
        foreach (var binding in configured)
        {
            if (binding.KeyCombination.Keys.Length == 1)
                used.Add(binding.KeyCombination.Keys[0]);
            yield return binding;
        }

        foreach (var key in Enum.GetValues<InputKey>())
        {
            if (key is not (>= InputKey.Keypad0 and <= InputKey.NonUSBackSlash
                or >= InputKey.Up and <= InputKey.Enter or >= InputKey.BackSpace and <= InputKey.End))
                continue;
            if (key is InputKey.D or InputKey.F or InputKey.J or InputKey.K || !used.Add(key)) continue;
            yield return new KeyBinding(key, (Button)key);
        }
    }
}

public partial class Stage(Cy2Ruleset ruleset, IBeatmap map, IReadOnlyList<Mod> mods)
    : DrawableRuleset<Pulse>(ruleset, map, mods)
{
    protected override void LoadComplete()
    {
        base.LoadComplete();
        if (this.FindClosestParent<osu.Game.Screens.Play.Player>() is { } player)
            Cy2ResultsIcon.Attach(player);
    }

    public override PlayfieldAdjustmentContainer CreatePlayfieldAdjustmentContainer() => new Frame();
    protected override osu.Game.Input.Handlers.ReplayInputHandler CreateReplayInputHandler(osu.Game.Replays.Replay replay)
        => new AutoInput(replay, x => new Vector2(x * Playfield.DrawWidth, Playfield.DrawHeight * .5f));
    protected override Playfield CreatePlayfield() => new Field(new Sweep(Beatmap.ControlPointInfo, flipVertical),
        Beatmap.HitObjects.FirstOrDefault()?.Diameter ?? NoteAppearance.Normal.Diameter);
    private readonly bool flipVertical = mods?.OfType<Cy2ModMirror>().Any(m => m.Vertical) == true;
    private readonly bool traceable = mods?.Any(m => m is ModTraceable) == true;

    public override DrawableHitObject<Pulse> CreateDrawableRepresentation(Pulse h) =>
        new Target(h, traceable && h != Beatmap.HitObjects.FirstOrDefault());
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
