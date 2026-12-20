using osu.Framework.Graphics.Containers;
using osu.Game.Beatmaps;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Database;
using osu.Game.Localisation;
using osu.Game.Overlays.Dialog;
using osu.Game.Overlays.Settings;
using osu.Game.Overlays.Settings.Sections.Maintenance;
using osu.Game.Replays;
using osu.Game.Rulesets.Cy2Osu;
using osu.Game.Scoring;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;

static class ReplayLibraryTests
{
    internal static void Run()
    {
        var tmp = Directory.CreateTempSubdirectory("cy2-library-");
        try
        {
            var original = Path.Combine(tmp.FullName, "old");
            var target = Path.Combine(tmp.FullName, "custom osu! folder", "Cy2Osu", "Replays");
            var rules = new Cy2Ruleset();
            var dt = new Cy2ModDoubleTime { SpeedChange = { Value = 1.25 } };
            var working = GameplayMods.Map();
            var map = working.GetPlayableBeatmap(rules.RulesetInfo, [dt]);
            map.BeatmapInfo.MD5Hash = "test-chart";
            var input = new Replay();
            input.Frames.Add(new ActionFrame { Time = 3, Keys = [Button.One] });
            var first = LocalReplays.Save(map, [dt], input, original);
            var bytes = File.ReadAllBytes(first.FileName);
            LocalReplays.Migrate(original, target);
            LocalReplays.Migrate(original, target);
            var copied = LocalReplays.List(target).Single();
            if (File.Exists(first.FileName) || !File.ReadAllBytes(copied.FileName).SequenceEqual(bytes))
                throw new Exception("Migration changed or lost the input stream");
            File.WriteAllBytes(first.FileName, [1, 2, 3]);
            LocalReplays.Migrate(original, target);
            if (!File.Exists(first.FileName) || !File.ReadAllBytes(copied.FileName).SequenceEqual(bytes))
                throw new Exception("Migration overwrote a conflicting recording");
            var info = new ScoreInfo(map.BeatmapInfo, rules.RulesetInfo)
            {
                Date = DateTimeOffset.UtcNow.AddMinutes(-2), TotalScore = 875432, Accuracy = .9845, MaxCombo = 130, Mods = [dt]
            };
            var meta = ReplayDetails.From(info);
            copied.WriteDetails(meta);
            input.Frames.Add(new ActionFrame { Time = 4 });
            var second = LocalReplays.Save(map, [dt], input, target);
            second.WriteDetails(meta with { Date = DateTimeOffset.UtcNow, Score = 900000 });
            var rows = LocalReplays.List(target);
            if (rows.Length != 2 || rows[0].Details.Score != 900000 || rows[1].Details != meta || meta.Mods != "DT")
                throw new Exception("Browser metadata or sort order");
            var restored = rows[1].Details.Restore(map.BeatmapInfo, rules.RulesetInfo);
            if (restored.Mods.Single() is not Cy2ModDoubleTime speed || speed.SpeedChange.Value != 1.25 ||
                !LocalReplays.Matches(rows[1], map, restored.Mods)) throw new Exception("Lost mod configuration");
            var replay = LocalReplays.Read(rows[1].FileName);
            using var loader = new ReplayPlayerLoader(new Score { ScoreInfo = restored, Replay = replay });
            if (replay.Frames.Count != 1 || replay.Frames[0].Time != 3) throw new Exception("Wrong recording selected");
            using var results = new SoloResultsScreen(info);
            using var flow = new FillFlowContainer();
            var native = new ReplayDownloadButton(info);
            flow.Add(native);
            ReplayControls.InstallButtons(results, copied, native, flow);
            var buttons = flow.Children.OfType<RoundedButton>().ToArray();
            if (buttons.Length != 2 || buttons[0].Text.ToString() != "Watch Replay" || native.Alpha != 0)
                throw new Exception("Missing Watch Replay button");
            results.SelectedScore.Value = new ScoreInfo();
            if (buttons.Any(b => b.Alpha != 0) || native.Alpha != 1) throw new Exception("Wrong score's replay offered");
            ReplayEntry selected = null;
            using var browser = new ReplayList(() => LocalReplays.List(target), e => selected = e);
            browser.Refresh();
            void click(string text, int row = 0) => browser.Children.OfType<RoundedButton>()
                .Where(b => b.Text.ToString() == text).ElementAt(row).Action();
            click("Watch", 1);
            if (selected != rows[1]) throw new Exception("Browser selected wrong recording");
            click("Delete", 1);
            click("Cancel");
            if (!File.Exists(copied.FileName)) throw new Exception("Cancelled delete removed a recording");
            click("Delete", 1);
            click("Delete file");
            if (File.Exists(copied.MetadataPath) || LocalReplays.List(target).Single().FileName != second.FileName)
                throw new Exception("Deleted wrong file or left stale metadata");
            for (int i = 1; i <= 5; i++)
                LocalReplays.Save(map, [dt], input, target).WriteDetails(meta with { Date = meta.Date.AddDays(i) });
            click("Refresh");
            click("Next");
            click("Watch");
            if (selected.FileName != second.FileName) throw new Exception("Browser pagination");
            click("Previous");
            var old = copied with { Details = meta with { ScoreId = Guid.Empty } };
            var other = new ScoreInfo(map.BeatmapInfo, new osu.Game.Rulesets.Osu.OsuRuleset().RulesetInfo)
                { Date = info.Date, TotalScore = info.TotalScore, Accuracy = info.Accuracy, MaxCombo = info.MaxCombo };
            var pending = info.DeepClone();
            pending.DeletePending = true;
            var outside = info.DeepClone();
            outside.Date = info.Date.AddSeconds(3);
            if (ReplayBrowser.Candidates(new[] { other, pending, outside, info }.AsQueryable(), old).Single() != info)
                throw new Exception("Wrong legacy replay candidate");
            using (var realm = Realms.Realm.GetInstance(new Realms.InMemoryConfiguration(Path.Combine(tmp.FullName, "scores.realm"))))
            {
                if (ReplayBrowser.Candidates(realm.All<ScoreInfo>(), old).Any())
                    throw new Exception("Unexpected matches in empty Realm");
                var saved = meta.Restore(new BeatmapInfo { MD5Hash = meta.Hash }, new Cy2Ruleset().RulesetInfo);
                realm.Write(() => realm.Add(saved));
                if (ReplayBrowser.Candidates(realm.All<ScoreInfo>(), old).Detach().Single().ID != saved.ID)
                    throw new Exception("Missing older score in Realm");
            }
            Console.WriteLine("PASS older replay lookup across rulesets and pending deletions");

            var raw = LocalReplays.Save(map, [dt], input, target);
            var timing = Path.ChangeExtension(second.FileName, ".timing.json");
            var keep = Path.Combine(Path.GetDirectoryName(raw.FileName), "keep.json");
            File.WriteAllText(keep, "{}");
            File.WriteAllText(timing, "[]");
            using var button = new SettingsButtonV2 { Action = () => { } };
            bool empty = false;
            int clears = 0;
            void clear() { clears++; LocalReplays.DeleteAll(target, original); }
            void attempt(bool cancel)
            {
                using var dialog = new MassDeleteConfirmationDialog(() => button.Enabled.Value = false,
                    DeleteConfirmationContentStrings.Scores);
                ReplayMaintenance.Attach(dialog, button, () => empty, clear);
                ReplayMaintenance.Attach(dialog, button, () => empty, clear);
                if (!dialog.BodyText.ToString().Contains("Cy2Osu!")) throw new Exception("Missing recording warning");
                if (cancel) dialog.Buttons.OfType<PopupDialogCancelButton>().Single().Action();
                else dialog.Buttons.OfType<PopupDialogDangerousButton>().Single().Action();
                if (button.Enabled.Value != cancel || clears != 0) throw new Exception("Premature replay cleanup");
                button.Enabled.Value = true;
            }
            attempt(true);
            attempt(false);
            if (clears != 0 || LocalReplays.List(target).Length != 7) throw new Exception("Failed delete removed recordings");
            empty = true;
            attempt(false);
            button.Enabled.Value = false;
            button.Enabled.Value = true;
            if (clears != 1 || LocalReplays.List(target).Length != 0 || File.Exists(first.FileName) ||
                File.Exists(second.MetadataPath) || File.Exists(timing) || !File.Exists(keep))
                throw new Exception("Maintenance cleanup left files or removed unrelated data");
            Console.WriteLine("PASS Maintenance confirmation, cancellation, incomplete deletion, legacy and timing cleanup");
            Console.WriteLine("PASS browser pagination, Watch, Cancel and confirmed deletion");
            Console.WriteLine("PASS custom folder migration, byte verification, conflicts, metadata, direct selection, native loader, results buttons and deletion");
        }
        finally { tmp.Delete(true); }
    }
}
