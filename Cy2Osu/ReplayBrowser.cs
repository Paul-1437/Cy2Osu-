using osu.Framework.Allocation;
using osu.Framework.Graphics;
using osu.Framework.Graphics.Containers;
using osu.Framework.Graphics.Shapes;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Framework.Screens;
using osu.Framework.Testing;
using osu.Game.Beatmaps;
using osu.Game.Database;
using osu.Game.Overlays;
using osu.Game.Graphics;
using osu.Game.Graphics.Sprites;
using osu.Game.Graphics.UserInterfaceV2;
using osu.Game.Overlays.Settings;
using osu.Game.Scoring;
using osu.Game.Screens;
using osu.Game.Screens.Play;
using osu.Game.Screens.Ranking;
using osuTK;

namespace osu.Game.Rulesets.Cy2Osu;

internal sealed partial class ReplaySettings(Cy2Ruleset ruleset) : RulesetSettingsSubsection(ruleset)
{
    [BackgroundDependencyLoader(true)]
    private void load(OsuGame game, Storage storage, IDialogOverlay dialogs, ScoreManager scores)
    {
        if (game == null) return;
        LocalReplays.Configure(storage);
        if (dialogs is DialogOverlay overlay && scores != null)
            ReplayMaintenance.Observe(game, overlay, scores);
        Add(new SettingsButton { Text = "Browse local replays", Keywords = ["Cy2Osu", "recordings", "replay"], Action = () => ReplayControls.Browse(game) });
    }
}

internal static class ReplayControls
{
    internal static void Browse(OsuGame game) =>
        game.PerformFromScreen(screen => screen.Push(new ReplayBrowser()), []);

    // Scores opened again from the local leaderboard have no player ancestor.
    internal static void Observe(ScreenStack stack)
    {
        if (stack == null) return;
        stack.ScreenPushed -= onPush;
        stack.ScreenPushed += onPush;
    }

    private static void onPush(IScreen previous, IScreen next)
    {
        if (previous is Player || next is not SoloResultsScreen results ||
            results.Score?.Ruleset?.ShortName != Cy2Ruleset.Name) return;
        try
        {
            var entry = LocalReplays.List().FirstOrDefault(e => e.Details?.MatchesScore(results.Score) == true);
            if (entry != null) Attach(results, entry);
        }
        catch (Exception ex) { Logger.Error(ex, "Could not find the local recording."); }
    }

    internal static void Attach(ResultsScreen results, ReplayEntry entry)
    {
        try
        {
            if (entry.Details == null)
                entry.WriteDetails(ReplayDetails.From(results.Score), TimingDistribution.For(results.Score));
            else
                TimingDistribution.Attach(results.Score, entry.ReadTimings());
        }
        catch (Exception ex) { Logger.Error(ex, "Could not access Cy2Osu! score details."); }

        results.OnUpdate += install;
        void install(Drawable screen)
        {
            results.OnUpdate -= install;
            var native = results.ChildrenOfType<ReplayDownloadButton>().FirstOrDefault();
            if (native?.Parent is not FillFlowContainer flow) return;
            InstallButtons(results, entry, native, flow);
        }
    }

    internal static void InstallButtons(ResultsScreen results, ReplayEntry entry, ReplayDownloadButton native, FillFlowContainer flow)
    {
        var watch = Button("Watch Replay", 175, 30, "#087E79", null);
        watch.Action = () =>
        {
            if (!results.IsCurrentScreen()) return;
            var replay = LocalReplays.Read(entry.FileName);
            if (replay is UnavailableReplay) { watch.Text = "Cannot read replay"; return; }
            results.Push(new ReplayPlayerLoader(new Score { ScoreInfo = results.Score.DeepClone(), Replay = replay }));
        };
        var library = Button("Replays", 120, 30, "#505267", () => Browse(results.FindClosestParent<OsuGame>()));
        flow.Add(watch);
        flow.Add(library);
        flow.SetLayoutPosition(watch, -2);
        flow.SetLayoutPosition(library, -1);
        results.SelectedScore.BindValueChanged(change =>
        {
            bool own = change.NewValue?.ID == results.Score.ID;
            native.Alpha = own ? 0 : 1;
            watch.Alpha = own ? 1 : 0;
            library.Alpha = own ? 1 : 0;
        }, true);
    }

    internal static RoundedButton Button(string text, float width, float height, string colour, Action action) => new()
    {
        Size = new Vector2(width, height), Text = text, BackgroundColour = Colour4.FromHex(colour), Action = action
    };
}

internal sealed partial class ReplayBrowser : OsuScreen
{
    public override string Title => "Cy2Osu! Replays";
    private ReplayList body;
    private BeatmapManager maps;
    private ScoreManager scores;
    private RealmAccess database;
    private RulesetInfo rules;

    [BackgroundDependencyLoader]
    private void load(Storage storage, BeatmapManager beatmaps, ScoreManager scoreManager, IRulesetStore store, RealmAccess realm)
    {
        LocalReplays.Configure(storage);
        maps = beatmaps;
        scores = scoreManager;
        database = realm;
        rules = store.GetRuleset(Cy2Ruleset.Name).CreateInstance().RulesetInfo;
        body = new ReplayList(() => LocalReplays.List().Select(identify).ToArray(), play);
        AddInternal(new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.FromHex("#161621") });
        AddInternal(new Container
        {
            Anchor = Anchor.Centre, Origin = Anchor.Centre, RelativeSizeAxes = Axes.Both,
            Size = new Vector2(.92f, .78f), FillMode = FillMode.Fit, FillAspectRatio = 1020f / 580,
            Child = new DrawSizePreservingFillContainer { TargetDrawSize = new Vector2(1020, 580), Child = body }
        });
        body.Refresh();
    }

    // Version 1 stored inputs only. Recover metadata only when the score time
    // and the converted chart with its exact settings both agree.
    private ReplayEntry identify(ReplayEntry entry)
    {
        if (entry.Details != null && entry.Details.ScoreId != Guid.Empty) return entry;
        try
        {
            var candidates = database.Run(r => Candidates(r.All<ScoreInfo>(), entry).Detach());
            var matches = candidates.Where(candidate =>
            {
                var mods = candidate.Mods;
                var map = maps.GetWorkingBeatmap(candidate.BeatmapInfo).GetPlayableBeatmap(rules, mods);
                return LocalReplays.Matches(entry, map, mods);
            }).Take(2).ToArray();
            if (matches.Length != 1) return entry;
            var details = ReplayDetails.From(matches[0]);
            entry.WriteDetails(details);
            return entry with { Details = details };
        }
        catch (Exception ex) { Logger.Log($"Cy2Osu! could not match an older replay: {ex}"); return entry; }
    }

    internal static IEnumerable<ScoreInfo> Candidates(IQueryable<ScoreInfo> scores, ReplayEntry entry)
    {
        var start = entry.Date.AddSeconds(-10);
        var end = entry.Date.AddSeconds(2);
        // Realm predicates only support direct persisted properties on this client.
        return scores.Where(s => !s.DeletePending && s.Date >= start && s.Date <= end)
            .AsEnumerable().Where(s => s.Ruleset?.ShortName == Cy2Ruleset.Name &&
                s.BeatmapInfo != null && entry.Details?.MatchesScore(s) != false);
    }

    private void play(ReplayEntry entry)
    {
        try
        {
            var data = entry.Details;
            var hash = data.Hash;
            var info = maps.QueryBeatmap(b => b.MD5Hash == hash);
            if (info == null) { body.DrawPage("This difficulty is missing. Reinstall the original beatmap to watch."); return; }
            var working = maps.GetWorkingBeatmap(info);
            var id = data.ScoreId;
            var score = id == Guid.Empty ? null : scores.Query(s => s.ID == id && !s.DeletePending);
            if (score?.Ruleset?.ShortName != Cy2Ruleset.Name || score.BeatmapInfo?.MD5Hash != hash)
                score = data.Restore(info, rules);
            var mods = score.Mods;
            if (!LocalReplays.Matches(entry, working.GetPlayableBeatmap(rules, mods), mods))
            {
                body.DrawPage("This recording needs the original chart layout and mod settings.");
                return;
            }
            var replay = LocalReplays.Read(entry.FileName);
            if (replay is UnavailableReplay) { body.DrawPage("The selected recording could not be read."); return; }
            Beatmap.Value = working;
            this.Push(new ReplayPlayerLoader(new Score { ScoreInfo = score, Replay = replay }));
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Could not start local replay.");
            body.DrawPage("Unable to start this replay. Check the beatmap and installed ruleset version.");
        }
    }

    internal void Refresh() => body.Refresh();

    public override void OnSuspending(ScreenTransitionEvent e) { base.OnSuspending(e); this.Hide(); }
    public override void OnResuming(ScreenTransitionEvent e) { base.OnResuming(e); this.Show(); body.Refresh(); }
}


internal sealed partial class ReplayList : Container
{
    private const int pageSize = 5;
    private readonly Func<ReplayEntry[]> list;
    private readonly Action<ReplayEntry> play;
    private ReplayEntry[] entries = [];
    private int page;
    private ReplayEntry deleting;

    internal ReplayList(Func<ReplayEntry[]> list, Action<ReplayEntry> play)
    {
        RelativeSizeAxes = Axes.Both;
        this.list = list;
        this.play = play;
    }

    internal void Refresh()
    {
        deleting = null;
        try
        {
            entries = list();
            page = Math.Min(page, (entries.Length - 1) / pageSize);
            DrawPage();
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Cannot list Cy2Osu! recordings.");
            DrawPage("Unable to read the replay folder.");
        }
    }

    internal void DrawPage(string message = null)
    {
        Clear();
        void label(string text, float x, float y, float size, string colour, float width = 980) =>
            Add(new TruncatingSpriteText
            {
                X = x, Y = y, Text = text, Font = OsuFont.GetFont(size: size), Colour = Colour4.FromHex(colour),
                MaxWidth = width
            });
        void button(string title, float x, float y, float width, Action action, string colour = "#42445B")
        {
            var control = ReplayControls.Button(title, width, 36, colour, action);
            control.Position = new Vector2(x, y);
            Add(control);
        }

        label("Local replays", 0, 0, 38, "#FFFFFF");
        label(message ?? $"{entries.Length} recordings   •   Newest first", 2, 46, 19, message == null ? "#78E4D1" : "#FFB69E");
        button("Refresh", 894, 14, 126, Refresh);
        if (entries.Length == 0) label("Finish a Cy2Osu! play to save your first recording.", 0, 130, 24, "#D3D4E8");
        int row = 0;
        foreach (var entry in entries.Skip(page * pageSize).Take(pageSize))
        {
            float y = 84 + row++ * 88;
            Add(new Container
            {
                Y = y, Size = new Vector2(1020, 80), Masking = true, CornerRadius = 10,
                Child = new Box { RelativeSizeAxes = Axes.Both, Colour = Colour4.FromHex("#26273A") }
            });
            var data = entry.Details;
            label(data == null ? "Earlier recording" : $"{data.Title}  [{data.Difficulty}]", 18, y + 11, 22, "#FFFFFF", 725);
            label(entry.Date.ToLocalTime().ToString("yyyy-MM-dd  HH:mm:ss"), 18, y + 45, 17, "#B1B4D0", 205);
            if (data != null)
            {
                label($"{data.Score:N0} pts     {data.Accuracy:0.00%}     {data.Combo:N0}×", 226, y + 44, 18, "#E8E8F6", 310);
                label(string.IsNullOrEmpty(data.Mods) ? "No mods" : data.Mods, 542, y + 44, 18, "#78E4D1", 212);
            }
            else label("Use LR with the original difficulty and mods to watch this play.", 226, y + 45, 16, "#B1B4D0", 532);
            if (deleting == entry)
            {
                button("Cancel", 902, y + 22, 104, () => { deleting = null; DrawPage(); });
                button("Delete file", 774, y + 22, 120, () =>
                {
                    try { entry.Delete(); Refresh(); }
                    catch (Exception ex) { Logger.Error(ex, "Cannot delete recording."); DrawPage("Could not delete the recording."); }
                }, "#B73659");
            }
            else
            {
                if (data != null) button("Watch", 774, y + 22, 104, () => play(entry), "#087E79");
                button("Delete", 886, y + 22, 120, () => { deleting = entry; DrawPage("Permanently delete the selected replay? The score will stay in osu!."); });
            }
        }
        if (page > 0) button("Previous", 0, 536, 136, () => { page--; deleting = null; DrawPage(); });
        label($"Page {page + 1} of {Math.Max(1, (entries.Length + pageSize - 1) / pageSize)}", 455, 543, 19, "#B1B4D0");
        if ((page + 1) * pageSize < entries.Length) button("Next", 884, 536, 136, () => { page++; deleting = null; DrawPage(); });
    }
}
