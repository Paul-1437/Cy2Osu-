using osu.Framework.Input;
using osu.Framework.Input.StateChanges;
using osu.Framework.Testing.Input;
using osu.Game.Beatmaps;
using osu.Game.Beatmaps.ControlPoints;
using osu.Game.Rulesets.Cy2Osu;
using osu.Game.Rulesets.Scoring;
using osu.Game.Scoring;
using osuTK;

partial class Smoke
{
    private void checkTouch()
    {
        var input = new ManualInputManager();
        Add(input);
        var map = new Beatmap<Pulse>();
        var stage = new ReplayStage(map, []);
        var field = (Field)stage.Playfield;
        var score = new Score();
        var recorder = stage.Record(score);
        recorder.ScreenSpaceToGamefield = field.ToLocalSpace;
        input.Add(recorder);
        input.Add(field);

        TestTarget add(float lane, int delay, int duration = 0, bool chain = false)
        {
            double start = Time.Current + delay;
            var pulse = new Pulse { StartTime = start, Duration = duration, Lane = lane, Height = field.Path.At(start), Chain = chain };
            pulse.ApplyDefaults(new ControlPointInfo(), new BeatmapDifficulty());
            var target = new TestTarget(pulse);
            field.Add(target);
            return target;
        }

        var left = add(.2f, 400, 400);
        var right = add(.8f, 400, 400);
        var tap = add(.5f, 400);
        var direct = add(.35f, 1300, chain: true);
        var swipe = add(.65f, 1600, chain: true);
        var rest = add(.7f, 2100, chain: true);
        Touch point(TouchSource id, Vector2 p) => new(id, field.ToScreenSpace(p));
        Touch one(Vector2 p) => point(TouchSource.Touch1, p);
        Scheduler.AddDelayed(() => input.BeginTouch(one(field.DrawSize * .9f)), 330);
        Scheduler.AddDelayed(() => input.EndTouch(one(field.DrawSize * .9f)), 360);
        Scheduler.AddDelayed(() =>
        {
            if (left.IsHolding || right.IsHolding || tap.Judged) throw new Exception("Off-note touch hit a note");
            input.BeginTouch(one(right.Position));
            input.BeginTouch(point(TouchSource.Touch2, left.Position));
            input.BeginTouch(point(TouchSource.Touch3, tap.Position));
        }, 400);
        Scheduler.AddDelayed(() =>
        {
            if (!left.IsHolding || !right.IsHolding || tap.Result.Type != HitResult.Perfect)
                throw new Exception($"Touch chord failed {left.IsHolding} {right.IsHolding} {tap.Result.Type}");
            input.EndTouch(one(right.Position));
            input.EndTouch(point(TouchSource.Touch3, tap.Position));
        }, 500);
        Scheduler.AddDelayed(() =>
        {
            if (!left.IsHolding || right.Result.Type != HitResult.Miss) throw new Exception("Wrong touch released");
        }, 600);
        Scheduler.AddDelayed(() =>
        {
            if (left.Result.Type != HitResult.Perfect) throw new Exception("Touch hold did not complete");
            input.EndTouch(point(TouchSource.Touch2, left.Position));
            input.BeginTouch(one(new Vector2(20, 18)));
        }, 900);
        Scheduler.AddDelayed(() => input.EndTouch(one(new Vector2(20, 18))), 950);
        Scheduler.AddDelayed(() => input.BeginTouch(one(direct.Position)), 1210);
        Scheduler.AddDelayed(() =>
        {
            if (!field.CatchChains || direct.Result.Type != HitResult.Perfect) throw new Exception("Direct contact should catch immediately");
            input.EndTouch(one(direct.Position));
        }, 1250);
        Scheduler.AddDelayed(() => input.BeginTouch(one(swipe.Position - new Vector2(100, 0))), 1500);
        Scheduler.AddDelayed(() => input.MoveTouchTo(one(swipe.Position + new Vector2(100, 0))), 1530);
        Scheduler.AddDelayed(() =>
        {
            if (swipe.Result.Type != HitResult.Perfect) throw new Exception("Swipe skipped a yellow note");
            if (rest.Judged) throw new Exception("A distant link was caught too early");
            input.MoveTouchTo(one(rest.Position));
        }, 1750);
        Scheduler.AddDelayed(() =>
        {
            if (rest.Judged) throw new Exception("Touch must wait for the timing window");
        }, 1860);
        Scheduler.AddDelayed(() =>
        {
            if (rest.Result.Type != HitResult.Perfect) throw new Exception("Resting finger failed to catch");
            input.EndTouch(one(rest.Position));
        }, 2040);
        Scheduler.AddDelayed(() =>
        {
            var tmp = Directory.CreateTempSubdirectory("cy2-touch-");
            try
            {
                var entry = LocalReplays.Save(map, [], score.Replay, tmp.FullName);
                var replay = LocalReplays.Read(entry.FileName);
                var frames = replay.Frames.Cast<ActionFrame>().ToArray();
                if (frames.Max(f => f.Touches.Length) != 3 || frames[^1].Touches.Length != 0 ||
                    frames.Length != score.Replay.Frames.Count || !frames.Zip(score.Replay.Frames).All(p => p.First.IsEquivalentTo(p.Second)))
                    throw new Exception("Touch replay lost a contact");
                var handler = new Cy2ReplayInput(replay, () => new Vector2(800, 600)) { GamefieldToScreenSpace = v => v };
                var inputs = new List<IInput>();
                foreach (var frame in frames)
                {
                    inputs.Clear();
                    handler.SetFrameFromTime(frame.Time);
                    handler.CollectPendingInputs(inputs);
                    if (frame.Touches.Length == 3) break;
                }
                var touches = inputs.OfType<TouchInput>().SelectMany(t => t.Touches).ToArray();
                if (touches.Length != 3 || Math.Abs(touches.Single(t => t.Source == TouchSource.Touch1).Position.X - 640) > 1)
                    throw new Exception($"Resized touch replay failed: {touches.Length}");
                Console.WriteLine("PASS touch chords, holds, early release, mode switch, direct, swept and resting catches, resized touch replay");
            }
            finally { tmp.Delete(true); }
        }, 2200);
    }
}
