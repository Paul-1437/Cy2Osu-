using osu.Framework.Input.StateChanges;
using osu.Framework.Testing.Input;
using osu.Game.Beatmaps;
using osu.Game.Input.Handlers;
using osu.Game.Rulesets.Cy2Osu;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;
using osuTK;
using osuTK.Input;

partial class ReplayStage(IBeatmap map, Mod[] mods) : Stage(new Cy2Ruleset(), map, mods)
{
    public bool ModeKey(bool repeat = false)
    {
        var state = new osu.Framework.Input.States.InputState();
        state.Keyboard.Keys.SetPressed(Key.M, true);
        return OnKeyDown(new osu.Framework.Input.Events.KeyDownEvent(state, Key.M, repeat));
    }

    public bool ModeTouch(Vector2 position) => OnTouchDown(new osu.Framework.Input.Events.TouchDownEvent(
        new osu.Framework.Input.States.InputState(), new osu.Framework.Input.Touch(osu.Framework.Input.TouchSource.Touch1, position)));

    public Cy2Recorder Record(Score score) => (Cy2Recorder)CreateReplayRecorder(score);
    public Cy2ReplayInput Attach(Score score) => (Cy2ReplayInput)CreateReplayInputHandler(score.Replay);
}

partial class Smoke
{
    [osu.Framework.Allocation.Cached(typeof(osu.Game.Online.Spectator.SpectatorClient))]
    private readonly osu.Game.Tests.Visual.Spectator.TestSpectatorClient spectator = new();
    [osu.Framework.Allocation.Cached] private readonly osu.Game.Configuration.SessionStatics session = new();

    private void checkLocalReplay()
    {
        var autoplay = new ReplayStage(new Beatmap<Pulse>(), [new Cy2ModAutoplay()]);
        autoplay.Attach(new Score());
        var autoField = (Field)autoplay.Playfield;
        Add(autoField);
        var link = new Pulse { Chain = true, Lane = .8f, StartTime = Time.Current + 500, Duration = 0 };
        link.Height = autoField.Path.At(link.StartTime);
        link.ApplyDefaults(new osu.Game.Beatmaps.ControlPoints.ControlPointInfo(), new BeatmapDifficulty());
        var target = new TestTarget(link);
        autoField.Add(target);
        Scheduler.AddDelayed(() =>
        {
            if (autoField.CatchChains || !autoplay.ModeKey() || !autoField.CatchChains ||
                !autoplay.ModeKey() || autoField.CatchChains) throw new Exception("Autoplay M switch failed");
        }, 100);
        Scheduler.AddDelayed(() =>
        {
            if (target.Result.Type != osu.Game.Rulesets.Scoring.HitResult.Perfect ||
                !autoplay.ModeTouch(autoField.ToScreenSpace(new Vector2(15, 15))) || !autoField.CatchChains)
                throw new Exception("Autoplay switch interrupted a link or missed the touch shortcut");
            Console.WriteLine("PASS autoplay M and touch switching with perfect links in Cy2");
        }, 550);
        var preview = new ReplayList(() => [new ReplayEntry("example.cy2r",
            new ReplayDetails("test", "Local recording", "Hard", DateTimeOffset.UtcNow, 800000, .954, 213, "HR DT", "[]", Guid.Empty))], _ => { });
        preview.Refresh();
        Add(preview);
        Scheduler.AddDelayed(() =>
        {
            if (preview.Children.OfType<osu.Game.Graphics.UserInterfaceV2.RoundedButton>().Count(b => b.IsLoaded && b.DrawWidth > 0) != 3)
                throw new Exception("Replay browser buttons did not load");
            preview.Expire();
            Console.WriteLine("PASS browser row loaded in the headless game");
        }, 150);
        var input = new ManualInputManager();
        var score = new Score();
        var map = GameplayMods.Map().GetPlayableBeatmap(new Cy2Ruleset().RulesetInfo, []);
        map.BeatmapInfo.MD5Hash = "example";
        var dt = new Cy2ModDoubleTime { SpeedChange = { Value = 1.25 } };
        var source = new ReplayStage(map, [dt]);
        source.Playfield.RelativeSizeAxes = osu.Framework.Graphics.Axes.None;
        source.Playfield.Size = new Vector2(800, 600);
        var recorder = source.Record(score);
        recorder.ScreenSpaceToGamefield = v => v;
        Add(input);
        input.Add(new TestBindings { Child = recorder });
        Scheduler.AddDelayed(() =>
        {
            input.MoveMouseTo(new Vector2(200, 450));
            input.PressKey(Key.Z);
        }, 80);
        Scheduler.AddDelayed(() =>
        {
            input.ReleaseKey(Key.Z);
            input.Key(Key.M);
            input.Key(Key.M);
            input.PressKey(Key.D);
            input.PressKey(Key.F);
            input.PressKey(Key.A);
        }, 130);
        Scheduler.AddDelayed(() => input.ReleaseKey(Key.D), 170);
        Scheduler.AddDelayed(() =>
        {
            input.ReleaseKey(Key.A);
            input.ReleaseKey(Key.F);
        }, 220);
        Scheduler.AddDelayed(() =>
        {
            recorder.Expire();
            var frames = score.Replay.Frames.Cast<ActionFrame>().ToArray();
            if (!frames.Any(f => f.Keys.Contains(Button.MoveLeft)) ||
                frames.Count(f => f.Keys.Contains(Button.ChangeMode)) != 2 ||
                !frames.Any(f => f.Keys.SequenceEqual([Button.One, Button.Two, (Button)osu.Framework.Input.Bindings.InputKey.A])) ||
                !frames.Any(f => f.Keys.Contains(Button.Two) && !f.Keys.Contains(Button.One)) ||
                frames[^1].Keys.Count != 0 || frames[^1].Lane != .25f || frames[^1].Y != .75f)
                throw new Exception("Recorder lost input edges or cursor position");

            var path = Directory.CreateTempSubdirectory("cy2-replay-");
            try
            {
                var lr = new Cy2ModLocalReplay { ReplayDirectory = path.FullName };
                Mod[] mods = [lr, dt.DeepClone()];
                LocalReplays.Save(map, [dt], score.Replay, path.FullName);
                LocalReplays.Save(map, mods, score.Replay, path.FullName);
                var playback = lr.CreateScoreFromReplayData(map, mods);
                var replay = playback.Replay;
                using var stage = new ReplayStage(map, mods);
                stage.Playfield.RelativeSizeAxes = osu.Framework.Graphics.Axes.None;
                stage.Playfield.Size = new Vector2(1600, 900);
                if (replay.Frames.Count != frames.Length || !frames.Zip(replay.Frames).All(pair => pair.First.IsEquivalentTo(pair.Second)) ||
                    LocalReplays.Load(map, mods, 2, path.FullName) is not UnavailableReplay ||
                    LocalReplays.Load(map, [new Cy2ModDoubleTime()], 1, path.FullName) is not UnavailableReplay)
                    throw new Exception("Local recording or settings mismatch");
                var handler = stage.Attach(playback);
                if (((Field)stage.Playfield).CatchChains) throw new Exception("New replays must start in Cy2");
                var legacyFile = Path.Combine(path.FullName, "legacy.cy2r");
                File.Copy(LocalReplays.List(path.FullName).Single().FileName, legacyFile);
                using (var file = File.OpenWrite(legacyFile)) { file.Position = 3; file.WriteByte(1); }
                using var oldStage = new ReplayStage(map, mods);
                oldStage.Attach(new Score { Replay = LocalReplays.Read(legacyFile) });
                var old = (Field)oldStage.Playfield;
                if (!old.CatchChains) throw new Exception("Old recordings should begin in Cy2catch");
                foreach (bool catchMode in new[] { false, false, true })
                {
                    var state = new osu.Framework.Input.States.InputState();
                    old.OnPressed(new osu.Framework.Input.Events.KeyBindingPressEvent<Button>(state, Button.ChangeMode));
                    old.OnReleased(new osu.Framework.Input.Events.KeyBindingReleaseEvent<Button>(state, Button.ChangeMode));
                    if (old.CatchChains != catchMode) throw new Exception("Legacy Space sequence changed");
                }
                using var auto = new ReplayStage(map, [new Cy2ModAutoplay()]);
                auto.Attach(score);
                if (((Field)auto.Playfield).CatchChains) throw new Exception("Autoplay must start in Cy2");
                if (!auto.ModeKey() || !((Field)auto.Playfield).CatchChains || auto.ModeKey(true) ||
                    !auto.ModeKey() || ((Field)auto.Playfield).CatchChains || stage.ModeKey())
                    throw new Exception("Live M should toggle only Autoplay and ignore repeats");
                Console.WriteLine("PASS Cy2 default, legacy recording switches and Autoplay in Cy2");
                handler.GamefieldToScreenSpace = v => v;
                foreach (var frame in frames)
                {
                    handler.SetFrameFromTime(frame.Time);
                    var inputs = new List<IInput>();
                    handler.CollectPendingInputs(inputs);
                    if (!inputs.OfType<ReplayInputHandler.ReplayState<Button>>().Single().PressedActions.SequenceEqual(frame.Keys) ||
                        inputs.OfType<MousePositionAbsoluteInput>().Single().Position != new Vector2(1600 * frame.Lane, 900 * frame.Y))
                        throw new Exception("Playback input differs from recorded input");
                }
                LocalReplays.Save(map, [dt], score.Replay, path.FullName);
                lr.Recording.Value = 2;
                if (lr.CreateReplayData(map, mods).Replay.Frames.Count != frames.Length)
                    throw new Exception("Older replay selection failed");
                LocalReplays.Save(map, [], score.Replay, path.FullName);
                if (LocalReplays.Load(map, [lr], 1, path.FullName).Frames.Count != frames.Length)
                    throw new Exception("Unmodified replay failed to reload");
                map.BeatmapInfo.MD5Hash = "other";
                if (LocalReplays.Load(map, mods, 1, path.FullName) is not UnavailableReplay)
                    throw new Exception("Wrong difficulty selected");
                Console.WriteLine("PASS recorded and reloaded player inputs, chords, releases, steering, M, resized cursor and mod matching");
            }
            finally { source.Dispose(); path.Delete(true); }
        }, 300);
    }
}
