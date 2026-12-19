using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Formats;
using osu.Game.IO;
using osu.Game.Rulesets.Cy2Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Input.States;
using osu.Game.Beatmaps.ControlPoints;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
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
Check(Math.Abs(sweep.HoldSpan(500, 1250) - (sweep.At(1250) - sweep.At(500))) < .001,
    "Bar should match the line through tempo changes");
Check(Math.Abs(sweep.HoldSpan(1500, 2000) - 2 * sweep.HoldSpan(1500, 1750)) < .001
    && sweep.HoldSpan(1500, 1750) < 0, "Upward duration scaling");
Check(Math.Abs(sweep.HoldSpan(1250, 1750)) > .41, "Reversal must not cancel hold length");
using (var longBar = new HoldBar(sweep, new Pulse { StartTime = 1500, EndTime = 5500 }))
{
    longBar.SetProgress(1000, 3500);
    Check(longBar.Height is > 900 and <= 1000 && longBar.Rotation == 180, "Long hold fits");
    Check(Math.Abs(longBar.FilledHeight - longBar.Height / 2) < .01, "Halfway through long hold");
    longBar.SetProgress(1000, 5500);
    Check(longBar.FilledHeight == longBar.Height, "Hold finishes at end time");
}

int total = 0, holds = 0, chains = 0, dropped = 0, files = 0;
var rules = new Cy2Ruleset();
Check(rules.GetDefaultKeyBindings().Count() == 5, "Only four main keys and mode switch in settings");
using (var probe = new MappingProbe(rules.RulesetInfo))
{
    var saved = rules.GetDefaultKeyBindings().Append(new KeyBinding(InputKey.A, (Button)InputKey.A))
        .Select(b => new RealmKeyBinding(b.Action, b.KeyCombination, "cy2osu", 0));
    Check(probe.LoadProfile(saved).Count() == 77, "Existing profiles must not double-trigger");
}
var bindings = Controls.WithHitKeys(rules.GetDefaultKeyBindings()).ToDictionary(k => k.KeyCombination.Keys.Single(), k => (Button)k.Action);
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
    var pathSweep = new Sweep(map.ControlPointInfo);
    foreach (var n in notes.Where(n => n.Duration > 0))
    {
        float span = pathSweep.HoldSpan(n.StartTime, n.EndTime);
        Check(Math.Abs(span) > 0 && n.Height + span is >= -.0001f and <= 1.0001f, "Invalid hold extent");
    }
    var replay = new Performance(map).Generate();
    Check(replay.Frames.Count > 0 && ((ActionFrame)replay.Frames.Last()).Keys.Count == 0, "Auto release");
    total += notes.Count;
    holds += notes.Count(n => n.Duration > 0);
    chains += notes.Count(n => n.Chain);
    dropped += raw.HitObjects.Count - notes.Count;
    using var stage = new Stage(rules, map, []);
    Check(stage.FirstAvailableHitWindows.WindowFor(HitResult.Perfect) == 85 &&
          stage.FirstAvailableHitWindows.WindowFor(HitResult.Miss) == 85, "HUD timing range");
    Check(stage.Playfield is Field, "Playfield creation");
}
Console.WriteLine($"PASS {files} files, {total} notes, {holds} holds, {chains} links, {dropped} removed");
using var host = new osu.Framework.Platform.HeadlessGameHost("Cy2Tests");
using var game = new Smoke();
host.Run(game);

partial class MappingProbe(osu.Game.Rulesets.RulesetInfo info)
    : Controls.GameplayBindings(info, 0, SimultaneousBindingMode.Unique)
{
    public IEnumerable<IKeyBinding> LoadProfile(IEnumerable<RealmKeyBinding> saved)
    {
        ReloadMappings(saved.AsQueryable());
        return KeyBindings;
    }
}

partial class TestField() : Field(new Sweep(new()))
{
    public Box Line => InternalChildren.OfType<Box>().Single();
    public string Feedback => InternalChildren.OfType<osu.Game.Graphics.Sprites.OsuSpriteText>().Single().Text.ToString();
}

partial class TestTarget(Pulse pulse) : Target(pulse)
{
    public float Diameter => DrawWidth * InternalChildren.Single(c => c.GetType() == typeof(Container)).Scale.X;
    public HoldBar Bar => InternalChildren.OfType<HoldBar>().Single();
}

partial class TestBindings() : KeyBindingContainer<Button>(SimultaneousBindingMode.Unique)
{
    public override IEnumerable<IKeyBinding> DefaultKeyBindings => Controls.WithHitKeys(new Cy2Ruleset().GetDefaultKeyBindings());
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
        TestTarget addNote(float lane, int length, int offset = 0, bool chain = false)
        {
            var note = new Pulse { StartTime = start + offset, EndTime = start + offset + length,
                Lane = lane, Height = field.Path.At(start + offset), Chain = chain };
            note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            var target = new TestTarget(note);
            field.Add(target);
            return target;
        }
        var gold = addNote(.9f, 0, -180, true);
        var a = addNote(.25f, 0);
        var b = addNote(.50f, 400);
        var c = addNote(.75f, 400);
        var sustained = addNote(.85f, 1200);
        var tap = addNote(.9f, 0, 900);
        var input = new InputState();
        void press(Button key) => field.OnPressed(new KeyBindingPressEvent<Button>(input, key));
        void release(Button key) => field.OnReleased(new KeyBindingReleaseEvent<Button>(input, key));
        float approachDiameter = 0;
        float barLength = 0;
        void checkFixed()
        {
            if (sustained.X != sustained.HitObject.Lane * field.DrawWidth ||
                sustained.Y != sustained.HitObject.Height * field.DrawHeight ||
                sustained.Bar.DrawHeight != barLength)
                throw new Exception("Switching modes moved the hold");
        }
        Scheduler.AddDelayed(() =>
        {
            approachDiameter = a.Diameter;
            barLength = sustained.Bar.DrawHeight;
            if (barLength <= 0 || Math.Abs(barLength - 3 * b.Bar.DrawHeight) > .01)
                throw new Exception("Expected 3x duration bar before key press");
            var line = field.Line;
            if (line.DrawWidth != field.DrawWidth || line.DrawHeight != 3)
                throw new Exception("Judgement line should span the field");
        }, 100);
        Scheduler.AddDelayed(() => keyboard.Key(Key.Z), 135);
        Scheduler.AddDelayed(() =>
        {
            if (!gold.IsHit) throw new Exception("Z should tap a gold link without mouse movement");
            if (!field.Feedback.StartsWith("Early") || gold.Result.TimeOffset >= 0)
                throw new Exception($"Early timing: {field.Feedback}, offset {gold.Result.TimeOffset}");
        }, 240);
        Scheduler.AddDelayed(() =>
        {
            float hitDiameter = a.Diameter;
            if (approachDiameter <= 0 || hitDiameter <= approachDiameter || hitDiameter < 78)
                throw new Exception($"Note growth: {approachDiameter} to {hitDiameter}");
            press(Button.One);
            if (field.Feedback != "On time") throw new Exception($"Centre timing: {field.Feedback}");
            press(Button.One);
            if (!b.Accepts(Time.Current)) throw new Exception("Repeated key consumed a second note");
            keyboard.PressKey(Key.Number2);
            keyboard.PressKey(Key.Right);
            keyboard.ReleaseKey(Key.Right);
            keyboard.PressKey(Key.G);
        }, 350);
        Scheduler.AddDelayed(() =>
        {
            if (!a.IsHit || !c.Judged || c.IsHit || b.Judged) throw new Exception("Chord or release judgement");
            press(Button.ChangeMode);
            release(Button.ChangeMode);
        }, 410);
        Scheduler.AddDelayed(() =>
        {
            if (!b.IsHit || field.Guide < .9f) throw new Exception("Hold completion or guide transition");
            checkFixed();
            keyboard.ReleaseKey(Key.Number2);
            press(Button.ChangeMode);
        }, 800);
        Scheduler.AddDelayed(() =>
        {
            if (field.Aim < .9f) throw new Exception("Aim transition");
            checkFixed();
            if ((tap.Position - field.Mouse).Length <= 42) throw new Exception("Expected distant cursor");
            keyboard.Key(Key.X);
        }, 1290);
        Scheduler.AddDelayed(() =>
        {
            if (!tap.IsHit) throw new Exception("Standard tap required cursor in Aim");
            if (!field.Feedback.StartsWith("Late") || tap.Result.TimeOffset <= 0)
                throw new Exception($"Late timing: {field.Feedback}, offset {tap.Result.TimeOffset}");
            Console.WriteLine("PASS early, on time, late and native judgement offsets");
            Console.WriteLine("PASS distant cursor tap in Aim");
            Console.WriteLine("PASS gold tap, note growth, full-width line, mixed keyboard chord, release, hold, mode transitions");
        }, 1350);
        Scheduler.AddDelayed(() =>
        {
            if (!sustained.IsHit) throw new Exception("Hold did not finish across mode switches");
            Console.WriteLine("PASS fixed positions and duration bars across all modes");
            Exit();
        }, 1630);
    }
}

class Settings : osu.Game.Configuration.IGameplaySettings
{
    public osu.Framework.Bindables.IBindable<float> ComboColourNormalisationAmount { get; } = new osu.Framework.Bindables.BindableFloat();
    public osu.Framework.Bindables.IBindable<float> PositionalHitsoundsLevel { get; } = new osu.Framework.Bindables.BindableFloat();
}
