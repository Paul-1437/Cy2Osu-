using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Formats;
using osu.Game.IO;
using osu.Game.Rulesets.Cy2Osu;
using osu.Framework.Input.Events;
using osu.Framework.Input.States;
using osu.Game.Beatmaps.ControlPoints;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Input.Bindings;
using osu.Framework.Testing.Input;
using osuTK.Input;

static void Check(bool passed, string message)
{
    if (!passed) throw new Exception(message);
}

var timing = new ControlPointInfo();
timing.Add(0, new TimingControlPoint { BeatLength = 500 });
timing.Add(1000, new TimingControlPoint { BeatLength = 250 });
var sweep = new Sweep(timing);
Check(Math.Abs(sweep.At(1000) - .5f) < .001 && Math.Abs(sweep.At(1500) - .92f) < .001
    && Math.Abs(sweep.At(2500) - .08f) < .001, "Tempo continuity");

int total = 0, holds = 0, chains = 0, dropped = 0, files = 0;
var rules = new Cy2Ruleset();
var bindings = rules.GetDefaultKeyBindings().ToDictionary(k => k.KeyCombination.Keys.Single(), k => (Button)k.Action);
Check(bindings.Values.Distinct().Count() == bindings.Count, "Keys must be independent");
foreach (var key in Enum.GetValues<InputKey>().Distinct().Where(k => k is >= InputKey.Keypad0 and <= InputKey.NonUSBackSlash))
    Check(bindings.ContainsKey(key), $"Missing hit key {key}");
Check(bindings[InputKey.Space] == Button.ChangeMode && !bindings.ContainsKey(InputKey.Escape)
    && !bindings.ContainsKey(InputKey.Tab), "Reserved controls");
Console.WriteLine($"PASS {bindings.Count - 1} independent hit keys");
using (var stage = new Stage(rules, new Beatmap<Pulse>(), []))
using (var frame = stage.CreatePlayfieldAdjustmentContainer())
    Check(frame.Width == 1 && frame.RelativeSizeAxes.HasFlag(Axes.X), "Full-width playfield");
foreach (var path in args.SelectMany(a => a.StartsWith("@") ? File.ReadLines(a[1..]) : new[] { a }))
{
    using var stream = File.OpenRead(path);
    using var reader = new LineBufferedReader(stream);
    var raw = Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
    files++;
    var working = new FlatWorkingBeatmap(raw);
    var map = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, []);
    var notes = map.HitObjects;
    Check(notes.Count > 0 && notes.All(n => n.Lane is >= 0 and <= 1 && n.Height is >= 0 and <= 1
        && n.Duration >= 0), "Invalid converted note");
    Check(notes.GroupBy(n => n.StartTime).All(g => g.Count() <= 4), "Chord overflow");
    var replay = new Performance(map).Generate();
    Check(replay.Frames.Count > 0 && ((ActionFrame)replay.Frames.Last()).Keys.Count == 0, "Auto release");
    total += notes.Count;
    holds += notes.Count(n => n.Duration > 0);
    chains += notes.Count(n => n.Chain);
    dropped += raw.HitObjects.Count - notes.Count;
    using var stage = rules.CreateDrawableRulesetWith(map, []);
    Check(stage.Playfield is Field, "Playfield creation");
}
Console.WriteLine($"PASS {files} files, {total} notes, {holds} holds, {chains} links, {dropped} removed");
using var host = new osu.Framework.Platform.HeadlessGameHost("Cy2Tests");
using var game = new Smoke();
host.Run(game);

partial class TestField() : Field(new Sweep(new()))
{
    public Box Line => InternalChildren.OfType<Box>().Single();
}

partial class TestBindings() : KeyBindingContainer<Button>(SimultaneousBindingMode.Unique)
{
    public override IEnumerable<IKeyBinding> DefaultKeyBindings => new Cy2Ruleset().GetDefaultKeyBindings();
}

partial class Smoke : osu.Framework.Game
{
    [osu.Framework.Allocation.Cached(typeof(osu.Game.Configuration.IGameplaySettings))] private readonly osu.Game.Configuration.IGameplaySettings settings = new Settings();
    [osu.Framework.Allocation.Cached(typeof(osu.Game.Skinning.ISkinSource))] private readonly osu.Game.Skinning.ISkinSource skin = new osu.Game.Skinning.SkinProvidingContainer(new osu.Game.Skinning.ArgonSkin(null));
    private TestField field;
    protected override void LoadComplete()
    {
        base.LoadComplete();
        var keyboard = new ManualInputManager();
        Add(keyboard);
        keyboard.Add(new TestBindings { Child = field = new TestField() });
        double start = Time.Current + 350;
        Target addNote(float lane, int length, int offset = 0, bool chain = false)
        {
            var note = new Pulse { StartTime = start + offset, EndTime = start + offset + length,
                Lane = lane, AimLane = lane, Height = .5f, Chain = chain };
            note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            var target = new Target(note);
            field.Add(target);
            return target;
        }
        var gold = addNote(.9f, 0, -180, true);
        var a = addNote(.25f, 0);
        var b = addNote(.50f, 400);
        var c = addNote(.75f, 400);
        var tap = addNote(.9f, 0, 900);
        var input = new InputState();
        void press(Button key) => field.OnPressed(new KeyBindingPressEvent<Button>(input, key));
        void release(Button key) => field.OnReleased(new KeyBindingReleaseEvent<Button>(input, key));
        float approachDiameter = 0;
        Scheduler.AddDelayed(() =>
        {
            approachDiameter = a.DrawWidth * a.Scale.X;
            var line = field.Line;
            if (line.DrawWidth != field.DrawWidth || line.DrawHeight != 3)
                throw new Exception("Judgement line should span the field");
        }, 100);
        Scheduler.AddDelayed(() => keyboard.Key(Key.Z), 135);
        Scheduler.AddDelayed(() =>
        {
            if (!gold.IsHit) throw new Exception("Z should tap a gold link without mouse movement");
        }, 240);
        Scheduler.AddDelayed(() =>
        {
            float hitDiameter = a.DrawWidth * a.Scale.X;
            if (approachDiameter <= 0 || hitDiameter <= approachDiameter || hitDiameter < 78)
                throw new Exception($"Note growth: {approachDiameter} to {hitDiameter}");
            press(Button.One);
            press(Button.One);
            if (!b.Accepts(Time.Current)) throw new Exception("Repeated key consumed a second note");
            keyboard.PressKey(Key.Number2);
            keyboard.PressKey(Key.Right);
            keyboard.ReleaseKey(Key.Right);
        }, 350);
        Scheduler.AddDelayed(() =>
        {
            if (!a.IsHit || !c.Judged || c.IsHit || b.Judged) throw new Exception("Chord or release judgement");
            press(Button.ChangeMode);
            release(Button.ChangeMode);
        }, 410);
        Scheduler.AddDelayed(() =>
        {
            if (!b.IsHit || field.Pin < .9f) throw new Exception("Hold completion or guide transition");
            keyboard.ReleaseKey(Key.Number2);
            press(Button.ChangeMode);
        }, 800);
        Scheduler.AddDelayed(() =>
        {
            if (field.Aim < .9f) throw new Exception("Aim transition");
            if ((tap.Position - field.Mouse).Length <= 42) throw new Exception("Expected distant cursor");
            keyboard.Key(Key.X);
        }, 1250);
        Scheduler.AddDelayed(() =>
        {
            if (!tap.IsHit) throw new Exception("Standard tap required cursor in Aim");
            Console.WriteLine("PASS distant cursor tap in Aim");
            Console.WriteLine("PASS gold tap, note growth, full-width line, mixed keyboard chord, release, hold, mode transitions");
            Exit();
        }, 1350);
    }
}

class Settings : osu.Game.Configuration.IGameplaySettings
{
    public osu.Framework.Bindables.IBindable<float> ComboColourNormalisationAmount { get; } = new osu.Framework.Bindables.BindableFloat();
    public osu.Framework.Bindables.IBindable<float> PositionalHitsoundsLevel { get; } = new osu.Framework.Bindables.BindableFloat();
}
