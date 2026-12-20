using System.Text.Json;
using osu.Framework.Logging;
using osu.Framework.Platform;
using osu.Game.Beatmaps;
using osu.Game.Rulesets.Mods;
using osu.Game.Scoring;

namespace osu.Game.Rulesets.Cy2Osu;

internal sealed record ReplayDetails(string Hash, string Title, string Difficulty, DateTimeOffset Date,
    long Score, double Accuracy, int Combo, string Mods, string ModsJson, Guid ScoreId)
{
    internal static ReplayDetails From(ScoreInfo score)
    {
        var info = score.BeatmapInfo;
        return new(info.MD5Hash, $"{info.Metadata.Artist} — {info.Metadata.Title}", info.DifficultyName,
            score.Date, score.TotalScore, score.Accuracy, score.MaxCombo,
            string.Join(" ", score.Mods.Select(m => m.Acronym)), score.ModsJson, score.ID);
    }

    // Migrated files can predate the stored score ID. Never offer the replay of
    // another attempt on the same chart based only on its difficulty.
    internal bool MatchesScore(ScoreInfo score) => ScoreId != Guid.Empty ? ScoreId == score.ID :
        Hash == score.BeatmapInfo?.MD5Hash && Score == score.TotalScore && Combo == score.MaxCombo &&
        Math.Abs(Accuracy - score.Accuracy) <= .000051 && Math.Abs((Date - score.Date).TotalSeconds) <= 12;

    internal ScoreInfo Restore(BeatmapInfo info, RulesetInfo ruleset) => new(info, ruleset)
    {
        Date = Date, TotalScore = Score, Accuracy = Accuracy, MaxCombo = Combo,
        ModsJson = ModsJson, BeatmapHash = Hash, Passed = true
    };
}

internal sealed record ReplayEntry(string FileName, ReplayDetails Details)
{
    internal DateTimeOffset Date => Details?.Date ?? File.GetLastWriteTimeUtc(FileName);
    internal string MetadataPath => Path.ChangeExtension(FileName, ".json");

    // Keep per-note data out of the metadata read for every browser row.
    private string timingPath => Path.ChangeExtension(FileName, ".timing.json");

    internal void WriteDetails(ReplayDetails details, TimingSample[] timings = null)
    {
        write(MetadataPath, details);
        if (timings is { Length: > 0 }) write(timingPath, timings);
    }

    internal TimingSample[] ReadTimings() => File.Exists(timingPath)
        ? JsonSerializer.Deserialize<TimingSample[]>(File.ReadAllText(timingPath)) : null;

    private static void write<T>(string path, T value)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(value));
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }

    internal void Delete()
    {
        File.Delete(FileName);
        File.Delete(MetadataPath);
        File.Delete(timingPath);
    }
}

internal static partial class LocalReplays
{
    private static readonly object migrationLock = new();
    private static string root;
    private static readonly string legacy = Path.Combine(Environment.GetFolderPath(
        Environment.SpecialFolder.LocalApplicationData), "Cy2Osu", "Replays");

    internal static void Configure(Storage storage)
    {
        if (storage == null) return;
        lock (migrationLock)
        {
            string target = storage.GetFullPath(Path.Combine("Cy2Osu", "Replays"));
            if (root == target) return;
            root = target;
            try { Migrate(legacy, target); }
            catch (Exception ex) { Logger.Error(ex, "Could not finish migrating Cy2Osu! recordings."); }
        }
    }

    private static IEnumerable<string> files(string directory)
    {
        if (!Directory.Exists(directory)) yield break;
        foreach (var folder in Directory.EnumerateDirectories(directory))
        {
            string key = Path.GetFileName(folder);
            if (key.Length != 64 || !key.All(Uri.IsHexDigit) || File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint)) continue;
            foreach (string file in Directory.EnumerateFiles(folder, "*.cy2r"))
                if (!File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint)) yield return file;
        }
    }

    // Copy across volumes, verify, then remove the original. Never overwrite a different recording.
    internal static void Migrate(string source, string target)
    {
        if (!Directory.Exists(source) || Path.GetFullPath(source) == Path.GetFullPath(target) ||
            File.GetAttributes(source).HasFlag(FileAttributes.ReparsePoint)) return;
        foreach (string file in files(source))
        {
            try
            {
                string destination = Path.Combine(target, Path.GetRelativePath(source, file));
                Directory.CreateDirectory(Path.GetDirectoryName(destination));
                if (File.Exists(destination))
                {
                    if (!identical(file, destination)) Logger.Log("Cy2Osu! kept both recordings after a filename conflict.");
                    continue;
                }
                string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.Copy(file, temp);
                    if (!identical(file, temp)) throw new IOException("Replay copy failed verification.");
                    File.Move(temp, destination);
                }
                finally { File.Delete(temp); }
                if (identical(file, destination)) File.Delete(file);
            }
            catch (Exception ex) { Logger.Error(ex, "Could not move a Cy2Osu! recording."); }
        }

        static bool identical(string first, string second)
        {
            using var a = File.OpenRead(first);
            using var b = File.OpenRead(second);
            return a.Length == b.Length && System.Security.Cryptography.SHA256.HashData(a)
                .SequenceEqual(System.Security.Cryptography.SHA256.HashData(b));
        }
    }

    internal static void DeleteAll() => DeleteAll(root, legacy);

    internal static void DeleteAll(params string[] directories)
    {
        lock (migrationLock)
        {
            foreach (var directory in directories.Distinct())
            {
                if (!Directory.Exists(directory) || File.GetAttributes(directory).HasFlag(FileAttributes.ReparsePoint)) continue;
                foreach (var file in files(directory))
                {
                    try { new ReplayEntry(file, null).Delete(); }
                    catch (Exception ex) { Logger.Error(ex, "Could not delete a Cy2Osu! recording."); }
                }
            }
        }
    }

    internal static ReplayEntry[] List(string directory = null) =>
        files(directory ?? root).Select(file =>
        {
            var entry = new ReplayEntry(file, null);
            try
            {
                if (File.Exists(entry.MetadataPath))
                    return entry with { Details = JsonSerializer.Deserialize<ReplayDetails>(File.ReadAllText(entry.MetadataPath)) };
            }
            catch (Exception ex) { Logger.Error(ex, "Could not read recording details."); }
            return entry;
        }).OrderByDescending(e => e.Date).ThenByDescending(e => e.FileName, StringComparer.Ordinal).ToArray();

    internal static bool Matches(ReplayEntry entry, IBeatmap map, IReadOnlyList<Mod> mods) =>
        Path.GetFileName(Path.GetDirectoryName(entry.FileName)) == Path.GetFileName(folder("", map, mods));
}
