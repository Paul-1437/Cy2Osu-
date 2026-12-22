using osu.Game.Beatmaps;
using osu.Game.Beatmaps.Drawables;
using osu.Game.Graphics.Containers;
using osu.Game.Rulesets;
using osu.Game.Beatmaps.Formats;
using osu.Game.IO;
using osu.Game.Rulesets.Cy2Osu;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Rulesets.Judgements;
using osu.Game.Rulesets.Osu.Skinning.Argon;
using osu.Game.Rulesets.Mods;
using osu.Game.Input.Bindings;
using osu.Framework.Input.Events;
using osu.Framework.Input.States;
using osu.Game.Beatmaps.ControlPoints;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Colour;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using CircularProgress = osu.Framework.Graphics.UserInterface.CircularProgress;
using osu.Framework.Input.Bindings;
using osu.Framework.Testing;
using osu.Framework.Testing.Input;
using osu.Framework.Timing;
using osu.Framework.Audio.Track;
using osu.Framework.Bindables;
using osuTK.Input;

static void Check(bool passed, string message)
{
    if (!passed) throw new Exception(message);
}

ReleaseChecks.Run();
var timing = new ControlPointInfo();
timing.Add(0, new TimingControlPoint { BeatLength = 500 });
timing.Add(1000, new TimingControlPoint { BeatLength = 250 });
var sweep = new Sweep(timing);
Check(Target.EarlyReleaseGrade(HitResult.Perfect, .5) == HitResult.Miss &&
      Target.EarlyReleaseGrade(HitResult.Perfect, .501) == HitResult.Meh &&
      Target.EarlyReleaseGrade(HitResult.Perfect, .899) == HitResult.Meh &&
      Target.EarlyReleaseGrade(HitResult.Perfect, .9) == HitResult.Good &&
      Target.EarlyReleaseGrade(HitResult.Perfect, .999) == HitResult.Good, "Partial hold thresholds");
Check(Target.EarlyReleaseGrade(HitResult.Meh, .95) == HitResult.Meh, "Early release cannot improve the press");
Check(Math.Abs(sweep.At(1000) - .5f) < .001 && Math.Abs(sweep.At(1500) - .92f) < .001
    && Math.Abs(sweep.At(2500) - .08f) < .001, "Tempo continuity");
Check(!sweep.IsMovingDown(-1) && sweep.IsMovingDown(0) && sweep.IsMovingDown(1499) &&
    !sweep.IsMovingDown(1500) && !sweep.IsMovingDown(2499) && sweep.IsMovingDown(2500),
    "Direction across tempo changes and both reversals");
Check(!sweep.IsMovingDown(1499.75) && sweep.IsMovingDown(2499.75), "Rounded notes use the outgoing direction");
var fastSweep = new Sweep(timing, inverted: true, doubleLength: true);
foreach (var anchor in new[] { -250d, 750, 1000, 1250, 2500 })
foreach (var offset in new[] { -1000d, -180, -20, 0, 90, 240, 360 })
{
    double time = fastSweep.TimeAtOffset(anchor, offset);
    Check(sweep.VisualOffset(anchor, anchor + offset) == offset &&
          Math.Abs(fastSweep.VisualOffset(anchor, time) - offset) < .00001 &&
          Math.Abs((fastSweep.BeatAt(time) - fastSweep.BeatAt(anchor)) * 2 -
                   (sweep.BeatAt(anchor + offset) - sweep.BeatAt(anchor))) < .00001,
          "Animation distance must survive tempo changes, turns and Mirror");
}
Check(fastSweep.TimeAtOffset(1250, -1000) == 875, "Preview distance across a BPM change");
var standard = sweep.HoldRail(500, 1250);
Check(!standard.Full && Math.Abs(standard.Length - (sweep.At(1250) - sweep.At(500))) < .001,
    "Bar should match the line through tempo changes");
foreach (double turn in new[] { 1500d, 2500d })
{
    foreach (var (start, end) in new[] { (turn - 250, turn), (turn, turn + 250), (turn, turn + 1000) })
    {
        var rail = sweep.HoldRail(start, end);
        Check(!rail.Full && rail.Start == sweep.At(start) && rail.End == sweep.At(end),
            "A single-direction hold must keep its own endpoints even when it touches both boundaries");
        using var bar = new HoldBar(sweep, new Pulse { StartTime = start, EndTime = end });
        bar.SetProgress(1000, start);
        float extension = end == turn + 250 ? 32 : 0;
        Check(Math.Abs(bar.Height - extension - rail.Length * 1000) < .01 && bar.Y == 0 &&
            bar.Rotation == (rail.End < rail.Start ? 180 : 0) && bar.FilledHeight == 0,
            "Short bars start at full length in both directions");
        bar.SetProgress(1000, (start + end) / 2);
        Check(!bar.Full && Math.Abs(bar.Height - extension - rail.Length * 1000) < .01 &&
            Math.Abs(bar.FilledHeight - bar.Height / 2) < .01, "Boundary contact keeps the ordinary hold fill");
        Check(bar.Masking && bar.CornerRadius == 24 && bar.BorderThickness == 0,
            "Short holds should have round ends without a border in both directions");
        Check(bar.Width == 48 && bar.Children.Count == 2 && bar.Children.All(c => c.RelativeSizeAxes == Axes.X && c.Width == 1) &&
            Math.Abs(bar.Children.Sum(c => c.Height) - bar.Height) < .001,
            "Track and fill should share the full width without overlapping");
        var expectedColour = Colour4.FromHex(rail.End < rail.Start ? "A15A8B" : "904948");
        var hsv = expectedColour.ToHSV();
        Check(bar.HeadColour == expectedColour && bar.Children[0].Colour.Equals((ColourInfo)Colour4.White.Opacity(.75f)) &&
            bar.Children[1].Colour.Equals((ColourInfo)Colour4.FromHSV(hsv.X, hsv.Y * .5f, hsv.Z * 1.4f, .75f)),
            "Short hold fill should be half as saturated and 40% brighter with 75% opacity");
    }
    Check(!sweep.HoldRail(turn - 1, turn + 1).Full && !sweep.HoldRail(turn, turn + 1001).Full &&
          !sweep.HoldRail(turn - 10, turn + 1010).Full && sweep.HoldRail(turn - 200, turn + 1010).Full,
        "Only visible changes of direction require a gold hold");
}
foreach (var length in Enum.GetValues<SweepLength>())
foreach (bool mirror in new[] { false, true })
{
    var path = new Sweep(new ControlPointInfo(), mirror, length);
    double span = (int)length * 500;
    double radius = span * NoteAppearance.Normal.Diameter / (2 * NoteLayout.Height * (1 - 2 * Sweep.Margin));
    foreach (double turn in new[] { span, 2 * span })
    {
        Check(path.HoldRail(turn - radius - 1, turn + radius + 1).Full,
            "Both legs clear the head");
        foreach (var (before, after) in new[] { (radius - 1, span / 3), (span / 3, radius - 1), (10d, 10d) })
        {
            var note = new Pulse { StartTime = turn - before, EndTime = turn + after };
            using var bar = new HoldBar(path, note);
            bar.SetProgress(NoteLayout.Height, turn);
            bool pointsUp = before >= after ? path.IsMovingDown(turn) : !path.IsMovingDown(turn);
            Check(!bar.Full && bar.Y == 0 && bar.Height > 0 &&
                (bar.Rotation == 180) == pointsUp &&
                Math.Abs(bar.FilledHeight / bar.Height - before / (before + after)) < .001,
                "Short bar follows the longer leg and fills across the turn");
            bar.SetProgress(NoteLayout.Height, note.EndTime);
            Check(bar.FilledHeight == bar.Height, "Short bar fills at the original release");
        }
    }
}
foreach (bool inverted in new[] { false, true })
foreach (bool doubleLength in new[] { false, true })
foreach (bool outline in new[] { false, true })
foreach (float fit in new[] { .5f, 1f })
{
    var path = new Sweep(new ControlPointInfo(), inverted, doubleLength);
    double crossingTime = doubleLength ? 1000 : 2000;
    foreach (double turn in new[] { crossingTime, 2 * crossingTime })
    {
        double start = turn - 400, end = turn - 10;
        using var bar = new HoldBar(path, new Pulse { StartTime = start, EndTime = end }, outline);
        bar.SetProgress(600, end, fit);
        float tail = path.At(start) * 600 + (bar.Rotation == 180 ? -bar.Height : bar.Height);
        Check(!bar.Full && Math.Abs(tail - path.At(turn) * 600) < .001 &&
            (outline || bar.FilledHeight == bar.Height), "Short tail must stop at the line and fill on time");
    }
}
Console.WriteLine("PASS bounded short holds in both directions, Mirror, Double Length and Traceable");
Check(!sweep.HoldRail(1499.75, 1750).Full && !sweep.HoldRail(1250, 1500.25).Full,
    "Half-millisecond timestamp rounding should count as touching the boundary");
Check(!sweep.HoldRail(1520, 1690).Full && !sweep.HoldRail(1500, 1500).Full, "Ordinary holds and taps");
using (var tiny = new HoldBar(sweep, new Pulse { StartTime = 1510, EndTime = 1520 }))
{
    tiny.SetProgress(500, 1515);
    Check(tiny.CornerRadius == tiny.Height / 2 && tiny.BorderThickness < tiny.CornerRadius &&
        Math.Abs(tiny.FilledHeight - tiny.Height / 2) < .001, "A very short hold should keep its duration and fit its corners");
}
using (var longBar = new HoldBar(sweep, new Pulse { StartTime = 1500, EndTime = 5500 }))
{
    longBar.SetProgress(1000, 3500);
    Check(longBar.Full && Math.Abs(longBar.Height - 840) < .01 && longBar.Rotation == 180, "Multiple reversals during a hold");
    Check(longBar.Width == 48 && longBar.FilledHeight == 0 && longBar.CornerRadius == 0, "Yellow rail stays square without fill");
    longBar.SetProgress(1000, 5500);
    Check(longBar.FilledHeight == 0, "No column at completion");
}
using (var crossing = new HoldBar(sweep, new Pulse { StartTime = 1250, EndTime = 1750 }))
{
    crossing.SetProgress(1000, 1500);
    Check(Math.Abs(crossing.Y + sweep.At(1250) * 1000 - 80) < .01 && crossing.Height > 839,
        "A hold crossing a reversal must begin at the border without moving the head");
}
var normal = NoteAppearance.Normal;
var hr = NoteAppearance.HardRock;
Check(normal.Opacity(1000) == 0 && normal.Opacity(820) == .5f && normal.Opacity(640) == 1,
    "Normal should fade over 360 ms");
Check(hr.Opacity(550) == 0 && hr.Opacity(500) is > 0 and < 1 && hr.Opacity(352) == 1,
    "Hard Rock should fade over 36% of its approach");
var sequence = new List<Pulse> { new() { StartTime = 0, EndTime = 1000 } };
sequence.AddRange(Enumerable.Range(0, 7).Select(i => new Pulse { StartTime = 500, EndTime = 500, Lane = i / 8f }));
sequence.Add(new Pulse { StartTime = 501, EndTime = 501 });
ChartConverter.LimitChords(sequence);
Check(sequence.Count == 6 && sequence.Count(n => n.StartTime == 500) == 4 && sequence.Last().StartTime == 501,
    "Only the five-plus chord should be trimmed");
var chordReplay = new Performance(new Beatmap<Pulse> { HitObjects = sequence }).Generate();
Check(chordReplay.Frames.Cast<ActionFrame>().Any(f => f.Keys.Count == 5 &&
    f.Keys.All(key => key is < Button.ChangeMode or > Button.MoveRightAlt)),
    "An existing hold must not block a four-note chord");
Console.WriteLine("PASS fade, boundary bars, chord cap and simultaneous hold autoplay");

var windows = new PulseWindows();
var referenceWindows = new osu.Game.Rulesets.Osu.Scoring.OsuHitWindows();
foreach (double od in new[] { -10d, 0, 2, 5, 6, 6.7, 8, 10, 11 })
{
    referenceWindows.SetDifficulty(od);
    windows.SetDifficulty(od);
    for (double offset = -401; offset <= 401; offset += .5)
    {
        var expectedGrade = referenceWindows.ResultFor(offset) switch
        {
            HitResult.Great => HitResult.Perfect,
            HitResult.Ok => HitResult.Good,
            var other => other
        };
        Check(windows.ResultFor(offset) == expectedGrade, $"Standard windows at OD {od}, offset {offset}");
    }
}

static void checkSpacing(List<Pulse> notes, Sweep sweep)
{
    var visible = new List<(Pulse note, float low, float high)>();
    foreach (var n in notes)
    {
        float centre = Math.Min(n.Lane, 1 - n.Lane) * NoteLayout.Width;
        Check(centre - n.Diameter / 2 >= NoteLayout.SidePadding * NoteLayout.Width, "Head in horizontal safe area");
        // At the start of contraction the head is under 82% of full size.
        Check(centre >= n.Diameter * .82f * NoteLayout.RingRatio / 2, "Approach ring clipped at the side");
        visible.RemoveAll(p => p.note.EndTime + p.note.HitRadiusMs + NoteLayout.Feedback < n.StartTime - n.Appearance.Approach);
        var rail = sweep.HoldRail(n.StartTime, n.EndTime);
        float low = Math.Min(rail.Start, rail.End), high = Math.Max(rail.Start, rail.End);
        foreach (var p in visible)
        {
            float dx = Math.Abs(n.Lane - p.note.Lane);
            float dy = Math.Max(low - p.high, p.low - high);
            foreach (var (w,h) in new[] { (1280f,590f), (960f,640f), (1600f,500f) })
            {
                float sum = (n.Diameter + p.note.Diameter) / 2 * Math.Min(1, Math.Min(w / 1280, h / 590));
                if (n.StartTime == p.note.StartTime)
                    Check(dx * w >= sum, "Overlapping chord");
                else if (Math.Max(dx * 1280, dy * 590) >= n.Diameter + 10)
                    Check(dx * w >= sum || dy * h >= sum, "Head entered clear space");
            }
        }
        visible.Add((n,low,high));
    }
}

var dense = Enumerable.Range(0, 28).Select(i => new Pulse
{
    Lane = .5f, Height = sweep.At(i * 5), StartTime = i * 5, EndTime = i * 5
}).ToList();
dense.AddRange(Enumerable.Range(0, 4).Select(_ => new Pulse { Lane = .5f, Height = sweep.At(140), StartTime = 140, EndTime = 140 }));
NoteLayout.Arrange(dense, sweep);
Check(dense.Count == 32 && dense.All(n => n.Diameter >= 136), "Dense runs should retain full heads");
checkSpacing(dense, sweep);
Check(dense.All(n => n.Height == sweep.At(n.StartTime)) && dense[0].Lane == .5f, "Keep chart positions where possible");
Console.WriteLine("PASS dense same-lane stream and timing cutoffs");
var atEdges = new[] { 0f, 1f, .01f, .99f }.Select(x => new Pulse
{
    Lane = x, Height = sweep.At(250), StartTime = 250, EndTime = 2000
}).ToList();
NoteLayout.Arrange(atEdges, sweep);
checkSpacing(atEdges, sweep);
Check(atEdges.Min(n => n.Lane) < .12f && atEdges.Max(n => n.Lane) > .88f, "Usable width");
Console.WriteLine("PASS left/right padding for four simultaneous boundary holds");

int total = 0, holds = 0, chains = 0, dropped = 0, files = 0;
var rules = new Cy2Ruleset();
GameplayMods.Validate();
ReplayLibraryTests.Run();
var osuStandard = new OsuRuleset();
var context = new ScoreMultiplierContext(new BeatmapDifficulty());
var actual = rules.CreateScoreMultiplierCalculator(context);
var expected = osuStandard.CreateScoreMultiplierCalculator(context);
int combinations = 0;
foreach (var rate in Enumerable.Range(50, 151))
{
    foreach (var pitch in new[] { true, false })
    for (int mask = 0; mask < 12; mask++)
    {
        var names = new List<string>();
        if ((mask & 1) != 0) names.Add("NF");
        if ((mask & 2) != 0) names.Add("AT");
        if (mask >= 4) names.Add(mask >= 8 ? "EZ" : "HR");
        if (rate != 100) names.Add(rate < 100 ? "HT" : "DT");
        Mod[] configure(osu.Game.Rulesets.Ruleset mode)
        {
            var mods = names.Select(name => mode.CreateModFromAcronym(name)).ToArray();
            foreach (var mod in mods.OfType<ModRateAdjust>())
            {
                mod.SpeedChange.Value = rate / 100.0;
                if (mod is ModDoubleTime dt) dt.AdjustPitch.Value = pitch;
                if (mod is ModHalfTime ht) ht.AdjustPitch.Value = pitch;
            }
            return mods;
        }
        var score = actual.CalculateFor(configure(rules));
        var reference = expected.CalculateFor(configure(osuStandard));
        Check(Math.Abs(score - reference) < 1e-9,
            $"{string.Join('+', names)} at {rate}%: {score} != {reference}");
        combinations++;
    }
}
Console.WriteLine($"PASS {combinations} osu!standard score comparisons");
var trace = rules.CreateModFromAcronym("TC");
var light = (Cy2ModFlashlight)rules.CreateModFromAcronym("FL");
var standardLight = (osu.Game.Rulesets.Osu.Mods.OsuModFlashlight)osuStandard.CreateModFromAcronym("FL");
var standardTrace = osuStandard.CreateModFromAcronym("TC");
Check(trace.Type == ModType.DifficultyIncrease && light.Type == ModType.DifficultyIncrease &&
    actual.CalculateFor([trace]) == expected.CalculateFor([standardTrace]) &&
    actual.CalculateFor([light]) == expected.CalculateFor([standardLight]), "TC and FL defaults");
foreach (var size in new[] { .5f, 1, 1.6f, 2 })
foreach (var combo in new[] { false, true })
foreach (var delay in new[] { 120, 360, 1200 })
{
    light.SizeMultiplier.Value = standardLight.SizeMultiplier.Value = size;
    light.ComboBasedSize.Value = standardLight.ComboBasedSize.Value = combo;
    light.FollowDelay.Value = standardLight.FollowDelay.Value = delay;
    var copy = (Cy2ModFlashlight)light.DeepClone();
    Check(copy.SizeMultiplier.Value == size && copy.ComboBasedSize.Value == combo &&
        copy.FollowDelay.Value == delay, "Flashlight settings round trip");
    Check(Math.Abs(actual.CalculateFor([trace, copy]) - expected.CalculateFor([standardTrace, standardLight])) < 1e-9,
        "Traceable with customised Flashlight multiplier");
}
light.ResetSettingsToDefaults();
using (var stage = new Stage(rules, new Beatmap<Pulse>(), [light]))
{
    light.ApplyToDrawableRuleset(stage);
    var overlay = stage.Overlays.ChildrenOfType<ModFlashlight<Pulse>.Flashlight>().Single();
    foreach (int combo in new[] { 0, 100, 200, 0 })
    {
        overlay.Combo.Value = combo;
        Check(overlay.GetSize() == standardLight.DefaultFlashlightSize * (combo >= 200 ? .625f : combo >= 100 ? .8125f : 1),
            "Flashlight combo size");
    }
}
Console.WriteLine("PASS TC and FL settings, scoring, native flashlight overlay and combo size");
var noFail = (ModNoFail)rules.CreateModFromAcronym("NF");
Check(!noFail.PerformFail() && !noFail.RestartOnFail, "No Fail must allow play to continue");
var half = (ModHalfTime)rules.CreateModFromAcronym("HT");
var twice = (ModDoubleTime)rules.CreateModFromAcronym("DT");
var easy = (Cy2ModEasy)rules.CreateModFromAcronym("EZ");
var nativeEasy = (ModEasyWithExtraLives)osuStandard.CreateModFromAcronym("EZ");
Check(rules.CreateModFromAcronym("HR").Description.Equals(osuStandard.CreateModFromAcronym("HR").Description),
    "Hard Rock description differs from osu!standard");
Check(easy.Retries.Value == 2 && easy.Type == ModType.DifficultyReduction &&
    easy.IncompatibleMods.Any(t => t.IsInstanceOfType(new Cy2ModHardRock())) &&
    easy.IncompatibleMods.Any(t => t.IsInstanceOfType(new Cy2ModDifficultyAdjust())), "Easy defaults and conflicts");
for (int lives = 0; lives <= 10; lives++)
{
    easy.Retries.Value = nativeEasy.Retries.Value = lives;
    Check(easy.DeepClone().Equals(easy) && actual.CalculateFor([easy]) == expected.CalculateFor([nativeEasy]),
        $"Easy multiplier for {lives} lives");
}
easy.ResetSettingsToDefaults();
var playEasy = (Cy2ModEasy)easy.DeepClone();
using (var health = rules.CreateHealthProcessor(0))
{
    playEasy.ApplyToHealthProcessor(health);
    playEasy.ApplyToPlayer(null);
    for (int life = 0; life < 2; life++)
    {
        health.Health.Value = 0;
        Check(!playEasy.PerformFail() && health.Health.Value == 1, "Easy must refill health");
    }
    Check(playEasy.PerformFail(), "Easy should fail after both extra lives");
}
Console.WriteLine("PASS Easy lives, scoring and conflicts, native Hard Rock description");
Check(half.IncompatibleMods.Any(t => t.IsInstanceOfType(twice)) &&
      twice.IncompatibleMods.Any(t => t.IsInstanceOfType(half)), "Speed mods must be exclusive");

static void checkRate(ModRateAdjust mod, BindableBool pitch, double initial, double min, double max, double custom)
{
    var speed = mod.SpeedChange;
    Check(speed.Value == initial && speed.MinValue == min && speed.MaxValue == max &&
          speed.Precision == .01 && !pitch.Value,
        $"{mod.Acronym} defaults");
    using var track = new TrackVirtual(60000, "Cy2 speed test");
    mod.ApplyToTrack(track);
    speed.Value = custom;
    Check(Math.Abs(mod.ApplyToRate(1000, 1) - custom) < .0001, "Gameplay speed");
    foreach (bool enabled in new[] { false, true, false })
    {
        pitch.Value = enabled;
        double tempo = track.AggregateTempo.Value;
        double frequency = track.AggregateFrequency.Value;
        Check(Math.Abs(tempo - (enabled ? 1 : custom)) < .0001 &&
              Math.Abs(frequency - (enabled ? custom : 1)) < .0001,
              $"{mod.Acronym} pitch {enabled}, tempo {tempo}, frequency {frequency}");
    }
    pitch.Value = true;
    var copy = mod.DeepClone();
    Check(copy.Equals(mod) && !copy.UsesDefaultConfiguration, "Speed and pitch configuration round trip");
    mod.ResetSettingsToDefaults();
    Check(speed.Value == initial && !pitch.Value, "Reset rate and pitch");
}
checkRate(half, half.AdjustPitch, .75, .5, .99, .83);
checkRate(twice, twice.AdjustPitch, 1.5, 1.01, 2, 1.28);
Console.WriteLine("PASS No Fail, HT/DT exclusivity, rates, pitch switching and configuration");
var da = (Cy2ModDifficultyAdjust)rules.CreateModFromAcronym("DA");
Check(da.Type == ModType.Conversion, "DA category");
Check(da.IncompatibleMods.Any(t => t.IsInstanceOfType(new Cy2ModHardRock())), "DA conflicts with HR");
var original = new BeatmapDifficulty { DrainRate = 5, OverallDifficulty = 5, ApproachRate = 5 };
var daContext = new ScoreMultiplierContext(original);
var daScore = rules.CreateScoreMultiplierCalculator(daContext);
var nativeScore = osuStandard.CreateScoreMultiplierCalculator(daContext);
foreach (var (hp, od, ar) in new (float?, float?, float?)[]
         { (null,null,null), (4.5f,null,null), (null,5.5f,null), (null,null,4.5f), (4.5f,5.5f,5.5f), (11,11,-10) })
{
    var native = new osu.Game.Rulesets.Osu.Mods.OsuModDifficultyAdjust();
    da.ExtendedLimits.Value = native.ExtendedLimits.Value = true;
    da.DrainRate.Value = native.DrainRate.Value = hp;
    da.OverallDifficulty.Value = native.OverallDifficulty.Value = od;
    da.ApproachRate.Value = native.ApproachRate.Value = ar;
    Check(da.DeepClone().Equals(da) && da.ApproachRate.Value == ar, "DA configuration round trip");
    double reference = nativeScore.CalculateFor([native]);
    if (od == 5.5f && hp == null && ar == null) Check(reference == .75, "Half-point OD change multiplier");
    Check(Math.Abs(daScore.CalculateFor([da]) - reference) < 1e-9, $"DA multiplier {hp}/{od}/{ar}");
    Check(Math.Abs(daScore.CalculateFor([da,noFail,twice]) - nativeScore.CalculateFor(
        [native,osuStandard.CreateModFromAcronym("NF"),osuStandard.CreateModFromAcronym("DT")])) < 1e-9, "DA stack");
}
Console.WriteLine("PASS Difficulty Adjust scoring against osu!standard, including NF + DT");
da.ResetSettingsToDefaults();
da.DrainRate.Value = 8;
da.OverallDifficulty.Value = 10;
da.ApproachRate.Value = 10;
var relaxed = new Cy2ModDifficultyAdjust();
relaxed.DrainRate.Value = 2;
relaxed.OverallDifficulty.Value = 2;
relaxed.ApproachRate.Value = 5;
var hpOnly = new Cy2ModDifficultyAdjust();
hpOnly.DrainRate.Value = 3;
FlatWorkingBeatmap streamMap(int interval, int count = 64, int chordSize = 1)
{
    var source = new Beatmap();
    source.BeatmapInfo.Ruleset = osuStandard.RulesetInfo;
    for (int i = 0; i < count; i++)
        source.HitObjects.Add(new osu.Game.Rulesets.Osu.Objects.HitCircle { StartTime = 1000 + i / chordSize * interval });
    return new FlatWorkingBeatmap(source);
}
var accents = new Beatmap();
accents.BeatmapInfo.Ruleset = osuStandard.RulesetInfo;
accents.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 500 });
void accent(double time, bool combo = true) =>
    accents.HitObjects.Add(new osu.Game.Rulesets.Osu.Objects.HitCircle { StartTime = time, NewCombo = combo });
accent(500);
accent(1000);
accents.HitObjects.Add(new osu.Game.Rulesets.Osu.Objects.Spinner { StartTime = 2500, EndTime = 4600, NewCombo = true });
accent(5000);
accent(5100);
accent(6000);
accent(6000);
accent(8000, false);
var doubles = (Beatmap<Pulse>)new FlatWorkingBeatmap(accents).GetPlayableBeatmap(rules.RulesetInfo, []);
var groups = doubles.HitObjects.GroupBy(n => n.StartTime).ToArray();
Check(groups.Select(g => g.Count()).SequenceEqual([2, 1, 2, 1, 1, 2, 2]) &&
    groups.All(g => g.All(n => n.ChordSize == g.Count()) && g.Select(n => n.Lane).Distinct().Count() == g.Count()) &&
    groups[2].All(n => n.EndTime == 4600), "Double spacing, hold length, dense notes and existing chord");
var tapsOnly = (Beatmap<Pulse>)new FlatWorkingBeatmap(accents).GetPlayableBeatmap(rules.RulesetInfo, [new Cy2ModHoldOff()]);
Check(tapsOnly.HitObjects.All(n => n.Duration == 0) && tapsOnly.HitObjects.Select(n => (n.StartTime, n.ChordSize, n.Chain))
    .SequenceEqual(doubles.HitObjects.Select(n => (n.StartTime, n.ChordSize, n.Chain))),
    "Hold Off must preserve double starts without generating links or release notes");
var autoFrames = new Performance(doubles).Generate().Frames.Cast<ActionFrame>().ToArray();
Check(autoFrames.Single(f => f.Time == 2500).Keys.Distinct().Count() == 2 &&
    autoFrames.Single(f => f.Time == 4600).Keys.Count == 0, "Autoplay double hold");
Console.WriteLine("PASS double tap and hold conversion, spacing and autoplay");
var streamTest = streamMap(250);
var untimedPractice = streamTest.GetPlayableBeatmap(rules.RulesetInfo, [new Cy2ModTargetPractice()]);
Check(untimedPractice.HitObjects.Count > 1, "Target Practice needs a default beat on maps without timing points");
Check(streamMap(250, 0).GetPlayableBeatmap(rules.RulesetInfo, [new Cy2ModTargetPractice()]).HitObjects.Count == 0,
    "Empty maps should have no practice targets");
var selected = new Beatmap();
selected.BeatmapInfo.Ruleset = osuStandard.RulesetInfo;
selected.Difficulty.OverallDifficulty = 6;
for (int i = 0; i < 5; i++)
    selected.HitObjects.Add(new osu.Game.Rulesets.Osu.Objects.HitCircle { StartTime = 100 });
selected.HitObjects.Add(new osu.Game.Rulesets.Osu.Objects.Spinner { StartTime = 1500, EndTime = 2000 });
selected.HitObjects.Add(new osu.Game.Rulesets.Osu.Objects.Spinner { StartTime = 3500, EndTime = 4500 });
var selectedMap = new FlatWorkingBeatmap(selected);
foreach (Mod[] enabled in new Mod[][] { [new Cy2ModHoldOff()], [new Cy2ModHoldOff(), new Cy2ModDoubleLength()],
    [new Cy2ModHalfLength(), new Cy2ModHoldOff()] })
{
    var converted = (Beatmap<Pulse>)selectedMap.GetPlayableBeatmap(rules.RulesetInfo, enabled);
    Check(converted.HitObjects.All(n => n.Duration == 0 && !n.Chain) &&
        converted.GetStatistics().Select(s => s.Content).SequenceEqual(["6", "0", "0"]) &&
        converted.HitObjects.TakeLast(2).Select(n => n.StartTime).SequenceEqual([1500d, 3500d]),
        "Hold Off must replace both hold types with one tap per head");
}
Console.WriteLine("PASS Hold Off, double holds, short and long holds, length mods and statistics");
var stats = selectedMap.GetPlayableBeatmap(rules.RulesetInfo, []).GetStatistics().ToArray();
Check(stats.Select(s => s.Name.ToString()).SequenceEqual(["Taps", "Short Holds", "Long Holds"]) &&
      stats.Select(s => s.Content).SequenceEqual(["4", "1", "1"]) &&
      Math.Abs(stats.Sum(s => s.BarDisplayLength.Value) - 1) < .001,
    "Song select should count converted notes after trimming the chord and distinguish boundary contact from crossing");
Check(streamMap(250, 0).GetPlayableBeatmap(rules.RulesetInfo, []).GetStatistics().All(s =>
    s.Content == "0" && s.BarDisplayLength == 0), "Empty map statistics");
foreach (Mod[] enabled in new Mod[][] { [], [easy], [new Cy2ModHardRock()], [da], [relaxed], [hpOnly], [twice] })
{
    var playable = selectedMap.GetPlayableBeatmap(rules.RulesetInfo, enabled);
    var accuracy = rules.GetBeatmapAttributesForDisplay(selected.BeatmapInfo, enabled).Single(a => a.Acronym == "OD");
    if (enabled.Length == 0)
        Check(accuracy.AdjustedValue == 6 && accuracy.AdditionalMetrics.Select(m => m.Value.ToString())
            .SequenceEqual(["±43.5 ms", "±91.5 ms", "±139.5 ms"]), "OD 6 tooltip");
    referenceWindows.SetDifficulty(accuracy.AdjustedValue);
    Check(accuracy.AdjustedValue == playable.Difficulty.OverallDifficulty && accuracy.AdditionalMetrics.Length == 3 &&
        playable.HitObjects.All(n => n.HitWindows.WindowFor(HitResult.Perfect) == referenceWindows.WindowFor(HitResult.Great) &&
            n.HitWindows.WindowFor(HitResult.Good) == referenceWindows.WindowFor(HitResult.Ok) &&
            n.HitWindows.WindowFor(HitResult.Meh) == referenceWindows.WindowFor(HitResult.Meh)),
        $"Displayed OD {accuracy.AdjustedValue} and gameplay OD {playable.Difficulty.OverallDifficulty} must agree ({enabled.FirstOrDefault()?.Acronym})");
}
Console.WriteLine("PASS song select counts, native hit windows and adjusted Accuracy");
double drain(Cy2ModDifficultyAdjust adjust)
{
    var playable = streamTest.GetPlayableBeatmap(rules.RulesetInfo, [adjust]);
    using var processor = (DrainingHealthProcessor)rules.CreateHealthProcessor(1000);
    processor.ApplyBeatmap(playable);
    return processor.DrainRate;
}
Check(drain(da) > drain(relaxed), "HP 8 should drain faster than HP 2");
var testCalculator = rules.CreateDifficultyCalculator(streamTest);
var baseStars = testCalculator.Calculate().StarRating;
Check(rules.CreateDifficultyCalculator(streamMap(250, 0)).Calculate().StarRating == 0 &&
    rules.CreateDifficultyCalculator(streamMap(125)).Calculate().StarRating > baseStars &&
    testCalculator.Calculate([noFail]).StarRating == baseStars, "Empty map, stream density and NF ratings");
Check(testCalculator.CalculateTimed().Last().Attributes.StarRating == baseStars, "Final timed star rating");
var fastCalculator = rules.CreateDifficultyCalculator(streamMap(75));
var fastStars = fastCalculator.Calculate().StarRating;
Console.WriteLine($"Reading comparison: 250 ms {baseStars:F3}, 75 ms {fastStars:F3}");
Check(Math.Round(baseStars, 2) == 2.29 && fastStars is > 6.90 and < 7.50 &&
      fastCalculator.CalculateTimed().Last().Attributes.StarRating == fastStars,
    $"OD 5 stream ratings should preserve 2.29 and modestly raise 6.90, got {baseStars:F2} and {fastStars:F2}");
// Identical rhythms with different head spacing isolate the spatial reading cost.
double burstStars(float[] lanes)
{
    var source = new Beatmap();
    source.BeatmapInfo.Ruleset = osuStandard.RulesetInfo;
    for (int burst = 0; burst < 8; burst++)
        for (int i = 0; i < lanes.Length; i++)
            source.HitObjects.Add(new osu.Game.Rulesets.Osu.Objects.HitCircle
            {
                StartTime = 500 + burst * 4000 + i * 125,
                Position = new osuTK.Vector2(lanes[i] * 512, 192)
            });
    return rules.CreateDifficultyCalculator(new FlatWorkingBeatmap(source)).Calculate().StarRating;
}
double spreadStars = burstStars([.12f, .58f, .88f, .27f, .73f, .42f]);
double crowdedStars = burstStars([.12f, .12f, .12f, .12f, .12f, .12f]);
Check(crowdedStars > spreadStars && crowdedStars < spreadStars * 1.05,
    $"Shared timing should yield a modest crowding premium: spread {spreadStars:F4}, crowded {crowdedStars:F4}");
Console.WriteLine($"PASS same rhythm, spread {spreadStars:F3}, crowded {crowdedStars:F3}");
var chords = rules.CreateDifficultyCalculator(streamMap(250, 128, 2));
var chordStars = chords.Calculate().StarRating;
Check(chordStars > baseStars && chords.CalculateTimed().Last().Attributes.StarRating == chordStars,
    "Simultaneous taps increase strain and agree with timed difficulty");
Check(testCalculator.Calculate([hpOnly]).StarRating == baseStars, "HP changes only drain");
var custom = new Cy2ModDifficultyAdjust();
custom.ExtendedLimits.Value = true;
custom.ApproachRate.Value = 11;
var fastNotes = (Beatmap<Pulse>)streamTest.GetPlayableBeatmap(rules.RulesetInfo, [custom]);
Check(fastNotes.HitObjects.All(n => n.Appearance.Approach == 300 && n.Appearance.FadeIn < 300 &&
    n.HitRadiusMs == PulseWindows.DefaultRadius) && testCalculator.Calculate([custom]).StarRating > baseStars,
    "AR 11 shortens warning and fade without changing accuracy");
custom.ApproachRate.Value = null;
custom.OverallDifficulty.Value = 11;
var preciseNotes = (Beatmap<Pulse>)streamTest.GetPlayableBeatmap(rules.RulesetInfo, [custom]);
Check(preciseNotes.HitObjects.All(n => n.Appearance == normal && n.HitWindows.WindowFor(HitResult.Perfect) < 30) &&
    testCalculator.Calculate([custom]).StarRating > baseStars, "OD 11 tightens accuracy without changing approach");
Console.WriteLine("PASS native HP drain and star ratings for empty, slow, fast and chord patterns");
var stars = new List<double>();
Check(rules.GetDefaultKeyBindings().Count() == 9, "Four main keys, mode switch and four steering keys in settings");
using (var probe = new MappingProbe(rules.RulesetInfo))
{
    var saved = rules.GetDefaultKeyBindings().Take(5).Append(new KeyBinding(InputKey.A, (Button)InputKey.A))
        .Select(b => new RealmKeyBinding(b.Action, b.KeyCombination, "cy2osu", 0));
    var oldProfile = saved.Take(4).Append(new RealmKeyBinding(Button.ChangeMode, new KeyCombination(InputKey.Space), "cy2osu", 0));
    var upgraded = probe.LoadProfile(oldProfile).ToArray();
    var input = new InputState();
    input.Keyboard.Keys.SetPressed(Key.M, true);
    Check(upgraded.Count(b => b.KeyCombination.Keys.Contains(InputKey.M)) == 1 &&
        probe.MatchesSwitch(new KeyDownEvent(input, Key.M, false)), "Old Space binding should move to M without a double hit");
    var migrated = probe.LoadProfile(saved).ToDictionary(k => k.KeyCombination.Keys.Single(), k => (Button)k.Action);
    Check(migrated.Count == 76 && migrated[InputKey.Z] == Button.MoveLeft && migrated[InputKey.Right] == Button.MoveRightAlt,
        "Existing profiles should have steering without double triggers");
    var rebound = probe.LoadProfile(saved.Append(new RealmKeyBinding(Button.MoveLeft, new KeyCombination(InputKey.A), "cy2osu", 0)))
        .ToDictionary(k => k.KeyCombination.Keys.Single(), k => (Button)k.Action);
    Check(rebound[InputKey.A] == Button.MoveLeft && rebound[InputKey.Z] == (Button)InputKey.Z,
        "Remapping movement should free the old key for taps");
}
var bindings = Controls.WithHitKeys(rules.GetDefaultKeyBindings()).ToDictionary(k => k.KeyCombination.Keys.Single(), k => (Button)k.Action);
Check(bindings.Values.Distinct().Count() == bindings.Count, "Keys must be independent");
foreach (var key in Enum.GetValues<InputKey>().Distinct().Where(k => k is >= InputKey.Keypad0 and <= InputKey.NonUSBackSlash))
    Check(bindings.ContainsKey(key), $"Missing hit key {key}");
Check(bindings[InputKey.M] == Button.ChangeMode && !bindings.ContainsKey(InputKey.Escape)
    && !bindings.ContainsKey(InputKey.Tab), "Reserved controls");
Console.WriteLine($"PASS {bindings.Count - 5} Cy2catch hit keys and four rebindable steering keys");
using (var stage = new Stage(rules, new Beatmap<Pulse>(), []))
using (var frame = stage.CreatePlayfieldAdjustmentContainer())
    Check(frame.Width == 1 && frame.RelativeSizeAxes.HasFlag(Axes.X), "Full-width playfield");
// Two 300-unit sliders at 100 units per beat. Nearby taps prevent generated doubles.
using (var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("""
    osu file format v14

    [General]
    Mode: 0

    [Difficulty]
    SliderMultiplier:1
    SliderTickRate:1

    [TimingPoints]
    0,500,4,2,0,100,1,0

    [HitObjects]
    64,192,900,1,0
    100,192,1000,2,0,L|400:192,1,300
    64,192,2900,1,0
    100,192,3000,2,0,L|400:192,2,300
    """)))
using (var reader = new LineBufferedReader(stream))
{
    var raw = Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
    var working = new FlatWorkingBeatmap(raw);
    foreach (Mod[] enabled in new Mod[][] { [], [new Cy2ModDoubleLength()] })
    {
        var map = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, enabled);
        Check(map.HitObjects.Select(n => (n.StartTime, n.EndTime)).SequenceEqual(
            [(900d, 900d), (1000d, 2500d), (2900d, 2900d), (3000d, 6000d)]),
            "Slider ticks and repeats must preserve one continuous hold per slider");
    }
}
Console.WriteLine("PASS slider ticks and reverse arrows with and without DL");
foreach (var path in args.SelectMany(a => a.StartsWith("@") ? File.ReadLines(a[1..]) : new[] { a }))
{
    using var stream = File.OpenRead(path);
    using var reader = new LineBufferedReader(stream);
    var raw = Decoder.GetDecoder<Beatmap>(reader).Decode(reader);
    files++;
    var working = new FlatWorkingBeatmap(raw);
    var map = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, []);
    var notes = map.HitObjects;
    var beatTargets = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo,
        [new Cy2ModTargetPractice { Seed = { Value = 1729 } }]);
    Check(beatTargets.HitObjects.Count > 0 && beatTargets.HitObjects.All(note =>
        note.Duration == 0 && !note.Chain && note.Lane is >= .05f and <= .95f && note.HitRadiusMs > 0),
        "Practice chart must contain playable beat targets");
    var flipped = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo,
        [new Cy2ModMirror { Reflection = { Value = osu.Game.Rulesets.Osu.Mods.OsuModMirror.MirrorType.Both } },
            new Cy2ModFreezeFrame(), new Cy2ModSynesthesia()]);
    Check(flipped.HitObjects.Count == notes.Count && flipped.HitObjects.Zip(notes).All(p =>
        p.First.Lane == 1 - p.Second.Lane && p.First.Height == 1 - p.Second.Height &&
        p.First.StartTime == p.Second.StartTime && p.First.EndTime == p.Second.EndTime &&
        p.First.ChordSize == p.Second.ChordSize),
        "Mirror with Freeze Frame and Synesthesia must preserve timing and reflect chord inputs");
    var hardRock = rules.GetModsFor(ModType.DifficultyIncrease).Single(m => m.Acronym == "HR");
    var hard = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, [hardRock]);
    var eased = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, [easy]);
    var nativeDifficulty = map.Difficulty.Clone();
    nativeEasy.ApplyToDifficulty(nativeDifficulty);
    Check(eased.Difficulty.CircleSize == map.Difficulty.CircleSize &&
        eased.Difficulty.OverallDifficulty == nativeDifficulty.OverallDifficulty &&
        eased.Difficulty.DrainRate == nativeDifficulty.DrainRate &&
        eased.Difficulty.ApproachRate == nativeDifficulty.ApproachRate, "Easy difficulty and column count");
    Check(eased.HitObjects.Count == notes.Count && eased.HitObjects.Zip(notes).All(pair =>
        pair.First.Diameter == 164 && pair.First.Appearance.Approach > normal.Approach &&
        pair.First.HitRadiusMs >= pair.Second.HitRadiusMs && pair.First.StartTime == pair.Second.StartTime &&
        pair.First.EndTime == pair.Second.EndTime), "Easy note size, timing and hold duration");
    var hpMap = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, [hpOnly]);
    Check(hpMap.Difficulty.DrainRate == 3 && hpMap.HitObjects.All(n =>
        n.Appearance == normal && n.HitRadiusMs == notes[0].HitRadiusMs), "HP alone must preserve timing and appearance");
    foreach (var adjust in new[] { da, relaxed })
    {
        var adjusted = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, [adjust]);
        var nativeWindows = new osu.Game.Rulesets.Osu.Scoring.OsuHitWindows();
        nativeWindows.SetDifficulty(adjust.OverallDifficulty.Value.Value);
        Check(adjusted.Difficulty.DrainRate == adjust.DrainRate.Value &&
            adjusted.Difficulty.OverallDifficulty == adjust.OverallDifficulty.Value &&
            adjusted.Difficulty.ApproachRate == adjust.ApproachRate.Value &&
            adjusted.Difficulty.CircleSize == map.Difficulty.CircleSize, "Applied DA settings");
        Check(adjusted.HitObjects.Count == notes.Count && adjusted.HitObjects.All(n =>
            n.Appearance.Approach == (adjust == da ? 450 : 1200) &&
            n.HitWindows.WindowFor(HitResult.Perfect) == nativeWindows.WindowFor(HitResult.Great) &&
            n.HitWindows.WindowFor(HitResult.Good) == nativeWindows.WindowFor(HitResult.Ok) &&
            n.HitRadiusMs == nativeWindows.WindowFor(HitResult.Meh)), "DA windows and appearance");
    }
    var calculator = rules.CreateDifficultyCalculator(working);
    var rating = calculator.Calculate();
    stars.Add(rating.StarRating);
    Check(rating.MaxCombo == notes.Count && rating.StarRating > 0 && double.IsFinite(rating.StarRating), "Stars and combo");
    Check(calculator.Calculate([half]).StarRating < rating.StarRating &&
        calculator.Calculate([easy]).StarRating < rating.StarRating &&
        calculator.Calculate([twice]).StarRating > rating.StarRating &&
        calculator.Calculate([hardRock]).StarRating > rating.StarRating &&
        calculator.Calculate([da]).StarRating > calculator.Calculate([relaxed]).StarRating, "Modded star ratings");
    foreach (var rate in new ModRateAdjust[] { half, twice })
    {
        var practice = (Beatmap<Pulse>)working.GetPlayableBeatmap(rules.RulesetInfo, [noFail, rate]);
        Check(practice.HitObjects.Count == notes.Count &&
              practice.HitObjects.Zip(notes).All(pair => pair.First.StartTime == pair.Second.StartTime &&
                  pair.First.EndTime == pair.Second.EndTime && pair.First.Lane == pair.Second.Lane),
            $"NF + {rate.Acronym} should use the playback clock without retiming notes");
    }
    Check(hard.HitObjects.Count == notes.Count && hard.HitObjects.Zip(notes).All(pair =>
        pair.First.Diameter == 84 && pair.Second.Diameter == 136 &&
        pair.First.Appearance.Approach == 550 && pair.Second.Appearance.Approach == 1000 &&
        pair.First.Lane == pair.Second.Lane && pair.First.StartTime == pair.Second.StartTime),
        "Hard Rock should change size and approach without moving notes");
    Check(notes.Count > 0 && notes.All(n => n.Lane is >= 0 and <= 1 && n.Height is >= 0 and <= 1
        && n.Duration >= 0), "Invalid converted note");
    Check(notes.GroupBy(n => n.StartTime).All(g => g.Count() <= 4), "Chord overflow");
    var pathSweep = new Sweep(map.ControlPointInfo);
    var counts = map.GetStatistics().Select(s => int.Parse(s.Content)).ToArray();
    int longCount = notes.Count(n => pathSweep.HoldRail(n.StartTime, n.EndTime).Full);
    int tapCount = notes.Count(n => n.Duration == 0);
    Check(counts.SequenceEqual([tapCount, notes.Count - tapCount - longCount, longCount]),
        "Song select counts should match playable notes");
    foreach (var variant in new[] { map, hard, eased })
    {
        referenceWindows.SetDifficulty(variant.Difficulty.OverallDifficulty);
        Check(variant.HitObjects.All(n => n.HitWindows.WindowFor(HitResult.Perfect) == referenceWindows.WindowFor(HitResult.Great) &&
            n.HitWindows.WindowFor(HitResult.Good) == referenceWindows.WindowFor(HitResult.Ok) &&
            n.HitRadiusMs == referenceWindows.WindowFor(HitResult.Meh)), "Native OD windows on every converted note");
    }
    checkSpacing(notes, pathSweep);
    checkSpacing(eased.HitObjects, pathSweep);
    foreach (var n in notes.Where(n => n.Duration > 0))
    {
        var rail = pathSweep.HoldRail(n.StartTime, n.EndTime);
        Check(rail.Length > 0 && rail.Length <= .84001f, "Invalid hold extent");
    }
    var replay = new Performance(map).Generate();
    Check(replay.Frames.Count > 0 && ((ActionFrame)replay.Frames.Last()).Keys.Count == 0, "Auto release");
    total += notes.Count;
    holds += notes.Count(n => n.Duration > 0);
    chains += notes.Count(n => n.Chain);
    dropped += raw.HitObjects.GroupBy(n => n.StartTime).Sum(g => Math.Max(0, g.Count() - 4));
    using var stage = new Stage(rules, map, []);
    referenceWindows.SetDifficulty(map.Difficulty.OverallDifficulty);
    Check(stage.FirstAvailableHitWindows.WindowFor(HitResult.Perfect) == referenceWindows.WindowFor(HitResult.Great) &&
          stage.FirstAvailableHitWindows.WindowFor(HitResult.Meh) == referenceWindows.WindowFor(HitResult.Meh), "HUD timing range");
    Check(stage.Playfield is Field, "Playfield creation");
}
if (stars.Count > 0) Console.WriteLine($"PASS star ratings {stars.Min():F2} to {stars.Max():F2} and DA gameplay settings");
Console.WriteLine($"PASS {files} files, {total} notes, {holds} holds, {chains} links, {dropped} removed");
using var host = new osu.Framework.Platform.HeadlessGameHost("Cy2Tests");
using var game = new Smoke { Clock = new TestClock() };
host.Run(game);

// Advance a fixed 5 ms per frame so loading assets can't skip a short animation.
class TestClock() : FramedClock(new ManualClock { IsRunning = true, Rate = 1 })
{
    public override void ProcessFrame()
    {
        ((ManualClock)Source).CurrentTime += 5;
        base.ProcessFrame();
    }
}

partial class MappingProbe(osu.Game.Rulesets.RulesetInfo info)
    : Controls.GameplayBindings(info, 0, SimultaneousBindingMode.Unique)
{
    public IEnumerable<IKeyBinding> LoadProfile(IEnumerable<RealmKeyBinding> saved)
    {
        ReloadMappings(saved.AsQueryable());
        return KeyBindings;
    }
}

partial class TestField(Sweep path = null) : Field(path ?? new Sweep(new()))
{
    public Box Line => InternalChildren.OfType<Box>().Single();
    public Circle Plate => InternalChildren.OfType<Circle>().Single();
    public SweepBoundary[] Limits => InternalChildren.OfType<SweepBoundary>().ToArray();
    public void CheckJudgement(TestTarget target, HitResult expected)
    {
        var effect = this.ChildrenOfType<DrawableJudgement>().Single(j => j.JudgedHitObject == target.HitObject);
        var piece = effect.ChildrenOfType<ArgonJudgementPiece>().Single();
        var text = piece.ChildrenOfType<osu.Game.Graphics.Sprites.OsuSpriteText>().Single();
        if (!target.Timing.Font.Equals(text.Font) || target.Timing.Spacing != text.Spacing ||
            !target.Timing.Blending.Equals(text.Blending) || target.Timing.Shadow != text.Shadow)
            throw new Exception("Timing labels must match native Argon judgement typography and blending");
        if (effect.Result.Type != expected || !effect.IsAlive || piece.Alpha <= 0 ||
            text.Text.ToString() != expected.ToString().ToUpperInvariant() || text.Alpha <= 0 ||
            (effect.Position - target.Position).Length > .01f || !float.IsFinite(effect.Scale.X) ||
            effect.Scale.X <= 0 || effect.ProxiedAboveHitObjectsContent.Parent == null)
            throw new Exception($"Expected visible {expected} at {target.Position}, got {effect.Result.Type} at {effect.Position}");
    }
}

partial class TestTarget(Pulse pulse) : Target(pulse)
{
    public CircularProgress Ring => InternalChildren.OfType<CircularProgress>().Single();
    public Circle Rim => this.ChildrenOfType<Circle>().First();
    public Circle Core => Head.Children.OfType<Circle>().ElementAt(1);
    public Circle Inner => Head.Children.OfType<Circle>().ElementAt(2);
    public void CheckCentre(Colour4 outer)
    {
        var hsv = outer.ToHSV();
        var expected = Colour4.FromHSV(hsv.X, hsv.Y * .5f, Math.Min(1f, hsv.Z * 1.5f), 1);
        if (Inner.Anchor != Anchor.Centre || Inner.Origin != Anchor.Centre || Inner.Width <= 0 || Inner.Width >= Core.Width ||
            Inner.Alpha != 1 || Core.Alpha != 1 || Rim.Alpha != 1 || !Core.Colour.Equals((ColourInfo)outer) ||
            !Inner.Colour.Equals((ColourInfo)expected))
            throw new Exception($"Expected an opaque {outer} head with a smaller {expected} centre");
    }
    public float Diameter => DrawWidth * Head.Scale.X;
    public Container Head => InternalChildren.OfType<Container>().Single(c => c.GetType() == typeof(Container));
    public osu.Game.Graphics.Sprites.OsuSpriteText Timing => InternalChildren.OfType<osu.Game.Graphics.Sprites.OsuSpriteText>().Single();
    public string Feedback => Timing.Text.ToString();
    public double? Progress => Head.Children.OfType<CircularProgress>().SingleOrDefault()?.Progress;
    public double Approach => InitialLifetimeOffset;
    public HoldBar Bar => InternalChildren.OfType<HoldBar>().Single();
}

partial class TestBindings() : KeyBindingContainer<Button>(SimultaneousBindingMode.Unique)
{
    public override IEnumerable<IKeyBinding> DefaultKeyBindings => Controls.WithHitKeys(new Cy2Ruleset().GetDefaultKeyBindings());
}

partial class Smoke : osu.Framework.Game
{
    [osu.Framework.Allocation.Cached(typeof(IRulesetStore))] private readonly IRulesetStore store = new TestRulesetStore();
    [osu.Framework.Allocation.Cached] private readonly osu.Game.Graphics.OsuColour colours = new();
    [osu.Framework.Allocation.Cached(typeof(osu.Game.Configuration.IGameplaySettings))] private readonly osu.Game.Configuration.IGameplaySettings settings = new Settings();
    [osu.Framework.Allocation.Cached(typeof(osu.Game.Skinning.ISkinSource))] private readonly osu.Game.Skinning.ISkinSource skin = new osu.Game.Skinning.SkinProvidingContainer(new osu.Game.Skinning.ArgonSkin(null));
    private TestField field;

    private void checkResultIcon()
    {
        var badge = new DifficultyIcon(new BeatmapInfo(), new Cy2Ruleset().RulesetInfo, []);
        Add(badge);
        Scheduler.AddDelayed(() =>
        {
            if (!Cy2ResultsIcon.ReplaceFallback(badge) || Cy2ResultsIcon.ReplaceFallback(badge))
                throw new Exception("The results badge should replace the question mark exactly once");
        }, 100);
        Scheduler.AddDelayed(() =>
        {
            var slot = badge.ChildrenOfType<ConstrainedIconContainer>().Single();
            if (slot.Icon is not Cy2Icon icon || !icon.IsLoaded || icon.DrawWidth * icon.Scale.X <= 0 ||
                icon.ChildrenOfType<Circle>().Single().Parent.Scale.X != 1 ||
                icon.ChildrenOfType<CircularProgress>().Count(arc => arc.RoundedCaps) != 2)
                throw new Exception("Missing Cy2Osu! result icon");
            Console.WriteLine("PASS native difficulty badge with the Cy2Osu! icon");
        }, 200);
    }

    private void checkApproach()
    {
        var playfield = new TestField();
        Add(playfield);
        double start = Time.Current + 900;
        TestTarget add(float lane, int duration)
        {
            var pulse = new Pulse { StartTime = start, Lane = lane, Duration = duration,
                Height = playfield.Path.At(start) };
            pulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            var target = new TestTarget(pulse);
            playfield.Add(target);
            return target;
        }
        var fastPulse = new Pulse
        {
            StartTime = start, Lane = .83f, Duration = 300, Height = playfield.Path.At(start),
            Appearance = NoteAppearance.Normal.WithApproachRate(11)
        };
        fastPulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { OverallDifficulty = 0 });
        var fastHold = new TestTarget(fastPulse);
        playfield.Add(fastHold);
        var tap = add(.25f, 0);
        var earlyTap = add(.12f, 0);
        var shortHold = add(.5f, 300);
        var tinyHold = add(.65f, 40);
        var crowded = add(.75f, 0);
        NoteLayout.Arrange([tinyHold.HitObject, crowded.HitObject], playfield.Path);
        float spawn = 0;
        Scheduler.AddDelayed(() =>
        {
            spawn = tap.Ring.Width;
            if (tap.Head.Alpha <= 0 || tap.Ring.Alpha != 0 || shortHold.Ring.Alpha != 0)
                throw new Exception("Heads should appear before approach rings");
        }, 60);
        float expectedLength = playfield.Path.HoldRail(start, start + 300).Length * playfield.DrawHeight + 32;
        foreach (int delay in new[] { 100, 230, 380, 410, 500, 590, 660 })
            Scheduler.AddDelayed(() =>
            {
                float expected = Math.Clamp((delay + 100) / 720f, 0, 1);
                expected = expected * expected * (3 - 2 * expected);
                var rail = shortHold.Bar.Children.OfType<Box>().Single(b => b.Height > 0);
                float drawn = rail.DrawColourInfo.Colour.TopLeft.Linear.A;
                if (Math.Abs(drawn - .75f * expected) > .025f)
                    throw new Exception($"Short rail draw alpha at {delay} ms: {drawn} vs {.75f * expected}");
                shortHold.CheckCentre(shortHold.Bar.HeadColour);
                if (shortHold.Bar.Full || Math.Abs(shortHold.Bar.Alpha - expected) > .03f ||
                    Math.Abs(shortHold.Head.Alpha - tap.Head.Alpha) > .001f ||
                    shortHold.Alpha != 1 || shortHold.Bar.BorderThickness != 0 ||
                    shortHold.Bar.Scale.X != 1 || shortHold.Bar.Scale.Y != 1 ||
                    shortHold.Bar.Height != expectedLength || shortHold.Bar.FilledHeight != 0 ||
                    shortHold.Bar.Y != 0 || shortHold.Bar.CornerRadius != Math.Min(24, shortHold.Bar.Height / 2))
                    throw new Exception($"Stationary short bar at {delay} ms: {shortHold.Bar.Height} / {expectedLength}");
                if (tap.Ring.Width <= tap.Diameter || tap.Ring.Width >= 2 * tap.Diameter ||
                    tap.Ring.Width != crowded.Ring.Width || tap.Ring.Width != shortHold.Ring.Width)
                    throw new Exception("Ring proportions must match across taps, holds and crowded lanes");
            }, delay);

        foreach (var target in new[] { tap, shortHold, fastHold })
        {
            double fadeEnd = target.Approach * .1;
            Scheduler.AddDelayed(() =>
            {
                if (target.Ring.Alpha != 0 || target.Head.Alpha <= 0)
                    throw new Exception("The ring must wait for 20% of the approach");
            }, 905 - target.Approach * .8);
            Scheduler.AddDelayed(() =>
            {
                if (Math.Abs(target.Ring.Alpha - .375f) > .01f)
                    throw new Exception("Ring fade midpoint must scale with AR");
            }, 905 - target.Approach * .45);
            Scheduler.AddDelayed(() =>
            {
                if (Math.Abs(target.Head.Alpha - .5f) > .04f || target.Ring.Alpha >= .375f)
                    throw new Exception($"Halfway circle fade: {target.Head.Alpha}, {target.Ring.Alpha}");
            }, 905 - Math.Round((target.Approach + fadeEnd) / 10) * 5);
            Scheduler.AddDelayed(() =>
            {
                if (target.Head.Alpha < .999f || target.Ring.Alpha < .749f)
                    throw new Exception("Head and ring should finish fading at 90%");
            }, 905 - fadeEnd);
        }
        float early = 0, before = 0, head = 0, tight = 0, midpoint = 0;
        Scheduler.AddDelayed(() =>
        {
            early = tap.Ring.Width;
            if (fastHold.Bar.Height != expectedLength || fastHold.Bar.Alpha is <= 0 or >= 1)
                throw new Exception("Fast approaches should fade in the entire bar");
        }, 650);
        Scheduler.AddDelayed(() =>
        {
            if (fastHold.Bar.Height != expectedLength || fastHold.Progress != 0 ||
                fastHold.Ring.Width <= fastHold.Diameter)
                throw new Exception("AR 11 short bar must stay still into the OD 0 early hit window");
        }, 710);
        Scheduler.AddDelayed(() =>
        {
            before = tap.Ring.Width;
            tight = crowded.Ring.Width;
            head = tap.Diameter;
            if (Math.Abs(before - 2f * head) > .001f ||
                Math.Abs(tap.Ring.InnerRadius * before - 4.4f) > .001f || tap.Ring.Alpha is <= 0 or >= .75f)
                throw new Exception("Wrong ring size, thickness or opacity at -180 ms");
        }, 725);
        Scheduler.AddDelayed(() =>
        {
            midpoint = tap.Ring.Width;
        }, 805);
        Scheduler.AddDelayed(() =>
        {
            float width = earlyTap.Ring.Width;
            earlyTap.Press(Button.One);
            if (earlyTap.Result.Type != HitResult.Good || earlyTap.Ring.Width != width)
                throw new Exception("An early tap must continue the approach animation without resetting its diameter");
        }, 825);
        Scheduler.AddDelayed(() =>
        {
            if (tap.Ring.Alpha <= 0 || tap.Judged || tap.Diameter <= head || spawn >= early || early >= before ||
                before <= tap.Ring.Width || tap.Ring.Width < tap.Diameter || tap.Ring.Width >= midpoint ||
                tap.Diameter >= tap.Width || shortHold.Diameter >= shortHold.Width || crowded.Ring.Width >= tight || tight != before || crowded.Ring.Width != tap.Ring.Width)
                throw new Exception("Only the outer ring should contract rapidly before the beat, including on crowded notes");
        }, 845);
        Scheduler.AddDelayed(() =>
        {
            foreach (var target in new[] { tap, shortHold, crowded })
                if (target.Ring.Alpha <= 0 || target.Ring.Width <= target.Diameter)
                    throw new Exception($"Ring closed too soon: {target.Ring.Width} vs {target.Diameter}, alpha {target.Ring.Alpha}");
        }, 875);
        Scheduler.AddDelayed(() =>
        {
            foreach (var target in new[] { tap, shortHold, crowded })
                if (target.Ring.Alpha <= 0 || target.Ring.Width != target.Diameter)
                    throw new Exception("Ring should meet the rim at -20 ms");
            float expected = tap.Diameter + (before - tap.Diameter) * .75f;
            if (Math.Abs(midpoint - expected) > .01f)
                throw new Exception($"Expected 25% contraction at -100 ms: {midpoint} vs {expected}");
            Console.WriteLine("PASS approach contraction from -180 ms to -20 ms");
        }, 885);
        Scheduler.AddDelayed(() =>
        {
            if (tap.Diameter != tap.Width || shortHold.Diameter >= shortHold.Width)
                throw new Exception("Only tap heads should reach full size at -50 ms");
        }, 855);
        Scheduler.AddDelayed(() =>
        {
            if (fastHold.Ring.Alpha <= 0 || fastHold.Ring.Width <= fastHold.Diameter || tap.Ring.Alpha != 0)
                throw new Exception("At -10 ms only the AR 11 ring should still be closing");
        }, 895);
        Scheduler.AddDelayed(() =>
        {
            if (fastHold.Ring.Alpha != 0 || tap.Ring.Alpha != 0 || shortHold.Ring.Alpha != 0 || tap.Diameter != tap.Width || tap.Ring.Width != tap.Width)
                throw new Exception("Approach ring should hide after -20 ms with a full-sized head");
            var inner = tinyHold.Inner;
            if (inner.Width <= 0 || inner.Width * tinyHold.Diameter / 2 >= tinyHold.Bar.Height)
                throw new Exception("The brighter centre must leave the tail of a very short hold visible");
            Console.WriteLine("PASS stationary short hold fade-in, uniform approach rings and closure on the rim");
        }, 940);
    }

    private void checkHalfLength()
    {
        var path = new Sweep(new(), false, SweepLength.Half);
        var field = new TestField(path);
        Add(field);
        double start = Time.Current + 2200;
        var note = new Pulse { StartTime = start, Duration = 0, Lane = .5f, Height = path.At(start) };
        note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
        NoteLayout.Arrange([note], path);
        var target = new TestTarget(note);
        field.Add(target);
        Scheduler.AddDelayed(() =>
        {
            if (!target.IsAlive || Math.Abs(target.Head.Alpha - .5f) > .01f || target.Ring.Alpha <= 0)
                throw new Exception("Half Length must show the full two-second approach");
        }, 1105);
        Scheduler.AddDelayed(() =>
        {
            if (target.Ring.Alpha <= 0 || target.Ring.Width != target.Diameter)
                throw new Exception("Half Length ring should close 40 ms before the beat");
        }, 2165);
        Scheduler.AddDelayed(() => target.Press(Button.One), 2200);
        Scheduler.AddDelayed(() =>
        {
            if (!target.IsHit || target.Head.Alpha is <= 0 or >= 1 || target.Ring.Alpha <= 0)
                throw new Exception("Half Length should still be fading 100 ms after a hit");
        }, 2300);
        Scheduler.AddDelayed(() =>
        {
            if (target.Head.Alpha != 0 || target.Ring.Alpha != 0)
                throw new Exception("Half Length tap exit should finish after 180 ms");
            Console.WriteLine("PASS Half Length preview, ring closure and hit animation");
        }, 2390);
    }

    private void checkSweepAnimations()
    {
        var field = new TestField(new Sweep(new(), doubleLength: true));
        Add(field);
        double start = Time.Current + 900;
        TestTarget add(float lane, double duration = 0, double extension = 0)
        {
            var pulse = new Pulse { StartTime = start + extension, Duration = duration, Lane = lane,
                Height = field.Path.At(start + extension), PreviewExtension = extension };
            pulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            var target = new TestTarget(pulse);
            field.Add(target);
            return target;
        }
        var tap = add(.15f);
        var hold = add(.45f, 1500);
        var missed = add(.65f);
        var grouped = add(.85f, extension: 300);
        Scheduler.AddDelayed(() =>
        {
            if (tap.Head.Alpha != 0 || hold.Bar.Alpha != 0 || grouped.Head.Alpha != 0)
                throw new Exception("DL notes appeared before the preview distance");
        }, 390);
        Scheduler.AddDelayed(() =>
        {
            if (Math.Abs(tap.Head.Alpha - .5f) > .01f || tap.Head.Alpha != grouped.Head.Alpha ||
                hold.Bar.Alpha != 1 || tap.Ring.Alpha <= 0)
                throw new Exception("DL entrance, Freeze Frame grouping or long bar fade");
        }, 630);
        Scheduler.AddDelayed(() =>
        {
            if (tap.Ring.Width != tap.Diameter || tap.Ring.Alpha <= 0 || !tap.Accepts(start - 140))
                throw new Exception("DL should close at -10 ms and keep the OD 5 hit window");
        }, 895);
        Scheduler.AddDelayed(() => { tap.Press(Button.One); hold.Press(Button.Two); }, 900);
        Scheduler.AddDelayed(() =>
        {
            if (tap.Head.Alpha != 0 || tap.Ring.Alpha != 0 || hold.Judged)
                throw new Exception("DL tap exit or hold timing");
        }, 955);
        Scheduler.AddDelayed(() =>
        {
            if (missed.IsAlive && missed.Alpha > .001f)
                throw new Exception("DL missed tap should finish fading 50 ms after the deadline");
        }, 1115);
        Scheduler.AddDelayed(() =>
        {
            if (!hold.IsHit || hold.Progress != 1 || Math.Abs(hold.Bar.Scale.X * hold.Bar.Width - 2) > .01f)
                throw new Exception("DL hold must finish on time and squeeze over 80 ms");
            Console.WriteLine("PASS sweep-driven DL entrances, Freeze Frame, tap exits, misses and long holds");
        }, 2490);
    }

    private void checkColumnMotion()
    {
        var playfield = new TestField();
        Add(playfield);
        double start = Time.Current + 900;
        var note = new Pulse { StartTime = start, Duration = 1800, Lane = .5f, Height = playfield.Path.At(start) };
        note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { OverallDifficulty = 5 });
        var target = new TestTarget(note);
        playfield.Add(target);
        Scheduler.AddDelayed(() => target.Press(Button.One), 770);
        Scheduler.AddDelayed(() => target.Release(Button.One), 1150);
        float previous = 0;
        // Sample every frame through an early press and release, including the hand-off to the exit transform.
        for (int delay = 100; delay <= 1330; delay += 5)
        {
            int frame = delay;
            Scheduler.AddDelayed(() =>
            {
                float width = target.Bar.Scale.X * target.Bar.Width;
                if (frame > 100 && (Math.Abs(width - previous) > 3.6f ||
                    (frame <= 1145 && width < previous - .01f) || (frame >= 1155 && width > previous + .01f)))
                    throw new Exception($"Long column width jumped at {frame} ms from {previous} to {width}");
                if (frame == 1330 && Math.Abs(width - 2) > .01f)
                    throw new Exception($"Early release should squeeze to a thin line, got {width}");
                previous = width;
            }, delay);
        }
        Scheduler.AddDelayed(() => Console.WriteLine("PASS long column width through early press and release"), 1340);
    }

    private void checkMissFade(double start)
    {
        var misses = new TestField();
        Add(misses);
        var notes = new List<TestTarget>();
        foreach (var (duration, catchNote) in new[] { (0, false), (400, false), (2600, false), (0, true) })
        {
            var note = new Pulse { StartTime = start, Duration = duration, Chain = catchNote,
                Lane = .2f + notes.Count * .2f, Height = misses.Path.At(start) };
            note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            notes.Add(new TestTarget(note));
            misses.Add(notes.Last());
        }
        double deadline = start - Time.Current + PulseWindows.DefaultRadius;
        var tap = notes[0];
        foreach (int left in new[] { 250, 200, 125, 50 })
            Scheduler.AddDelayed(() =>
            {
                float drawn = tap.Core.DrawColourInfo.Colour.TopLeft.Linear.A;
                if (tap.Judged || Math.Abs(drawn - Math.Min(1, (left + 100) / 300f)) > .025f ||
                    (left == 50 && !tap.Accepts(Time.Current)))
                    throw new Exception($"Tap fade with {left} ms remaining: {drawn}");
            }, deadline - left);
        float previousOpacity = 1;
        foreach (int delay in new[] { 35, 110, 200 })
            Scheduler.AddDelayed(() =>
            {
                var target = notes[1];
                var bar = target.Bar;
                float opacity = bar.Alpha * target.Alpha;
                if (bar.Full || bar.Height != misses.Path.HoldRail(start, start + 400).Length * misses.DrawHeight + 32 ||
                    bar.Y != 0 || bar.Scale != osuTK.Vector2.One || opacity <= 0 || opacity >= previousOpacity)
                    throw new Exception("A missed short bar should fade in place without changing length or width");
                float tapOpacity = tap.IsAlive ? tap.Core.DrawColourInfo.Colour.TopLeft.Linear.A : 0;
                if (Math.Abs(tapOpacity - Math.Max(0, (100 - delay) / 300f)) > .04f)
                    throw new Exception($"Tap opacity {delay} ms after miss: {tapOpacity}");
                foreach (var note in notes.Skip(1))
                {
                    float drawn = note.Core.DrawColourInfo.Colour.TopLeft.Linear.A;
                    if (!note.IsAlive || Math.Abs(drawn - opacity) > .001f ||
                        Math.Abs(note.Rim.DrawColourInfo.Colour.TopLeft.Linear.A - opacity) > .001f ||
                        Math.Abs(note.Inner.DrawColourInfo.Colour.TopLeft.Linear.A - opacity) > .001f ||
                        note.Ring.Scale != osuTK.Vector2.One || note.Ring.Alpha != 0)
                        throw new Exception($"Miss fade mismatch at {delay} ms for {note.HitObject.Chain}, {note.HitObject.Duration}: {drawn} vs {opacity}");
                }
                previousOpacity = opacity;
            }, deadline + delay);
        Scheduler.AddDelayed(() =>
        {
            if (notes.Any(t => t.Result.Type != (t.HitObject.Chain ? HitResult.Meh : HitResult.Miss)))
                throw new Exception("Miss effects must preserve the uncaught link grade");
        }, deadline + 110);
        Scheduler.AddDelayed(() =>
        {
            if (notes.Any(t => t.IsAlive && t.Alpha > 0)) throw new Exception("Miss fade did not finish");
            Console.WriteLine("PASS 300 ms tap fade spanning timeout and matching catch and hold miss fades");
        }, deadline + 300);
    }

    private void checkHoldTiming()
    {
        var holds = new TestField();
        Add(holds);
        foreach (int duration in new[] { 500, 2400 })
        foreach (int od in new[] { 5, 10 })
        foreach (int sign in new[] { -1, 1 })
        {
            var windows = new PulseWindows(od);
            int good = (int)windows.WindowFor(HitResult.Good);
            int meh = (int)windows.WindowFor(HitResult.Meh);
            foreach (int distance in new[] { good, good + 1, meh, meh + 1 })
            {
                // Place fractional-frame note times around a single, fixed input frame.
                double start = Time.Current + 500 - sign * distance;
                var note = new Pulse { StartTime = start, Duration = duration, Lane = .5f, Height = holds.Path.At(start) };
                note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { OverallDifficulty = od });
                var target = new TestTarget(note);
                holds.Add(target);
                Scheduler.AddDelayed(() =>
                {
                    if (target.Accepts(Time.Current) != (distance <= meh))
                        throw new Exception($"Unexpected hold acceptance at OD {od}, {sign * distance} ms");
                    if (target.Accepts(Time.Current)) target.Press(Button.One);
                    string expected = distance > good && distance <= meh ? sign < 0 ? "EARLY" : "LATE" : "";
                    if (target.Feedback != expected)
                        throw new Exception($"Hold at OD {od}, {sign * distance} ms showed '{target.Feedback}', expected '{expected}'");
                }, 500);
            }
        }
        Scheduler.AddDelayed(() => Console.WriteLine("PASS short and long hold timing at both edges of Meh, OD 5 and 10"), 510);
    }

    private void checkPartialHolds(double start)
    {
        var holds = new TestField();
        Add(holds);
        void schedule(float lane, int duration, int offset, double fraction, HitResult grade)
        {
            var note = new Pulse { StartTime = start, Duration = duration, Lane = lane, Height = holds.Path.At(start) };
            note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            var target = new TestTarget(note);
            holds.Add(target);
            double delay = start - Time.Current;
            Scheduler.AddDelayed(() =>
            {
                target.Press(Button.One);
                if (target.Feedback != "")
                    throw new Exception("Accurate hold presses should have no timing text, even on partial holds");
            }, delay + offset);
            Scheduler.AddDelayed(() => target.Release(Button.One), delay + duration * fraction);
            Scheduler.AddDelayed(() =>
            {
                holds.CheckJudgement(target, grade);
                if (target.Bar.Full != (duration == 2400) ||
                    target.Progress is not (> 0 and < 1))
                    throw new Exception("Partial hold should keep its actual progress when released");
                Console.WriteLine($"PASS {duration} ms hold at {fraction:P0}, {grade}");
            }, delay + duration * fraction + 80);
        }
        schedule(.2f, 500, -20, .65, HitResult.Meh);
        schedule(.4f, 500, 15, .96, HitResult.Good);
        schedule(.6f, 2400, 15, .65, HitResult.Meh);
        schedule(.8f, 2400, -20, .96, HitResult.Good);
    }

    private void checkPlate()
    {
        var input = new ManualInputManager();
        var playfield = new TestField();
        Add(input);
        input.Add(new TestBindings { Child = playfield });
        TestTarget note(float lane, int delay, bool chain)
        {
            double time = Time.Current + delay;
            var pulse = new Pulse { StartTime = time, EndTime = time, Lane = lane, Height = playfield.Path.At(time), Chain = chain };
            pulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { OverallDifficulty = 5 });
            var target = new TestTarget(pulse);
            playfield.Add(target);
            return target;
        }
        var tap = note(.4f, 170, false);
        var leftLink = note(.29f, 250, true);
        var outside = note(.5f, 270, true);
        var mouseLink = note(.85f, 780, true);
        var cy2Link = note(.4f, 1300, true);
        var secondCatchLink = note(.6f, 2000, true);
        void mouse(float lane) => input.MoveMouseTo(playfield.ToScreenSpace(new osuTK.Vector2(playfield.DrawWidth * lane, 100)));
        void checkLane(float expected)
        {
            var plate = playfield.Plate;
            if (plate.Alpha != 1 || plate.Y != playfield.Line.Y || plate.Width < 8 * plate.Height ||
                Math.Abs(plate.X / playfield.DrawWidth - expected) > .02f)
                throw new Exception($"Expected Cy2catch plate at {expected}, got {plate.Position} size {plate.Size} in {playfield.DrawSize}");
        }
        Scheduler.AddDelayed(() =>
        {
            if (playfield.CatchChains || playfield.Plate.Alpha != 0 || playfield.Line.DrawWidth != playfield.DrawWidth)
                throw new Exception("Cy2 should start with a full line and no strip");
            mouse(.5f);
            input.Key(Key.M);
        }, 30);
        Scheduler.AddDelayed(() => { checkLane(.5f); input.PressKey(Key.Z); }, 80);
        Scheduler.AddDelayed(() => input.PressKey(Key.Left), 120);
        Scheduler.AddDelayed(() => input.ReleaseKey(Key.Z), 160);
        Scheduler.AddDelayed(() => { checkLane(.29f); input.PressKey(Key.X); }, 220);
        Scheduler.AddDelayed(() =>
        {
            checkLane(.29f);
            if (leftLink.Result.Type != HitResult.Perfect || tap.IsHit) throw new Exception("Steering should catch a link and leave the tap alone");
            input.ReleaseKey(Key.Left);
            input.ReleaseKey(Key.X);
        }, 300);
        Scheduler.AddDelayed(() =>
        {
            checkLane(.29f);
            if (outside.Result.Type != HitResult.Meh || outside.Feedback != "" || outside.Alpha is <= 0 or >= 1)
                throw new Exception("An uncaught link should fade with Meh and no timing label");
            playfield.CheckJudgement(outside, HitResult.Meh);
            input.PressKey(Key.Right);
        }, 440);
        Scheduler.AddDelayed(() => { checkLane(.5f); input.ReleaseKey(Key.Right); input.PressKey(Key.X); }, 580);
        Scheduler.AddDelayed(() => { checkLane(.65f); input.ReleaseKey(Key.X); }, 680);
        Scheduler.AddDelayed(() => { checkLane(.65f); mouse(.85f); }, 720);
        Scheduler.AddDelayed(() =>
        {
            checkLane(.85f);
            if (mouseLink.Result.Type != HitResult.Perfect || tap.Result.Type != HitResult.Miss)
                throw new Exception("Mouse takeover or tap isolation failed");
            input.PressKey(Key.Right);
        }, 810);
        Scheduler.AddDelayed(() =>
        {
            input.ReleaseKey(Key.Right);
            if (Math.Abs(playfield.Plate.X + playfield.Plate.Width / 2 - playfield.DrawWidth) > .01f)
                throw new Exception("Plate should stop at the right edge");
            input.Key(Key.M);
            Console.WriteLine("PASS Cy2catch strip, keyboard and mouse catches, simultaneous keys, release, tap isolation and edge clamp");
        }, 1050);
        Scheduler.AddDelayed(() =>
        {
            if (playfield.CatchChains || playfield.Plate.Alpha != 0 || cy2Link.Result.Type != HitResult.Meh)
                throw new Exception("An unplayed Cy2 link should earn Meh");
            input.Key(Key.M);
        }, 1550);
        Scheduler.AddDelayed(() =>
        {
            if (!playfield.CatchChains || playfield.Line.DrawWidth != playfield.DrawWidth || secondCatchLink.Result.Type != HitResult.Meh)
                throw new Exception("An unplayed Cy2catch link should earn Meh");
            Console.WriteLine("PASS unplayed chain links earn Meh in Cy2 and Cy2catch");
        }, 2200);
    }

    protected override void LoadComplete()
    {
        base.LoadComplete();
        Resources.AddStore(new osu.Framework.IO.Stores.DllResourceStore(System.Reflection.Assembly.Load("osu.Game.Resources")));
        Fonts.AddStore(new osu.Game.Graphics.OsuIcon.OsuIconStore(Textures));
        checkResultIcon();
        checkGameplayMods();
        checkApproach();
        checkColumnMotion();
        checkSweepAnimations();
        checkHalfLength();
        checkPlate();
        checkTouch();
        checkLocalReplay();
        checkTimingDistribution();
        var standardIcon = new OsuRuleset().CreateIcon();
        Add(new osu.Game.Graphics.Containers.ConstrainedIconContainer
        {
            Size = new osuTK.Vector2(28, 22), Icon = standardIcon
        });
        var icon = new Cy2Ruleset().CreateIcon();
        Scheduler.AddDelayed(() =>
        {
            foreach (var glyph in new[] { ModIcons.DoubleLength, ModIcons.HalfLength, ModIcons.LocalReplay })
            {
                var texture = Fonts.Get(glyph.FontName, glyph.Icon)?.Texture;
                if (texture == null || texture.Width != 120 || texture.Height != 84)
                    throw new Exception($"Missing or incorrectly sized {glyph.FontName} {(int)glyph.Icon}: {texture?.Width} x {texture?.Height}");
            }
            Console.WriteLine("PASS registered DL, HL and LR glyphs on native 120 x 84 canvases");
        }, 250);
        var slot = new osu.Game.Graphics.Containers.ConstrainedIconContainer
        {
            Size = new osuTK.Vector2(28, 22), Icon = icon
        };
        Add(slot);
        var keyboard = new ManualInputManager();
        Add(keyboard);
        keyboard.Add(new TestBindings { Child = field = new TestField() });
        double start = Time.Current + 350;
        checkMissFade(start);
        checkHoldTiming();
        checkPartialHolds(start + 50);
        var chart = new Beatmap<Pulse>();
        var tc = new Cy2Ruleset().CreateModFromAcronym("TC");
        var fl = new Cy2ModFlashlight();
        var traceStage = new Stage(new Cy2Ruleset(), chart, [tc, fl]);
        var traceField = (Field)traceStage.Playfield;
        fl.ApplyToDrawableRuleset(traceStage);
        var spotlight = traceStage.Overlays.ChildrenOfType<Cy2ModFlashlight.Spotlight>().Single();
        Add(traceField);
        Add(traceStage.Overlays);
        Target traceNote(int offset, int duration)
        {
            var n = new Pulse { StartTime = start + offset, Duration = duration, Lane = .5f,
                Height = traceField.Path.At(start + offset) };
            n.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            chart.HitObjects.Add(n);
            var target = (Target)traceStage.CreateDrawableRepresentation(n);
            traceField.Add(target);
            return target;
        }
        var first = traceNote(0, 0);
        var outlined = traceNote(50, 0);
        var shortHold = traceNote(100, 400);
        var fullHold = traceNote(150, 2600);
        Scheduler.AddDelayed(() => fullHold.Press(Button.Two), 500);
        Scheduler.AddDelayed(() =>
        {
            var progress = fullHold.ChildrenOfType<CircularProgress>().Single(r => r.Progress < 1);
            if (Math.Abs(progress.Progress - .5) > .01 || progress.DrawColourInfo.Colour.TopLeft.Linear.A < .99f)
                throw new Exception("Traceable long hold should show half progress");
            Console.WriteLine("PASS Traceable long hold progress");
        }, 1800);
        foreach (int change in new[] { 850, 1500 })
            Scheduler.AddDelayed(() =>
            {
                var state = new InputState();
                traceField.OnPressed(new KeyBindingPressEvent<Button>(state, Button.ChangeMode));
                traceField.OnReleased(new KeyBindingReleaseEvent<Button>(state, Button.ChangeMode));
            }, change);
        foreach (int delay in new[] { 550, 1300, 1650, 1900, 2500 })
            Scheduler.AddDelayed(() =>
            {
                var centre = traceField.ToLocalSpace(spotlight.ToScreenSpace(spotlight.Centre));
                if ((delay == 1300 && !traceField.CatchChains) || (delay == 1900 && traceField.CatchChains))
                    throw new Exception("Expected Cy2catch and Cy2 flashlight checks");
                if (Math.Abs(centre.X - traceField.DrawWidth / 2) > .1 || Math.Abs(centre.Y - traceField.JudgementY) > .1 ||
                    spotlight.Radii.X <= traceField.DrawWidth / 2 || spotlight.Radii.Y <= 0)
                    throw new Exception($"Flashlight geometry {centre} {spotlight.Radii} at {traceField.JudgementY}");
            }, delay);
        var upwardTrace = traceNote(1950, 0);
        Scheduler.AddDelayed(() => shortHold.Press(Button.One), 450);
        Scheduler.AddDelayed(() =>
        {
            if (spotlight.FlashlightDim != .8f || shortHold.ChildrenOfType<CircularProgress>().Single().Alpha == 0)
                throw new Exception("Expected a dimmed flashlight and a visible TC hold outline");
            spotlight.Combo.Value = 100;
        }, 550);
        Scheduler.AddDelayed(() =>
        {
            if (spotlight.FlashlightDim != 0 || !shortHold.IsHit || !fullHold.IsHit)
                throw new Exception("Expected flashlight to brighten on hold completion");
            Console.WriteLine("PASS full-width Flashlight in Cy2 and Cy2catch, hold dim and recovery");
        }, 3150);
        TestTarget addNote(float lane, int length, int offset = 0, bool chain = false, bool hardRock = false, float? od = null)
        {
            var note = new Pulse { StartTime = start + offset, EndTime = start + offset + length,
                Lane = lane, Height = field.Path.At(start + offset), Chain = chain };
            if (hardRock) new Cy2ModHardRock().ApplyToHitObject(note);
            note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { OverallDifficulty = od ?? 5 });
            var target = new TestTarget(note);
            field.Add(target);
            return target;
        }
        var gold = addNote(.9f, 0, -180, true);
        var a = addNote(.25f, 0);
        var b = addNote(.50f, 400);
        var c = addNote(.75f, 400);
        var sustained = addNote(.85f, 1200);
        var boundary = addNote(.15f, 2600, 250);
        var tap = addNote(.9f, 0, 900);
        var edgeTap = addNote(.2f, 0, 1050, hardRock: true);
        var leftDouble = addNote(.25f, 0, 2350);
        var rightDouble = addNote(.75f, 0, 2350);
        leftDouble.HitObject.ChordSize = rightDouble.HitObject.ChordSize = 2;
        var forgiving = addNote(.3f, 0, 1950, od: 2);
        var input = new InputState();
        void press(Button key) => field.OnPressed(new KeyBindingPressEvent<Button>(input, key));
        void release(Button key) => field.OnReleased(new KeyBindingReleaseEvent<Button>(input, key));
        float approachDiameter = 0;
        float initialRing = 0;
        float barLength = 0;
        float restingWidth = 0, openingWidth = 0;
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
            initialRing = a.Ring.Width;
            var arcs = icon.ChildrenOfType<CircularProgress>().ToArray();
            var iconLine = icon.ChildrenOfType<Circle>().Single();
            float scaled = icon.DrawWidth * icon.Scale.X;
            float standardSize = standardIcon.DrawWidth * standardIcon.Scale.X;
            if (Math.Abs(iconLine.Parent.Scale.X - 1.1f) > .001f || slot.Masking)
                throw new Exception("The enlarged menu icon must fit without clipping");
            if (!float.IsFinite(scaled + standardSize) || Math.Abs(scaled - slot.DrawHeight) > .01f ||
                Math.Abs(scaled - standardSize) > .01f || iconLine.DrawWidth != icon.DrawWidth)
                throw new Exception($"Toolbar strikethrough should span the osu!standard slot ({scaled} vs {standardSize})");
            if (arcs.Length != 2 || Math.Abs(arcs[1].Rotation - arcs[0].Rotation - 180) > .001 ||
                iconLine.DrawHeight * icon.Scale.Y < 2.4f)
                throw new Exception("Expected two opposing arcs and a bold judgement line");
            foreach (var arc in arcs)
            {
                double rim = arc.DrawWidth * arc.InnerRadius / 2;
                double radius = (arc.DrawWidth - rim) / 2;
                double gap = radius * Math.Cos(arc.Progress * Math.PI) - (iconLine.DrawHeight + rim) / 2;
                if (!arc.RoundedCaps || Math.Abs(Math.IEEERemainder(arc.Rotation + 180 * arc.Progress, 180)) > .001 ||
                    gap * icon.Scale.Y < 1 || Math.Abs(arc.DrawWidth - arc.DrawHeight) > .001f ||
                    Math.Abs(arc.DrawWidth / iconLine.DrawWidth - 56f / 61) > .001f ||
                    Math.Abs(rim / iconLine.DrawWidth - 5f / 61) > .001f)
                    throw new Exception($"Expected rounded arcs matching the reference circle, got angle {arc.Rotation}, sweep {arc.Progress}, gap {gap}");
            }
            if (!a.Core.Colour.Equals((ColourInfo)Colour4.FromHex("43877E")))
                throw new Exception("Downward taps should be teal");
            foreach (var note in new[] { a, gold, b, boundary })
                if (!note.Rim.Colour.Equals((ColourInfo)Colour4.White) ||
                    !note.Ring.Colour.Equals(note.Rim.Colour))
                    throw new Exception("Every head and approach circle should have a white outline");
            Container headOf(Target target) => target.ChildrenOfType<Container>().Single(c => c.Children.OfType<Circle>().Any());
            var progressRing = headOf(boundary).Children.OfType<CircularProgress>().Single();
            var shortRing = b.Head.Children.OfType<CircularProgress>().Single();
            a.CheckCentre(Colour4.FromHex("43877E"));
            gold.CheckCentre(Colour4.FromHex("43877E"));
            b.CheckCentre(b.Bar.HeadColour);
            boundary.CheckCentre(boundary.Bar.HeadColour);
            if (b.Inner.Width >= shortRing.Width * (1 - shortRing.InnerRadius) ||
                boundary.Inner.Width >= progressRing.Width * (1 - progressRing.InnerRadius) ||
                a.Ring.Alpha >= a.Head.Alpha * .75f || b.Ring.Alpha >= .75f * b.Head.Alpha || gold.Ring.Alpha != .75f * gold.Head.Alpha)
                throw new Exception("The centres must clear both progress rings and the delayed ring fade must catch up by the end");
            Console.WriteLine("PASS opaque inner and outer colours on taps, chains and both holds");
            if (progressRing.Width >= boundary.Core.Width || !progressRing.Colour.Equals(boundary.Rim.Colour))
                throw new Exception("Long hold progress must stay inside the gold centre and clear of the white rim");
            if (headOf(first).Alpha <= 0) throw new Exception("First TC note should be fully visible");
            foreach (var target in new[] { outlined, shortHold, fullHold })
            {
                if (headOf(target).Alpha != 0 || target.ChildrenOfType<CircularProgress>().Single(r => r.Progress == 1).Alpha == 0)
                    throw new Exception("TC must show only the ring and hold outlines");
            }
            var rails = traceField.ChildrenOfType<HoldBar>().ToArray();
            if (rails.Length != 2 || rails.Count(rail => rail.Full) != 1 || rails.Any(rail =>
                rail.Width != 48 || !rail.Masking || rail.BorderThickness <= 0 || (rail.CornerRadius > 0) == rail.Full ||
                rail.Children.Single() is not Box { Alpha: 0, AlwaysPresent: true, IsPresent: true }))
                throw new Exception("Expected a hollow round-cornered short rail and a square-cornered yellow rail");
            Console.WriteLine("PASS toolbar icon, first Traceable note, tap and both hold outlines");
            if (a.Ring.Alpha <= 0 || initialRing <= a.Diameter)
                throw new Exception("Missing Cy2 approach outline");
            if (!boundary.Bar.Full || Math.Abs(boundary.Bar.DrawHeight - .84f * field.DrawHeight) > .1f
                || boundary.Bar.Alpha != 1 || boundary.Head.Alpha is <= 0 or >= 1 || boundary.Progress != 0)
                throw new Exception($"Expected fully visible rail and fading head, got {boundary.Bar.Alpha}, {boundary.Bar.DrawHeight}");
            barLength = sustained.Bar.DrawHeight;
            openingWidth = boundary.Bar.Scale.X;
            if (barLength <= 0 || Math.Abs(barLength - 32 - 3 * (b.Bar.DrawHeight - 32)) > .01)
                throw new Exception("Expected identical extensions on bars with a 3:1 duration ratio");
            var limits = field.Limits;
            if (limits.Length != 2 || limits.Min(l => l.Y) != Sweep.Margin || limits.Max(l => l.Y) != 1 - Sweep.Margin)
                throw new Exception("Sweep boundaries");
            var line = field.Line;
            if (!line.Colour.Equals((ColourInfo)Colour4.White) ||
                limits.Any(l => l.Children.Skip(2).Any(t => !t.Colour.Equals(line.Colour))))
                throw new Exception("Sweep line, edge lines and ticks should be white");
            if (line.DrawWidth != field.DrawWidth || line.DrawHeight != 3)
                throw new Exception("Judgement line should span the field");
        }, 100);
        Scheduler.AddDelayed(() => keyboard.Key(Key.S), 135);
        // Compare against peak size, since the ring is still expanding at the first sample.
        Scheduler.AddDelayed(() => initialRing = a.Ring.Width, 175);
        Scheduler.AddDelayed(() =>
        {
            restingWidth = b.Bar.Scale.X;
            if (openingWidth <= 0 || openingWidth >= boundary.Bar.Scale.X || boundary.Bar.Scale.X >= 1.5f * restingWidth ||
                boundary.Bar.Alpha != 1 || boundary.Bar.Width != b.Bar.Width ||
                boundary.Bar.Scale.Y != 1 || boundary.Bar.X != 0 || boundary.Bar.Origin != Anchor.TopCentre)
                throw new Exception("The striped column should open from the centre to the width of a short hold");
            if (a.Ring.Width >= initialRing || a.Ring.Width <= a.Diameter)
                throw new Exception("Cy2 outline should contract before the beat");
            if (!gold.IsHit) throw new Exception("S should tap a gold link without mouse movement");
            field.CheckJudgement(gold, gold.Result.Type);
            if (!gold.Feedback.StartsWith("EARLY ") || !gold.Feedback.EndsWith(" MS") || gold.Result.TimeOffset >= 0)
                throw new Exception($"Early timing: {gold.Feedback}, offset {gold.Result.TimeOffset}");
        }, 240);
        Scheduler.AddDelayed(() =>
        {
            float hitDiameter = a.Diameter;
            if (approachDiameter <= 0 || hitDiameter <= approachDiameter || hitDiameter < 127)
                throw new Exception($"Note growth: {approachDiameter} to {hitDiameter}");
            press(Button.One);
            if (a.Ring.Width != a.Width || a.Diameter != a.Width) throw new Exception("On-time hit used stale head size");
            if (a.Feedback != "ON TIME") throw new Exception($"Centre timing: {a.Feedback}");
            press(Button.One);
            if (!b.Accepts(Time.Current)) throw new Exception("Repeated key consumed a second note");
            keyboard.PressKey(Key.Number2);
            keyboard.PressKey(Key.L);
            keyboard.ReleaseKey(Key.L);
            keyboard.PressKey(Key.G);
        }, 350);
        Scheduler.AddDelayed(() =>
        {
            field.CheckJudgement(a, HitResult.Perfect);
            if (a.Ring.Scale.X is <= .08f or >= 1 || a.Ring.Alpha <= 0 || b.Ring.Scale.X != 1)
                throw new Exception("Perfect tap should contract immediately, holds should not");
            field.CheckJudgement(c, HitResult.Miss);
            if (c.Alpha is <= 0 or >= 1 || c.Bar.Scale.X != 1 || c.Bar.Y != 0)
                throw new Exception("An early release miss should fade the short hold in place");
            if (b.Bar.Children[0].DrawColourInfo.Colour.TopLeft.Linear.A < .96f)
                throw new Exception("Short bar did not brighten on press");
            if (!a.IsHit || !c.Judged || c.IsHit || b.Judged) throw new Exception("Chord or release judgement");
            press(Button.ChangeMode);
            release(Button.ChangeMode);
        }, 410);
        Scheduler.AddDelayed(() =>
        {
            if (b.Progress is not (> .47 and < .53) || Math.Abs(b.Progress.Value - b.Bar.FilledHeight / b.Bar.Height) > .001)
                throw new Exception("The short hold ring should match the column at halfway");
        }, 550);
        Scheduler.AddDelayed(() =>
        {
            if (field.Plate.Alpha != 1) throw new Exception("Plate should appear in Cy2catch");
            if (tap.Approach != 1000 || tap.Head.Alpha is <= 0 or >= 1 || edgeTap.Approach != 550)
                throw new Exception("Incorrect normal fade or HR approach");
            if (Math.Abs(boundary.Bar.Scale.X / restingWidth - 1.5f) > .001f)
                throw new Exception("Approach should reach playing width before the key press");
            keyboard.PressKey(Key.P);
        }, 600);
        Scheduler.AddDelayed(() =>
        {
            if (Math.Abs(boundary.Bar.Scale.X / restingWidth - 1.5f) > .01f ||
                boundary.Bar.Scale.Y != 1 || b.Bar.Scale.X != restingWidth)
                throw new Exception("Long hold should already be at playing width on press, without stretching vertically");
        }, 725);
        Scheduler.AddDelayed(() =>
        {
            if (Math.Abs(boundary.Bar.Scale.X / restingWidth - 1.5f) > .01f)
                throw new Exception("Long hold should finish widening smoothly");
        }, 845);
        Scheduler.AddDelayed(() =>
        {
            if (b.Progress != 1 || b.Bar.FilledHeight != b.Bar.Height) throw new Exception("Short hold should complete its ring and column");
            field.CheckJudgement(b, HitResult.Perfect);
            if (b.Alpha is <= 0 or >= 1 || b.Bar.Scale.X != restingWidth || b.Bar.Y != 0)
                throw new Exception("Completed short hold should fade in place");
            Console.WriteLine("PASS short bar press highlight, completion and miss fades");
            if (!b.IsHit || !field.CatchChains) throw new Exception("Hold completion or Cy2catch transition");
            if (tap.Ring.Alpha >= .75f * tap.Head.Alpha || tap.Ring.Width <= tap.Diameter || tap.Ring.Width >= 2 * tap.Diameter || sustained.Ring.Alpha != 0)
                throw new Exception("Cy2catch approach outline and active hold");
            if (tap.Head.Alpha is <= 0 or >= 1) throw new Exception("Circle should still be fading toward Good");
            checkFixed();
            keyboard.ReleaseKey(Key.Number2);
            press(Button.ChangeMode);
        }, 800);
        Scheduler.AddDelayed(() =>
        {
            if (edgeTap.Width != 84 || edgeTap.Head.Alpha is <= 0 or >= 1) throw new Exception("HR fade or size");
        }, 910);
        Scheduler.AddDelayed(() =>
        {
            if (field.CatchChains || edgeTap.Ring.Width <= edgeTap.Diameter || edgeTap.Ring.Width >= 2 * edgeTap.Diameter)
                throw new Exception("Hard Rock ring should still be expanding in Cy2");
        }, 1150);
        Scheduler.AddDelayed(() =>
        {
            if (field.CatchChains || field.Plate.Alpha != 0 || field.Line.DrawWidth != field.DrawWidth) throw new Exception("Cy2 transition");
            if (edgeTap.Ring.Alpha <= 0 || edgeTap.Ring.Width <= edgeTap.Diameter || tap.Ring.Alpha != 0)
                throw new Exception("Cy2 outline should close at the beat");
            Console.WriteLine("PASS icon loading and approach outlines in Cy2 and Cy2catch");
            checkFixed();
            if ((tap.Position - field.Mouse).Length <= 42) throw new Exception("Expected distant cursor");
            keyboard.Key(Key.X);
        }, 1320);
        Scheduler.AddDelayed(() =>
        {
            field.CheckJudgement(tap, HitResult.Good);
            if (tap.Ring.Scale.X is <= .08f or >= 1 || tap.Ring.Alpha <= 0)
                throw new Exception("Good tap should contract immediately");
            if (!tap.IsHit) throw new Exception("Standard tap required cursor in Cy2");
            if (!tap.Feedback.StartsWith("LATE ") || !tap.Feedback.EndsWith(" MS") || tap.Result.TimeOffset <= 0)
                throw new Exception($"Late timing: {tap.Feedback}, offset {tap.Result.TimeOffset}");
            Console.WriteLine("PASS early, on time, late and native judgement offsets");
            Console.WriteLine("PASS distant cursor tap in Cy2");
            Console.WriteLine("PASS gold tap, note growth, full-width line, mixed keyboard chord, release, hold, mode transitions");
        }, 1370);
        Scheduler.AddDelayed(() => keyboard.Key(Key.A), 1520);
        Scheduler.AddDelayed(() =>
        {
            field.CheckJudgement(edgeTap, HitResult.Meh);
            if (edgeTap.Ring.Scale.X != 1) throw new Exception("Meh tap should not contract");
            Console.WriteLine("PASS rapid outline contraction for Perfect and Good taps only");
            Console.WriteLine("PASS native Argon Perfect, Good, Meh and Miss judgements");
            if (!sustained.IsHit) throw new Exception("Hold did not finish across mode switches");
            Console.WriteLine("PASS fixed positions and duration bars across all modes");
        }, 1630);
        Scheduler.AddDelayed(() =>
        {
            if (!forgiving.Core.Colour.Equals((ColourInfo)Colour4.FromHex("366F9D")) ||
                !forgiving.Ring.Colour.Equals(boundary.Rim.Colour) ||
                !forgiving.Ring.Colour.Equals(upwardTrace.ChildrenOfType<CircularProgress>().Single().Colour))
                throw new Exception("Upward tap should be blue with white outlines across reversals");
            Console.WriteLine("PASS blue and teal taps, white outlines for taps, links, holds and Traceable");
            if (boundary.Progress is not (> .47 and < .53) || boundary.Bar.FilledHeight != 0)
                throw new Exception($"Expected half circle, got {boundary.Progress}");
            if (boundary.Bar.Scale.X / restingWidth is not (> 1.42f and < 1.46f))
                throw new Exception("The long hold should remain wide at halfway");
        }, 1900);
        Scheduler.AddDelayed(() =>
        {
            press(Button.Four);
            release(Button.Four);
            press(Button.Four);
            release(Button.Four);
            if (!leftDouble.IsHit || rightDouble.Judged) throw new Exception("One key cleared a double");
            press(Button.Two);
            release(Button.Two);
            if (!rightDouble.IsHit) throw new Exception("Second distinct key missed a double");
            Console.WriteLine("PASS double requires two distinct keys");
        }, 2700);
        Scheduler.AddDelayed(() =>
        {
            if (boundary.Bar.Scale.X / restingWidth is not (> .54f and < .58f))
                throw new Exception("Long hold should narrow fastest just before release");
        }, 3100);
        Scheduler.AddDelayed(() => keyboard.Key(Key.Z), 2450);
        Scheduler.AddDelayed(() =>
        {
            if (forgiving.Result.Type != HitResult.Meh || forgiving.Result.TimeOffset <= 85)
                throw new Exception($"DA tap result {forgiving.Result.Type}, offset {forgiving.Result.TimeOffset}, Good limit {forgiving.HitObject.HitWindows.WindowFor(HitResult.Good)}, Meh limit {forgiving.HitObject.HitRadiusMs}");
            Console.WriteLine("PASS adjustable late input window");
        }, 2530);
        Scheduler.AddDelayed(() =>
        {
            if (!boundary.IsHit || boundary.Progress != 1 || boundary.Bar.FilledHeight != 0)
                throw new Exception("Yellow hold should complete the circle");
            if (Math.Abs(boundary.Bar.Scale.X * boundary.Bar.Width / restingWidth - 18) > .01f)
                throw new Exception("Long hold must retain 25% of 72 units at release");
        }, 3205);
        Scheduler.AddDelayed(() =>
        {
            field.CheckJudgement(boundary, HitResult.Perfect);
            float width = boundary.Bar.Scale.X * boundary.Bar.Width / restingWidth;
            if (width is <= 2 or >= 18) throw new Exception("Long hold should narrow during build-out");
        }, 3285);
        Scheduler.AddDelayed(() =>
        {
            if (Math.Abs(boundary.Bar.Scale.X * boundary.Bar.Width / restingWidth - 2) > .01f)
                throw new Exception("Long hold should finish its exit as a thin line");
            keyboard.ReleaseKey(Key.P);
            Console.WriteLine("PASS normal and HR timing, short column, yellow ring at 0%, 50% and 100%");
            Exit();
        }, 3370);
    }
}

class Settings : osu.Game.Configuration.IGameplaySettings
{
    public osu.Framework.Bindables.IBindable<float> ComboColourNormalisationAmount { get; } = new osu.Framework.Bindables.BindableFloat();
    public osu.Framework.Bindables.IBindable<float> PositionalHitsoundsLevel { get; } = new osu.Framework.Bindables.BindableFloat();
}

class TestRulesetStore : IRulesetStore
{
    public IEnumerable<IRulesetInfo> AvailableRulesets => [new Cy2Ruleset().RulesetInfo];
    public IRulesetInfo GetRuleset(int id) => null;
    public IRulesetInfo GetRuleset(string name) => AvailableRulesets.FirstOrDefault(r => r.ShortName == name);
}
