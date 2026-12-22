using osu.Framework.Audio.Track;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Cy2Osu;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Osu.Objects;
using osu.Game.Rulesets.Scoring;
using osuTK;

static class GameplayMods
{
    private static void check(bool condition, string name)
    {
        if (!condition) throw new Exception(name);
    }

    public static FlatWorkingBeatmap Map()
    {
        var source = new Beatmap();
        source.BeatmapInfo.Ruleset = new OsuRuleset().RulesetInfo;
        source.ControlPointInfo.Add(0, new TimingControlPoint { BeatLength = 500 });
        source.ControlPointInfo.Add(4000, new TimingControlPoint { BeatLength = 400 });
        for (int i = 0; i < 24; i++)
            source.HitObjects.Add(new HitCircle
            {
                StartTime = 1000 + i * 250, Position = new Vector2(100 + i * 9, 100), NewCombo = i % 4 == 0
            });
        source.HitObjects.Add(new Spinner { StartTime = 7400, EndTime = 9650 });
        return new FlatWorkingBeatmap(source);
    }

    public static void Validate()
    {
        var rules = new Cy2Ruleset();
        var standard = new OsuRuleset();
        var context = new ScoreMultiplierContext(new BeatmapDifficulty());
        var score = rules.CreateScoreMultiplierCalculator(context);
        var reference = standard.CreateScoreMultiplierCalculator(context);
        var mods = rules.CreateAllMods().ToDictionary(m => m.Acronym);
        var local = (Cy2ModLocalReplay)mods["LR"];
        mods.Remove("LR");
        check(local.DeepClone().Equals(local) && !local.UserPlayable && !local.ValidForMultiplayer &&
              conflicts(local, mods["AT"]) && conflicts(local, mods["CN"]) && !conflicts(local, mods["DT"]) &&
              rules.GetAutoplayMod() is Cy2ModAutoplay && score.CalculateFor([local]) == 1, "Local Replay registration");
        var dl = mods["DL"];
        mods.Remove("DL");
        check(dl is Cy2ModDoubleLength && dl.Ranked && dl.DeepClone().Ranked && dl.Type == ModType.Conversion && dl.DeepClone().Equals(dl)
              && score.CalculateFor([dl]) == 1, "Double Length ranked status, registration, cloning and score");
        var hl = mods["HL"];
        mods.Remove("HL");
        check(hl is Cy2ModHalfLength && hl.Type == ModType.Fun && hl.DeepClone().Equals(hl)
              && score.CalculateFor([hl]) == 1 && hl.IncompatibleMods.Contains(dl.GetType())
              && dl.IncompatibleMods.Contains(hl.GetType()), "Half Length registration, score and DL exclusion");
        var ho = mods["HO"];
        mods.Remove("HO");
        var mania = new osu.Game.Rulesets.Mania.Mods.ManiaModHoldOff();
        check(ho is Cy2ModHoldOff && ho.Type == ModType.Conversion && ho.Icon.Equals(mania.Icon) &&
              ho.Name == mania.Name && ho.DeepClone().Equals(ho) &&
              score.CalculateFor([ho]) == new osu.Game.Rulesets.Mania.ManiaRuleset()
                  .CreateScoreMultiplierCalculator(context).CalculateFor([mania]), "Hold Off matches mania");
        check(mods.Count == 19, $"Expected 19 unique mods, got {mods.Count}");
        var map = Map();
        Beatmap<Pulse> convert(params Mod[] enabled) => (Beatmap<Pulse>)map.GetPlayableBeatmap(rules.RulesetInfo, enabled);
        bool conflicts(Mod a, Mod b) => a.IncompatibleMods.Any(t => t.IsInstanceOfType(b)) || b.IncompatibleMods.Any(t => t.IsInstanceOfType(a));
        foreach (var mod in mods.Values)
        {
            var native = standard.CreateModFromAcronym(mod.Acronym);
            check(mod.Name == native.Name && mod.Type == native.Type && mod.Icon.Equals(native.Icon) &&
                  mod.DeepClone().Equals(mod), $"Registration or clone of {mod.Acronym}");
            check(Math.Abs(score.CalculateFor([mod]) - reference.CalculateFor([native])) < 1e-8, $"Scoring {mod.Acronym}");
            foreach (var other in mods.Values.TakeWhile(m => m != mod))
            {
                var second = standard.CreateModFromAcronym(other.Acronym);
                check(conflicts(mod, other) == conflicts(native, second), $"Conflict {mod.Acronym} + {other.Acronym}");
                if (conflicts(mod, other)) continue;
                check(Math.Abs(score.CalculateFor([mod, other]) - reference.CalculateFor([native, second])) < 1e-8,
                    $"Combined scoring {mod.Acronym} + {other.Acronym}");
            }
            check(convert(mod.DeepClone()).HitObjects.Count > 0, $"Empty conversion with {mod.Acronym}");
        }
        Console.WriteLine("PASS 19 mod registrations, icons, settings clones, conflicts, individual and paired multipliers");

        var plain = convert();
        var slower = convert(hl);
        using (var stage = new Stage(rules, slower, [hl]))
        {
            var path = ((Field)stage.Playfield).Path;
            check(Math.Abs(path.At(2000) - .5f) < .001 && Math.Abs(path.At(4000) - (1 - Sweep.Margin)) < .001
                  && path.At(7200) == Sweep.Margin, "HL reverses every eight beats across tempo changes");
            check(slower.HitObjects.Count == plain.HitObjects.Count && slower.HitObjects.Zip(plain.HitObjects).All(pair =>
                pair.First.StartTime == pair.Second.StartTime && pair.First.EndTime == pair.Second.EndTime &&
                pair.First.Height == path.At(pair.First.StartTime) && pair.First.HitRadiusMs == pair.Second.HitRadiusMs),
                "HL aligns heads without retiming notes or judgements");
            check(!path.HoldRail(1750, 2250).Full && !path.HoldRail(3750, 4250).Full &&
                path.HoldRail(3400, 4600).Full &&
                slower.HitObjects[0].PreviewDuration == 2000, "HL hold turns and preview lifetime");
        }
        Console.WriteLine("PASS Half Length conversion, tempo changes, input timing, holds and playfield");
        var doubled = convert(dl);
        using (var stage = new Stage(rules, doubled, [dl]))
        {
            var path = ((Field)stage.Playfield).Path;
            check(Math.Abs(path.At(1000) - (1 - Sweep.Margin)) < .001 && path.At(2000) == Sweep.Margin &&
                  Math.Abs(path.At(4800) - (1 - Sweep.Margin)) < .001, "DL reverses every two beats across tempo changes");
            check(doubled.HitObjects.Count == plain.HitObjects.Count && doubled.HitObjects.Zip(plain.HitObjects).All(pair =>
                  pair.First.StartTime == pair.Second.StartTime && pair.First.EndTime == pair.Second.EndTime &&
                  pair.First.Height == path.At(pair.First.StartTime) && pair.First.HitRadiusMs == pair.Second.HitRadiusMs),
                  "DL keeps timings and aligns notes with the faster line");
            check(path.HoldRail(750, 1250).Full && !path.HoldRail(750, 1000).Full, "DL hold reversal and boundary contact");
        }
        Console.WriteLine("PASS Double Length conversion, tempo changes, holds and playfield");
        var configuredHidden = new Cy2ModHidden { OnlyFadeApproachCircles = { Value = true } };
        var configuredGrow = new Cy2ModGrow { StartScale = { Value = .2f } };
        var configuredLight = new Cy2ModFlashlight { SizeMultiplier = { Value = 1.5f } };
        foreach (var pair in new Mod[][] { [configuredHidden, configuredGrow], [configuredLight, mods["FR"]] })
        {
            var equivalents = pair.Select(mod =>
            {
                var native = standard.CreateModFromAcronym(mod.Acronym);
                native.CopyCommonSettingsFrom(mod);
                return native;
            });
            check(pair.All(m => m.DeepClone().Equals(m)) &&
                  Math.Abs(score.CalculateFor(pair) - reference.CalculateFor(equivalents)) < 1e-8, "Configured mod pair");
        }
        var mirror = (Cy2ModMirror)mods["MR"];
        foreach (var axis in Enum.GetValues<OsuModMirror.MirrorType>())
        {
            mirror.Reflection.Value = axis;
            var reflected = convert(mirror);
            using var stage = new Stage(rules, reflected, [mirror]);
            var path = ((Field)stage.Playfield).Path;
            foreach (var (a, b) in plain.HitObjects.Zip(reflected.HitObjects))
                check(b.Lane == (axis == OsuModMirror.MirrorType.Vertical ? a.Lane : 1 - a.Lane) &&
                      b.Height == (axis == OsuModMirror.MirrorType.Horizontal ? a.Height : 1 - a.Height) &&
                      b.Height == path.At(b.StartTime) && b.Duration == a.Duration, $"Mirror {axis}");
        }

        var tp = (Cy2ModTargetPractice)mods["TP"];
        tp.Seed.Value = 1729;
        var targets = convert(tp);
        var again = convert(tp.DeepClone());
        var vertical = new Cy2ModMirror { Reflection = { Value = OsuModMirror.MirrorType.Vertical } };
        var practiceHL = convert(hl, tp, vertical);
        using (var stage = new Stage(rules, practiceHL, [hl, tp, vertical]))
        {
            var path = ((Field)stage.Playfield).Path;
            check(practiceHL.HitObjects.Count == targets.HitObjects.Count && path.At(4000) < .1f &&
                  practiceHL.HitObjects.All(n => n.Height == path.At(n.StartTime) && n.PreviewDuration > n.Appearance.Approach),
                  "Half Length with vertical Mirror and Target Practice");
        }
        var practiceDL = convert(dl, tp, vertical);
        using (var stage = new Stage(rules, practiceDL, [dl, tp, vertical]))
        {
            var path = ((Field)stage.Playfield).Path;
            check(practiceDL.HitObjects.Count == targets.HitObjects.Count && path.At(1000) < .1f &&
                  practiceDL.HitObjects.All(n => n.Height == path.At(n.StartTime)),
                  "Double Length with vertical Mirror and Target Practice");
        }
        check(targets.HitObjects.Count > 3 && targets.HitObjects.Count != plain.HitObjects.Count &&
              targets.HitObjects.All(t => t.Duration == 0 && !t.Chain && t.HitWindows != null) &&
              targets.HitObjects.Select(t => (t.StartTime, t.Lane)).SequenceEqual(again.HitObjects.Select(t => (t.StartTime, t.Lane))),
              "Repeatable beat targets and hit windows");
        check(targets.HitObjects.Any(t => t.StartTime > 8000) &&
              targets.HitObjects.All(t => Math.Abs(targets.ControlPointInfo.TimingPointAt(t.StartTime).BeatLength == 500
                  ? t.StartTime % 500 : (t.StartTime - 4000) % 400) < .1), "TP respects tempo changes and final hold tail");
        check(rules.CreateDifficultyCalculator(map).Calculate([tp]).MaxCombo == targets.HitObjects.Count, "TP difficulty object count");
        using (var stage = new Stage(rules, targets, [tp]))
        {
            tp.ApplyToDrawableRuleset(stage);
            check(stage.Overlays.Children.OfType<MetronomeBeat>().Count() == 1, "TP metronome");
        }
        tp.Seed.Value++;
        check(!convert(tp).HitObjects.Select(t => t.Lane).SequenceEqual(targets.HitObjects.Select(t => t.Lane)), "TP seed changes positions");
        tp.Metronome.Value = false;
        using (var stage = new Stage(rules, targets, [tp]))
        {
            ((Cy2ModTargetPractice)tp.DeepClone()).ApplyToDrawableRuleset(stage);
            check(!stage.Overlays.Children.OfType<MetronomeBeat>().Any(), "TP disabled metronome");
        }
        Console.WriteLine("PASS all Mirror axes and seeded Target Practice across tempo changes");

        var cinema = (Cy2ModCinema)mods["CN"];
        using (var stage = new Stage(rules, plain, [cinema]))
        {
            cinema.ApplyToDrawableRuleset(stage);
            check(stage.Alpha == 0 && stage.AlwaysPresent && !cinema.UserPlayable &&
                cinema.CreateReplayData(plain, [cinema]).Replay.Frames.OfType<ActionFrame>().Any(), "Cinema hides play and supplies a replay");
        }
        var challenge = (ModAccuracyChallenge)mods["AC"];
        using (var health = rules.CreateHealthProcessor(0))
        using (var processor = rules.CreateScoreProcessor())
        {
            challenge.ApplyToHealthProcessor(health);
            challenge.ApplyToScoreProcessor(processor);
            processor.MaximumAccuracy.Value = .91;
            check(!health.HasFailed, "AC must allow 91%");
            processor.MaximumAccuracy.Value = .89;
            check(health.HasFailed, "AC must fail below 90%");
        }
        var muted = (Cy2ModMuted)mods["MU"];
        using (var track = new TrackVirtual(60000, "Muted test"))
        using (var processor = rules.CreateScoreProcessor())
        {
            muted.ApplyToScoreProcessor(processor);
            muted.ApplyToTrack(track);
            double before = track.AggregateVolume.Value;
            processor.Combo.Value = muted.MuteComboCount.Value;
            check(track.AggregateVolume.Value < before, "Muted reduces track volume as combo rises");
        }
        Console.WriteLine("PASS Cinema replay and playfield, Accuracy Challenge failure and Muted track volume");
    }
}

partial class Smoke
{
    private void checkGameplayMods()
    {
        var rules = new Cy2Ruleset();
        var source = GameplayMods.Map();
        TestTarget[] show(Mod mod, int count = 2)
        {
            var chart = (Beatmap<Pulse>)source.GetPlayableBeatmap(rules.RulesetInfo, [mod]);
            var playfield = new TestField();
            Add(playfield);
            return chart.HitObjects.DistinctBy(n => n.StartTime).Take(count).Select(note =>
            {
                var target = new TestTarget(note);
                if (mod is IApplicableToDrawableHitObject applicable)
                    applicable.ApplyToDrawableHitObject(target);
                playfield.Add(target);
                return target;
            }).ToArray();
        }
        var hidden = show(new Cy2ModHidden())[1];
        var circlesOnly = new Cy2ModHidden();
        circlesOnly.OnlyFadeApproachCircles.Value = true;
        var visible = show(circlesOnly)[1];
        var grow = show(new Cy2ModGrow())[1];
        var deflate = show(new Cy2ModDeflate())[1];
        var freeze = show(new Cy2ModFreezeFrame(), 5);
        var rhythm = show(new Cy2ModSynesthesia(), 3);
        var practice = show(new Cy2ModTargetPractice())[1];
        Scheduler.AddDelayed(() =>
        {
            if (freeze[0].Approach != 1000 || freeze[3].Approach != 1750 || freeze[4].Approach != 1000 ||
                freeze.Take(4).Any(n => !n.IsAlive || n.Head.Alpha <= 0) || freeze[4].IsAlive)
                throw new Exception("Freeze Frame should preview a combo together");
            if (hidden.Head.Alpha <= 0 || hidden.Ring.Alpha != 0 || visible.Ring.Alpha != 0 ||
                grow.Ring.Alpha != 0 || deflate.Ring.Alpha != 0 || grow.Diameter >= grow.Width || deflate.Diameter <= deflate.Width)
                throw new Exception($"Visibility and sizes: HD {hidden.Head.Alpha}/{hidden.Ring.Alpha}, GR {grow.Diameter}, DF {deflate.Diameter}");
        }, 550);
        Scheduler.AddDelayed(() =>
        {
            if (hidden.Head.Alpha != 0 || visible.Head.Alpha is < .95f or > 1 || hidden.Judged ||
                !hidden.Accepts(Time.Current) || grow.Diameter > grow.Width || deflate.Diameter < deflate.Width)
                throw new Exception("Hidden should preserve input windows and its approach-only option");
            if (rhythm[0].Core.Colour.Equals(rhythm[1].Core.Colour) || !rhythm[0].Core.Colour.Equals(rhythm[2].Core.Colour))
                throw new Exception("Synesthesia must distinguish beats from half beats");
            if (practice.Ring.Alpha != 0 || practice.Head.Alpha <= 0 || practice.Diameter >= practice.Width)
                throw new Exception("Beat practice targets should expand without rings");
        }, 1130);
        Scheduler.AddDelayed(() =>
        {
            if (Math.Abs(grow.Diameter - grow.Width) > .01 || Math.Abs(deflate.Diameter - deflate.Width) > .01)
                throw new Exception("Scale mods must return to the regular hit size");
            Console.WriteLine("PASS visibility mods, Freeze Frame, rhythm colours, beat practice and size at the beat");
        }, 1260);
    }
}
