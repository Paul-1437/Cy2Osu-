using System.Runtime.CompilerServices;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osu.Game.Screens.Ranking.Statistics;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

// A hold is judged at release. Keep the signed press offset separately so the
// timing graph never treats a hold tail or an automatic link as player input.
internal readonly record struct TimingSample(int Index, double Offset, HitResult Grade, double Rate);

internal static class TimingDistribution
{
    private static readonly ConditionalWeakTable<ScoreInfo, TimingSample[]> samples = new();

    internal static void Attach(ScoreInfo score, TimingSample[] values)
    {
        if (values != null) samples.AddOrUpdate(score, values);
    }

    internal static TimingSample[] For(ScoreInfo score) => samples.TryGetValue(score, out var values) ? values : null;

    internal static StatisticItem[] Create(ScoreInfo score, IBeatmap map)
    {
        var events = new List<HitEvent>();
        if (For(score) is { } recorded)
        {
            foreach (var sample in recorded)
            {
                if ((uint)sample.Index >= map.HitObjects.Count || map.HitObjects[sample.Index] is not Pulse pulse) continue;
                add(pulse, sample.Offset, sample.Grade, sample.Rate);
            }
        }
        else
        {
            // Ordinary taps have usable native offsets even without the local recording.
            foreach (var hit in score.HitEvents)
                if (hit.HitObject is Pulse { Duration: 0, Chain: false } pulse)
                    add(pulse, hit.TimeOffset, hit.Result, hit.GameplayRate ?? 1);
        }

        if (events.Count == 0) return [];
        return [new StatisticItem("Timing Distribution", () => new FillFlowContainer
        {
            RelativeSizeAxes = Axes.X, AutoSizeAxes = Axes.Y, Direction = FillDirection.Vertical,
            Spacing = new Vector2(15),
            Children =
            [
                new HitEventTimingDistributionGraph(events) { RelativeSizeAxes = Axes.X, Height = 150 },
                new SimpleStatisticTable(1, [new AverageHitError(events), new UnstableRate(events)])
            ]
        }, false, false)];

        void add(Pulse pulse, double offset, HitResult grade, double rate)
        {
            if (!double.IsFinite(offset) || !double.IsFinite(rate) || rate <= 0) return;
            // Use standard's colour bands on the graph only. Score grades stay unchanged.
            var colourGrade = grade switch
            {
                HitResult.Perfect => HitResult.Great,
                HitResult.Good => HitResult.Ok,
                HitResult.Meh => HitResult.Meh,
                _ => HitResult.None
            };
            if (colourGrade != HitResult.None)
                events.Add(new HitEvent(offset, rate, colourGrade, pulse, null, null));
        }
    }
}
