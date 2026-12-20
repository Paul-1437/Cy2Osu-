using osu.Framework.Graphics;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Cy2Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking.Statistics;

partial class Smoke
{
    private void checkTimingDistribution()
    {
        var play = new TestField();
        Add(play);
        var chart = new Beatmap<Pulse>();
        var rules = new Cy2Ruleset();
        TestTarget note(float lane, double delay, double duration = 0, bool chain = false)
        {
            var pulse = new Pulse { Lane = lane, StartTime = Time.Current + delay, Duration = duration, Chain = chain };
            pulse.Height = play.Path.At(pulse.StartTime);
            pulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            chart.HitObjects.Add(pulse);
            var target = new TestTarget(pulse);
            play.Add(target);
            return target;
        }

        var tap = note(.2f, 300);
        var hold = note(.4f, 400, 300);
        var missed = note(.6f, 500);
        var link = note(.9f, 550, chain: true);
        Scheduler.AddDelayed(() => tap.Press(Button.One), 280);
        Scheduler.AddDelayed(() => hold.Press(Button.Two), 430);
        Drawable content = null;
        Scheduler.AddDelayed(() =>
        {
            var samples = play.Timings(chart.HitObjects);
            if (samples.Length != 2 || samples[0].Offset != -20 || samples[1].Offset != 30 ||
                !hold.IsHit || missed.Result.Type != HitResult.Miss || !link.Judged)
                throw new Exception("Timing samples: " + string.Join(", ", samples));
            var info = new ScoreInfo(chart.BeatmapInfo, rules.RulesetInfo);
            if (rules.CreateStatisticsForScore(info, chart).Length != 0)
                throw new Exception("Empty score should not show invented timing");
            TimingDistribution.Attach(info, samples);
            var folder = Directory.CreateTempSubdirectory("cy2-timing-");
            try
            {
                var path = Path.Combine(folder.FullName, new string('A', 64));
                Directory.CreateDirectory(path);
                var entry = new ReplayEntry(Path.Combine(path, "attempt.cy2r"), null);
                File.WriteAllBytes(entry.FileName, []);
                entry.WriteDetails(ReplayDetails.From(info), TimingDistribution.For(info));
                var restored = new ScoreInfo(chart.BeatmapInfo, rules.RulesetInfo);
                TimingDistribution.Attach(restored, LocalReplays.List(folder.FullName).Single().ReadTimings());
                var item = rules.CreateStatisticsForScore(restored, chart).Single();
                if (item.Name.ToString() != "Timing Distribution" || item.RequiresHitEvents)
                    throw new Exception("Missing local timing panel");
                content = item.CreateContent();
                Add(content);
                entry.Delete();
                if (Directory.EnumerateFiles(path).Any()) throw new Exception("Deleted replay left behind timing samples");
            }
            finally { folder.Delete(true); }
        }, 800);

        Scheduler.AddDelayed(() =>
        {
            var graph = content.ChildrenOfType<HitEventTimingDistributionGraph>().Single();
            var mean = content.ChildrenOfType<AverageHitError>().Single().Value;
            var rate = content.ChildrenOfType<UnstableRate>().Single().Value;
            if (!graph.IsLoaded || graph.DrawWidth <= 0 || mean != 5 || rate != 250)
                throw new Exception($"Expected 5 ms late and 250 UR, got {mean} / {rate}");
            Console.WriteLine("PASS native timing distribution, saved tap and hold press offsets, 5 ms late and 250 UR");
        }, 1150);
    }
}
