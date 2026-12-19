using osu.Framework.Input.StateChanges;
using osu.Game.Beatmaps;
using osu.Game.Replays;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Replays;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

public class Cy2ModAutoplay : ModAutoplay
{
    public override ModReplayData CreateReplayData(IBeatmap beatmap, IReadOnlyList<Mod> mods)
        => new(new Performance(beatmap).Generate(), new ModCreatedUser { Username = "Cy2" });
}

public sealed class Cy2ModCinema : ModCinema<Pulse>
{
    public override ModReplayData CreateReplayData(IBeatmap beatmap, IReadOnlyList<Mod> mods)
        => new Cy2ModAutoplay().CreateReplayData(beatmap, mods);
}

// Autoplay and Cinema store the full set of held actions and a normalised X coordinate.
// Stage supplies a fixed Y for Scan. These frames cannot reproduce a player's Aim cursor.
public class ActionFrame : ReplayFrame
{
    public List<Button> Keys = [];
    public float Lane = .5f;
    public override bool IsEquivalentTo(ReplayFrame other) => other is ActionFrame f &&
        Time == f.Time && Lane == f.Lane && Keys.SequenceEqual(f.Keys);
}

public class Performance(IBeatmap map) : AutoGenerator<ActionFrame>(map)
{
    protected override void GenerateFrames()
    {
        var releases = new SortedDictionary<double, List<Button>>();
        var down = new List<Button>();
        float lane = .5f;
        void snapshot(double time) => Frames.Add(new ActionFrame { Time = time, Keys = [..down], Lane = lane });
        void releaseThrough(double time)
        {
            while (releases.Count > 0 && releases.First().Key <= time)
            {
                var release = releases.First();
                foreach (var key in release.Value) down.Remove(key);
                releases.Remove(release.Key);
                snapshot(release.Key);
            }
        }

        var notes = Beatmap.HitObjects.Cast<Pulse>();
        snapshot((notes.FirstOrDefault()?.StartTime ?? 0) - 1000);
        foreach (var group in notes.GroupBy(n => n.StartTime))
        {
            // Emit releases before presses at the same time so a reused key produces a new hit.
            releaseThrough(group.Key);
            foreach (var n in group.OrderBy(n => n.Lane))
            {
                lane = n.Lane;
                // Moving the strip to this lane catches the link without a key press.
                if (n.Chain) continue;
                // Sustained keys may outlive several new chords.
                var key = Button.One;
                while (key is >= Button.ChangeMode and <= Button.MoveRightAlt || down.Contains(key)) key++;
                down.Add(key);
                double end = n.Duration > 0 ? n.EndTime : n.StartTime + .5;
                if (!releases.TryGetValue(end, out var keys)) releases[end] = keys = [];
                keys.Add(key);
            }
            snapshot(group.Key);
        }
        releaseThrough(double.PositiveInfinity);
    }
}

public class AutoInput(Replay replay, Func<float, Vector2> position) : FramedReplayInputHandler<ActionFrame>(replay)
{
    protected override bool IsImportant(ActionFrame frame) => true;
    protected override void CollectReplayInputs(List<IInput> inputs)
    {
        inputs.Add(new MousePositionAbsoluteInput { Position = GamefieldToScreenSpace(position(CurrentFrame?.Lane ?? .5f)) });
        inputs.Add(new ReplayState<Button> { PressedActions = CurrentFrame?.Keys ?? [] });
    }
}
