using osu.Game.Beatmaps;
using osu.Game.Rulesets.Difficulty;
using osu.Game.Rulesets.Difficulty.Preprocessing;
using osu.Game.Rulesets.Difficulty.Skills;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Scoring;
using osu.Game.Utils;

namespace osu.Game.Rulesets.Cy2Osu;

public sealed class Cy2DifficultyCalculator(IRulesetInfo info, IWorkingBeatmap map) : DifficultyCalculator(info, map)
{
    public override int Version => 20261224;
    protected override Mod[] DifficultyAdjustmentMods =>
        [new Cy2ModHalfTime(), new Cy2ModDoubleTime(), new Cy2ModEasy(), new Cy2ModHardRock(), new Cy2ModDifficultyAdjust(),
            new Cy2ModTargetPractice(), new Cy2ModDoubleLength(), new Cy2ModHalfLength(), new Cy2ModHoldOff()];

    protected override IEnumerable<DifficultyHitObject> CreateDifficultyHitObjects(IBeatmap beatmap, Mod[] mods)
    {
        double rate = ModUtils.CalculateRateWithMods(mods);
        var notes = beatmap.HitObjects;
        var objects = new List<DifficultyHitObject>(notes.Count);
        for (int i = 0; i < notes.Count; i++)
            objects.Add(new DifficultyHitObject(notes[i], notes[Math.Max(0, i - 1)], rate, objects, i));
        return objects;
    }

    protected override Skill[] CreateSkills(IBeatmap beatmap, Mod[] mods) => [new Tapping(mods)];

    protected override DifficultyAttributes CreateDifficultyAttributes(IBeatmap beatmap, Mod[] mods, Skill[] skills)
        => new(mods, skills[0].DifficultyValue()) { MaxCombo = beatmap.HitObjects.Count };

    // Both views share one rating since taps require no cursor travel.
    private sealed class Tapping(Mod[] mods) : Skill(mods)
    {
        private readonly PriorityQueue<double, double> releases = new();
        private readonly Queue<Pulse> recent = new();
        private double strain, peak, sumFourthPowers;
        private int count, chordIndex, continuingHolds;

        // Count shared preview time in chart milliseconds. Playback rate already
        // affects reading time below. Ignore partners at the same timestamp so
        // a chord gets the same rating regardless of its internal ordering.
        private double readingMultiplier(Pulse note)
        {
            double preview = note.Appearance.Approach;
            double overlap = 0, nearby = 0;
            foreach (var other in recent)
            {
                double gap = note.StartTime - other.StartTime;
                if (gap <= 0 || gap >= preview) continue;

                double shared = 1 - gap / preview;
                overlap += shared;
                double dx = (note.Lane - other.Lane) * NoteLayout.Width;
                double dy = (note.Height - other.Height) * NoteLayout.Height;
                double distance = Math.Sqrt(dx * dx + dy * dy) / note.Diameter;
                nearby += shared * Math.Clamp(2 - distance, 0, 1);
            }

            // Three evenly spaced earlier taps in a normal preview contribute
            // .75 + .50 + .25. Keep this baseline unchanged and cap dense bursts.
            double crowding = Math.Max(0, overlap - 1.5);
            return 1 + Math.Min(.08, .01 * crowding + .015 * Math.Min(crowding, nearby));
        }

        protected override double ProcessInternal(DifficultyHitObject current)
        {
            var note = (Pulse)current.BaseObject;
            if (chordIndex == 0)
            {
                while (releases.TryPeek(out double end, out _) && end <= current.StartTime)
                    releases.Dequeue();
                continuingHolds = releases.Count;
                strain *= Math.Exp(-current.DeltaTime / 700);
            }

            // Simultaneous presses share a timing decision. Continuing holds occupy fingers.
            double effort = (1 + .08 * Math.Min(4, continuingHolds)) / Math.Pow(note.ChordSize, .35);
            if (current.EndTime > current.StartTime)
            {
                effort *= 1.12;
                releases.Enqueue(current.EndTime, current.EndTime);
            }

            // Use real time at the selected playback speed for reading and precision.
            double perfect = note.HitWindows.WindowFor(HitResult.Perfect);
            effort *= Math.Pow(30 * current.ClockRate / perfect, .14);
            effort *= Math.Pow(NoteAppearance.Normal.Approach * current.ClockRate / note.Appearance.Approach, .12);
            effort *= Math.Pow(NoteAppearance.Normal.Diameter / note.Diameter, .12);

            effort *= readingMultiplier(note);
            // Trim between chords to give all partners the same lookback.
            recent.Enqueue(note);

            // Sample each chord once, independent of the order of holds and taps.
            strain += effort;
            if (++chordIndex < note.ChordSize) return strain;
            chordIndex = 0;
            while (recent.Count > 16) recent.Dequeue();
            peak = Math.Max(peak, strain);
            sumFourthPowers += Math.Pow(strain, 4);
            count++;
            return strain;
        }

        // Keep a running power mean so timed difficulty can report every prefix cheaply.
        public override double DifficultyValue()
        {
            if (count == 0) return 0;
            double stars = .75 * (.85 * Math.Pow(sumFourthPowers / count, .25) + .15 * peak);
            // Stretch the portion above three stars while preserving easier ratings.
            return stars + .15 * Math.Max(0, stars - 3);
        }
    }
}
