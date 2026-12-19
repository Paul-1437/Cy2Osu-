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
        bar.SetProgress(1000, (start + end) / 2);
        Check(!bar.Full && Math.Abs(bar.Height - rail.Length * 1000) < .01 &&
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
    Check(sweep.HoldRail(turn - 1, turn + 1).Full && sweep.HoldRail(turn, turn + 1001).Full,
        "Movement in both directions requires a gold hold");
}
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
Check(normal.Opacity(850) == 0 && normal.Opacity(670) == .5f && normal.Opacity(490) == 1,
    "Normal should fade over 360 ms");
Check(hr.Opacity(550) == 0 && hr.Opacity(500) is > 0 and < 1 && hr.Opacity(435) == 1,
    "Hard Rock should retain its quick fade");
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
        // The outer ring also bounds the head and hold rail at each size.
        float free = Math.Min(n.Lane, 1 - n.Lane) - n.RingDiameter / (2 * NoteLayout.Width);
        Check(free >= .05f, "Note or ring in horizontal safe area");
        visible.RemoveAll(p => p.note.EndTime + p.note.HitRadiusMs + NoteLayout.Feedback < n.StartTime - n.Appearance.Approach);
        var rail = sweep.HoldRail(n.StartTime, n.EndTime);
        float low = Math.Min(rail.Start, rail.End), high = Math.Max(rail.Start, rail.End);
        foreach (var p in visible)
        {
            float dx = Math.Abs(n.Lane - p.note.Lane);
            float dy = Math.Max(low - p.high, p.low - high);
            foreach (var (w,h) in new[] { (1280f,590f), (960f,640f), (1600f,500f) })
            {
                float sum = (n.RingDiameter + p.note.RingDiameter) / 2 * Math.Min(1, Math.Min(w / 1280, h / 590));
                if (n.StartTime == p.note.StartTime)
                    Check(dx * w >= sum, "Overlapping chord");
                else if (Math.Max(dx * 1280, dy * 590) >= n.Diameter + 10)
                    Check(dx * w >= sum || dy * h >= sum, "Ring entered clear space");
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
Check(dense.Count == 32 && dense.All(n => n.RingDiameter >= 136), "Dense runs should retain full heads");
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
Check(Math.Round(baseStars, 2) == 2.29 && Math.Round(fastStars, 2) == 6.90 &&
      fastCalculator.CalculateTimed().Last().Attributes.StarRating == fastStars,
    $"OD 5 stream ratings should be 2.29 and 6.90, got {baseStars:F2} and {fastStars:F2}");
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
    var migrated = probe.LoadProfile(saved).ToDictionary(k => k.KeyCombination.Keys.Single(), k => (Button)k.Action);
    Check(migrated.Count == 77 && migrated[InputKey.Z] == Button.MoveLeft && migrated[InputKey.Right] == Button.MoveRightAlt,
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
Check(bindings[InputKey.Space] == Button.ChangeMode && !bindings.ContainsKey(InputKey.Escape)
    && !bindings.ContainsKey(InputKey.Tab), "Reserved controls");
Console.WriteLine($"PASS {bindings.Count - 5} Scan hit keys and four rebindable steering keys");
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
        p.First.ChordHoldLanes.SequenceEqual(p.Second.ChordHoldLanes.Select(x => 1 - x))),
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
        pair.First.Appearance.Approach == 550 && pair.Second.Appearance.Approach == 850 &&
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
    dropped += raw.HitObjects.Count - notes.Count;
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

partial class TestField() : Field(new Sweep(new()))
{
    public Box Line => InternalChildren.OfType<Box>().Single();
    public Circle Plate => InternalChildren.OfType<Circle>().Single(c => c.Width > c.Height);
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
        var scan = new TestField();
        Add(scan);
        double start = Time.Current + 900;
        TestTarget add(float lane, int duration, float clearance = float.PositiveInfinity)
        {
            var pulse = new Pulse { StartTime = start, Lane = lane, Duration = duration, Clearance = clearance,
                Height = scan.Path.At(start) };
            pulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            var target = new TestTarget(pulse);
            scan.Add(target);
            return target;
        }
        var tap = add(.25f, 0);
        var earlyTap = add(.12f, 0);
        var shortHold = add(.5f, 300);
        var tinyHold = add(.65f, 40);
        var crowded = add(.75f, 0, 136);
        float spawn = 0;
        Scheduler.AddDelayed(() =>
        {
            spawn = tap.Ring.Width;
            if (Math.Abs(spawn / tap.Diameter - 1.5f) > .03f || shortHold.Ring.Width != spawn)
                throw new Exception($"Expected a ring 1.5x the starting head, got {spawn} / {tap.Diameter}");
        }, 60);
        foreach (int delay in new[] { 100, 230, 380, 500 })
            Scheduler.AddDelayed(() =>
            {
                float expected = NoteAppearance.Normal.Opacity(900 - delay);
                shortHold.CheckCentre(shortHold.Bar.HeadColour);
                if (shortHold.Bar.Full || Math.Abs(shortHold.Bar.Alpha - expected) > .03f ||
                    shortHold.Bar.Alpha != shortHold.Head.Alpha || shortHold.Bar.Alpha != tap.Head.Alpha ||
                    shortHold.Alpha != 1 || shortHold.Bar.BorderThickness != 0 ||
                    shortHold.Bar.Scale.X != 1 || shortHold.Bar.Scale.Y != 1)
                    throw new Exception($"Short pill should fade at fixed width at {delay} ms, got {shortHold.Bar.Scale} and {shortHold.Bar.Alpha}");
            }, delay);

        float early = 0, before = 0, head = 0, tight = 0;
        Scheduler.AddDelayed(() => early = tap.Ring.Width, 680);
        Scheduler.AddDelayed(() =>
        {
            before = tap.Ring.Width;
            tight = crowded.Ring.Width;
            head = tap.Diameter;
        }, 790);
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
                before - tap.Ring.Width < 2 * (before - early) || tap.Ring.Width >= tap.Diameter ||
                shortHold.Ring.Width != tap.Ring.Width || crowded.Ring.Width >= tight || tight > crowded.Width)
                throw new Exception("Only the outer ring should contract rapidly before the beat, including on crowded notes");
        }, 885);
        Scheduler.AddDelayed(() =>
        {
            if (tap.Ring.Alpha != 0 || shortHold.Ring.Alpha != 0 || tap.Diameter != tap.Width)
                throw new Exception("Approach ring should close at the beat with a full-sized head");
            var inner = tinyHold.Inner;
            if (inner.Width <= 0 || inner.Width * tinyHold.Diameter / 2 >= tinyHold.Bar.Height)
                throw new Exception("The brighter centre must leave the tail of a very short hold visible");
            Console.WriteLine("PASS fixed-width short hold fade and approach ring growth and contraction");
        }, 910);
    }

    private void checkColumnMotion()
    {
        var scan = new TestField();
        Add(scan);
        double start = Time.Current + 900;
        var note = new Pulse { StartTime = start, Duration = 1800, Lane = .5f, Height = scan.Path.At(start) };
        note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { OverallDifficulty = 5 });
        var target = new TestTarget(note);
        scan.Add(target);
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
                    (frame <= 1010 && width < previous - .01f) || (frame >= 1020 && width > previous + .01f)))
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
        foreach (int duration in new[] { 0, 400, 2600 })
        {
            var note = new Pulse { StartTime = start, Duration = duration, Lane = .2f + notes.Count * .3f, Height = misses.Path.At(start) };
            note.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            notes.Add(new TestTarget(note));
            misses.Add(notes.Last());
        }
        double deadline = start - Time.Current + PulseWindows.DefaultRadius;
        Scheduler.AddDelayed(() =>
        {
            if (notes.Any(t => t.Result.Type != HitResult.Miss || t.Alpha is <= 0 or >= 1 || t.Ring.Scale.X != 1))
                throw new Exception("Unplayed taps and both hold types should fade without a hit contraction");
        }, deadline + 110);
        Scheduler.AddDelayed(() =>
        {
            if (notes.Any(t => t.IsAlive && t.Alpha > 0)) throw new Exception("Miss fade did not finish");
            Console.WriteLine("PASS unpressed tap, short hold and long hold fade");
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
        var scan = new TestField();
        Add(input);
        input.Add(new TestBindings { Child = scan });
        TestTarget note(float lane, int delay, bool chain)
        {
            double time = Time.Current + delay;
            var pulse = new Pulse { StartTime = time, EndTime = time, Lane = lane, Height = scan.Path.At(time), Chain = chain };
            pulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty { OverallDifficulty = 5 });
            var target = new TestTarget(pulse);
            scan.Add(target);
            return target;
        }
        var tap = note(.4f, 170, false);
        var leftLink = note(.29f, 250, true);
        var outside = note(.5f, 270, true);
        var mouseLink = note(.85f, 780, true);
        var guidedLink = note(.4f, 1300, true);
        var aimLink = note(.6f, 2000, true);
        void mouse(float lane) => input.MoveMouseTo(scan.ToScreenSpace(new osuTK.Vector2(scan.DrawWidth * lane, 100)));
        void checkLane(float expected)
        {
            var plate = scan.Plate;
            if (plate.Alpha != 1 || plate.Y != scan.Line.Y || plate.Width < 8 * plate.Height ||
                Math.Abs(plate.X / scan.DrawWidth - expected) > .02f)
                throw new Exception($"Expected Scan plate at {expected}, got {plate.Position} size {plate.Size} in {scan.DrawSize}");
        }
        Scheduler.AddDelayed(() => mouse(.5f), 30);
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
            scan.CheckJudgement(outside, HitResult.Meh);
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
            if (Math.Abs(scan.Plate.X + scan.Plate.Width / 2 - scan.DrawWidth) > .01f)
                throw new Exception("Plate should stop at the right edge");
            input.Key(Key.Space);
            Console.WriteLine("PASS Scan strip, keyboard and mouse catches, simultaneous keys, release, tap isolation and edge clamp");
        }, 1050);
        Scheduler.AddDelayed(() =>
        {
            if (scan.Guide != 1 || guidedLink.Result.Type != HitResult.Meh)
                throw new Exception("An unplayed Guided link should earn Meh");
            input.Key(Key.Space);
        }, 1550);
        Scheduler.AddDelayed(() =>
        {
            if (scan.Aim != 1 || aimLink.Result.Type != HitResult.Meh)
                throw new Exception("An unplayed Aim link should earn Meh");
            Console.WriteLine("PASS unplayed chain links earn Meh in Scan, Guided and Aim");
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
        checkPlate();
        var standardIcon = new OsuRuleset().CreateIcon();
        Add(new osu.Game.Graphics.Containers.ConstrainedIconContainer
        {
            Size = new osuTK.Vector2(28, 22), Icon = standardIcon
        });
        var icon = new Cy2Ruleset().CreateIcon();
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
        var spotlight = traceStage.Overlays.ChildrenOfType<ModFlashlight<Pulse>.Flashlight>().Single();
        Add(traceField);
        Add(traceStage.Overlays);
        Target traceNote(int offset, int duration)
        {
            var n = new Pulse { StartTime = start + offset, Duration = duration, Lane = .5f,
                Height = traceField.Path.At(start + offset), Clearance = 136 };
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
            if (spotlight.FlashlightDim != 0 || !shortHold.IsHit)
                throw new Exception("Expected flashlight to brighten on hold completion");
            Console.WriteLine("PASS Flashlight dim during a Traceable hold and recovery on completion");
        }, 950);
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
        var forgiving = addNote(.3f, 0, 1950, od: 2);
        var input = new InputState();
        void press(Button key) => field.OnPressed(new KeyBindingPressEvent<Button>(input, key));
        void release(Button key) => field.OnReleased(new KeyBindingReleaseEvent<Button>(input, key));
        float approachDiameter = 0;
        float scanRing = 0;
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
            scanRing = a.Ring.Width;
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
                throw new Exception("Expected two opposing arcs and a bold scan line");
            foreach (var arc in arcs)
            {
                double radius = (arc.DrawWidth - iconLine.DrawHeight) / 2;
                double gap = radius * Math.Cos(arc.Progress * Math.PI) - iconLine.DrawHeight;
                if (!arc.RoundedCaps || Math.Abs(Math.IEEERemainder(arc.Rotation + 180 * arc.Progress, 180)) > .001 ||
                    gap * icon.Scale.Y < 1 || Math.Abs(arc.DrawWidth - arc.DrawHeight) > .001f ||
                    Math.Abs(arc.DrawWidth / iconLine.DrawWidth - .86f) > .001f ||
                    Math.Abs(arc.DrawWidth * arc.InnerRadius / 2 - iconLine.DrawHeight) > .001f)
                    throw new Exception($"Expected rounded arcs and equal strokes, got angle {arc.Rotation}, sweep {arc.Progress}, gap {gap}");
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
            gold.CheckCentre(osuTK.Graphics.Color4.Gold);
            b.CheckCentre(b.Bar.HeadColour);
            boundary.CheckCentre(boundary.Bar.HeadColour);
            if (b.Inner.Width >= shortRing.Width * (1 - shortRing.InnerRadius) ||
                boundary.Inner.Width >= progressRing.Width * (1 - progressRing.InnerRadius) ||
                a.Ring.Alpha != 1 || b.Ring.Alpha != 1 || gold.Ring.Alpha != 1)
                throw new Exception("The centres must clear both progress rings and the approach rings should be opaque");
            Console.WriteLine("PASS opaque inner and outer colours on taps, chains and both holds");
            if (progressRing.Width >= boundary.Core.Width || !progressRing.Colour.Equals(boundary.Rim.Colour))
                throw new Exception("Long hold progress must stay inside the gold centre and clear of the white rim");
            if (headOf(first).Alpha != 1) throw new Exception("First TC note should be fully visible");
            foreach (var target in new[] { outlined, shortHold, fullHold })
            {
                if (headOf(target).Alpha != 0 || target.ChildrenOfType<CircularProgress>().Single().Alpha == 0)
                    throw new Exception("TC must show only the ring and hold outlines");
            }
            var rails = traceField.ChildrenOfType<HoldBar>().ToArray();
            if (rails.Length != 2 || rails.Count(rail => rail.Full) != 1 || rails.Any(rail =>
                rail.Width != 48 || !rail.Masking || rail.BorderThickness <= 0 || (rail.CornerRadius > 0) == rail.Full ||
                rail.Children.Single() is not Box { Alpha: 0, AlwaysPresent: true, IsPresent: true }))
                throw new Exception("Expected a hollow round-cornered short rail and a square-cornered yellow rail");
            Console.WriteLine("PASS toolbar icon, first Traceable note, tap and both hold outlines");
            if (a.Ring.Alpha <= 0 || scanRing <= a.Diameter)
                throw new Exception("Missing Scan approach outline");
            if (!boundary.Bar.Full || Math.Abs(boundary.Bar.DrawHeight - .84f * field.DrawHeight) > .1f
                || boundary.Bar.Alpha is <= 0 or >= 1 || boundary.Head.Alpha != boundary.Bar.Alpha || boundary.Progress != 0)
                throw new Exception($"Expected fading full-height hold, got {boundary.Bar.Alpha}, {boundary.Bar.DrawHeight}");
            barLength = sustained.Bar.DrawHeight;
            openingWidth = boundary.Bar.Scale.X;
            if (barLength <= 0 || Math.Abs(barLength - 3 * b.Bar.DrawHeight) > .01)
                throw new Exception("Expected 3x duration bar before key press");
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
        Scheduler.AddDelayed(() =>
        {
            restingWidth = b.Bar.Scale.X;
            if (openingWidth <= 0 || openingWidth >= boundary.Bar.Scale.X || boundary.Bar.Scale.X >= restingWidth ||
                boundary.Bar.Alpha != 1 || boundary.Bar.Width != b.Bar.Width ||
                boundary.Bar.Scale.Y != 1 || boundary.Bar.X != 0 || boundary.Bar.Origin != Anchor.TopCentre)
                throw new Exception("The striped column should open from the centre to the width of a short hold");
            if (a.Ring.Width <= scanRing || a.Ring.Width <= a.Diameter)
                throw new Exception("Scan outline should grow until the closing animation");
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
            if (c.Head.Alpha != 0 || c.Bar.Alpha != 0 || c.Ring.Alpha != 0)
                throw new Exception("A pressed short hold released early should disappear immediately even if it scores Miss");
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
            if (field.Plate.Alpha != 0) throw new Exception("Plate should hide outside Scan");
            if (tap.Approach != 850 || tap.Head.Alpha is <= 0 or >= 1 || edgeTap.Approach != 550)
                throw new Exception("Incorrect normal fade or HR approach");
            keyboard.PressKey(Key.P);
        }, 600);
        Scheduler.AddDelayed(() =>
        {
            if (Math.Abs(boundary.Bar.Scale.X / restingWidth - 1.25f) > .04f ||
                boundary.Bar.Scale.Y != 1 || b.Bar.Scale.X != restingWidth)
                throw new Exception("Only the long hold should widen gradually on press, without stretching vertically");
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
            if (b.Head.Alpha != 0 || b.Bar.Alpha != 0 || b.Ring.Alpha != 0)
                throw new Exception("A completed short hold should disappear without a fade");
            Console.WriteLine("PASS only unpressed short holds fade out");
            if (!b.IsHit || field.Guide < .9f) throw new Exception("Hold completion or guide transition");
            if (tap.Ring.Alpha < .9f || tap.Ring.Width <= tap.Diameter || sustained.Ring.Alpha != 0)
                throw new Exception("Guided approach outline and active hold");
            if (tap.Head.Alpha != 1) throw new Exception("Normal fade should have finished");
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
            if (field.Aim < .9f) throw new Exception("Aim transition");
            if (edgeTap.Ring.Alpha < .9f || edgeTap.Ring.Width <= edgeTap.Diameter || tap.Ring.Alpha != 0)
                throw new Exception("Aim outline should close at the beat");
            Console.WriteLine("PASS icon loading and approach outlines in Scan, Guided and Aim");
            checkFixed();
            if ((tap.Position - field.Mouse).Length <= 42) throw new Exception("Expected distant cursor");
            keyboard.Key(Key.X);
        }, 1320);
        Scheduler.AddDelayed(() =>
        {
            field.CheckJudgement(tap, HitResult.Good);
            if (tap.Ring.Scale.X is <= .08f or >= 1 || tap.Ring.Alpha <= 0)
                throw new Exception("Good tap should contract immediately");
            if (!tap.IsHit) throw new Exception("Standard tap required cursor in Aim");
            if (!tap.Feedback.StartsWith("LATE ") || !tap.Feedback.EndsWith(" MS") || tap.Result.TimeOffset <= 0)
                throw new Exception($"Late timing: {tap.Feedback}, offset {tap.Result.TimeOffset}");
            Console.WriteLine("PASS early, on time, late and native judgement offsets");
            Console.WriteLine("PASS distant cursor tap in Aim");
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
            if (boundary.Bar.Scale.X / restingWidth is not (> .83f and < .94f))
                throw new Exception("The long hold should narrow smoothly during the hold");
        }, 1900);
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
            field.CheckJudgement(boundary, HitResult.Perfect);
            if (Math.Abs(boundary.Bar.Scale.X * boundary.Bar.Width / restingWidth - 2) > .01f)
                throw new Exception("Long hold should end as a thin line without rebounding");
            keyboard.ReleaseKey(Key.P);
            Console.WriteLine("PASS normal and HR timing, short column, yellow ring at 0%, 50% and 100%");
            Exit();
        }, 3250);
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
