using osu.Framework.Allocation;
using System.ComponentModel;
using osu.Framework.Graphics;
using osu.Framework.Input;
using osu.Framework.Input.Bindings;
using osu.Framework.Input.Events;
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
    public override osu.Game.Overlays.Settings.RulesetSettingsSubsection CreateSettings() => new ReplaySettings(this);
    public override osu.Game.Screens.Ranking.Statistics.StatisticItem[] CreateStatisticsForScore(
        osu.Game.Scoring.ScoreInfo score, IBeatmap playableBeatmap) => TimingDistribution.Create(score, playableBeatmap);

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
        ModType.Conversion => [new Cy2ModDifficultyAdjust(), new Cy2ModDoubleLength(), new Cy2ModHoldOff(), new Cy2ModTargetPractice(), new Cy2ModMirror()],
        ModType.Automation => [new Cy2ModAutoplay(), new Cy2ModCinema(), new Cy2ModLocalReplay()],
        ModType.DifficultyReduction => [new Cy2ModEasy(), new Cy2ModNoFail(), new Cy2ModHalfTime()],
        ModType.DifficultyIncrease => [new Cy2ModHardRock(), new Cy2ModDoubleTime(), new Cy2ModHidden(),
            new OsuModTraceable(), new Cy2ModFlashlight(), new OsuModAccuracyChallenge()],
        ModType.Fun => [new Cy2ModHalfLength(), new Cy2ModMuted(), new Cy2ModFreezeFrame(), new Cy2ModSynesthesia(), new Cy2ModGrow(), new Cy2ModDeflate()],
        _ => []
    };
    public override IEnumerable<KeyBinding> GetDefaultKeyBindings(int variant = 0)
    {
        yield return new(InputKey.D, Button.One);
        yield return new(InputKey.F, Button.Two);
        yield return new(InputKey.J, Button.Three);
        yield return new(InputKey.K, Button.Four);
        yield return new(InputKey.M, Button.ChangeMode);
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
    // Separate actions keep both keys usable for chords outside Cy2catch.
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
        private KeyCombination[] modeKeys = [new(InputKey.M)];
        internal string ModeHint => string.Join(" / ", modeKeys.Select(k => string.Join("+", k.Keys)));
        internal bool MatchesSwitch(KeyDownEvent e) => modeKeys.Any(k =>
            k.Keys.Contains(KeyCombination.FromKey(e.Key)) &&
            k.IsPressed(KeyCombination.FromInputState(e.CurrentState), e.CurrentState, KeyCombinationMatchingMode.Modifiers));

        protected override void ReloadMappings(IQueryable<RealmKeyBinding> mappings)
        {
            // Ignore legacy A-to-A rows that can still exist in older profiles.
            base.ReloadMappings(mappings.Where(b => b.ActionInt >= 0 && b.ActionInt <= (int)Button.MoveRightAlt));
            var configured = KeyBindings.ToList();
            // Upgrade the original single Space binding only when M is free.
            var switches = configured.Where(b => (Button)b.Action == Button.ChangeMode).ToArray();
            if (switches.Length == 1 && switches[0].KeyCombination.Equals(new KeyCombination(InputKey.Space)) &&
                !configured.Any(b => b.KeyCombination.Keys.Contains(InputKey.M)))
                configured[configured.IndexOf(switches[0])] = new KeyBinding(InputKey.M, Button.ChangeMode);
            // Older profiles predate steering. Preserve existing assignments on those keys.
            // Realm can box an action as Int32. Compare both as Button to recognise rebindings.
            foreach (var binding in Cy2Ruleset.MovementBindings())
                if (!configured.Any(b => (Button)b.Action == (Button)binding.Action || b.KeyCombination.Equals(binding.KeyCombination)))
                    configured.Add(binding);
            modeKeys = configured.Where(b => (Button)b.Action == Button.ChangeMode).Select(b => b.KeyCombination).ToArray();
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
        if (KeyBindingInputManager is Controls { KeyBindingContainer: Controls.GameplayBindings bindings })
            ((Field)Playfield).SetModeHint(bindings.ModeHint);
        if (this.FindClosestParent<osu.Game.Screens.Play.Player>() is { } player)
        {
            LocalReplays.Configure(Dependencies.Get<osu.Framework.Platform.Storage>());
            Cy2ResultsIcon.Attach(player, () => recording != null && ReplayScore == null
                ? LocalReplays.Save(Beatmap, Mods, recording) : null,
                () => ((Field)Playfield).Timings(Beatmap.HitObjects));
        }
    }

    // The replay input manager replaces live input. Listen on its parent for
    // the mode shortcut only, leaving the generated performance untouched.
    protected override bool OnKeyDown(KeyDownEvent e)
    {
        if (automated && !IsPaused.Value && !e.Repeat &&
            (KeyBindingInputManager is Controls { KeyBindingContainer: Controls.GameplayBindings bindings }
                ? bindings.MatchesSwitch(e) : e.Key == osuTK.Input.Key.M))
        {
            ((Field)Playfield).SwitchMode();
            return true;
        }
        return base.OnKeyDown(e);
    }

    protected override bool OnTouchDown(TouchDownEvent e)
    {
        if (automated && !IsPaused.Value && Playfield is Field field && field.DrawWidth > 0 && field.DrawHeight > 0)
        {
            var position = field.ToLocalSpace(e.ScreenSpaceTouch.Position);
            if (field.InModeControl(new Vector2(position.X / field.DrawWidth, position.Y / field.DrawHeight)))
            {
                field.SwitchMode();
                return true;
            }
        }
        return base.OnTouchDown(e);
    }

    private osu.Game.Replays.Replay recording;

    protected override ReplayRecorder CreateReplayRecorder(osu.Game.Scoring.Score score)
    {
        recording = score.Replay;
        var field = (Field)Playfield;
        var recorder = new Cy2Recorder(score, field);
        field.TouchChanged = () => recorder.RecordFrame(true);
        return recorder;
    }

    public override PlayfieldAdjustmentContainer CreatePlayfieldAdjustmentContainer() => new Frame();
    protected override osu.Game.Input.Handlers.ReplayInputHandler CreateReplayInputHandler(osu.Game.Replays.Replay replay)
    {
        // Autoplay starts in Cy2. Field judges generated links in either mode.
        if (replay is LocalReplays.LegacyReplay || cinema)
            ((Field)Playfield).StartCatchReplay(replay is LocalReplays.LegacyReplay);
        if (replay is UnavailableReplay missing)
            ((Field)Playfield).ShowReplayError(missing.Reason);
        return new Cy2ReplayInput(replay, () => Playfield.DrawSize);
    }
    protected override Playfield CreatePlayfield() => new Field(Sweep.For(Beatmap, flipVertical),
        Beatmap.HitObjects.FirstOrDefault()?.Diameter ?? NoteAppearance.Normal.Diameter) { Automated = automated };
    private readonly bool automated = mods?.Any(m => m is Cy2ModAutoplay or Cy2ModCinema) == true;
    private readonly bool cinema = mods?.Any(m => m is Cy2ModCinema) == true;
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
