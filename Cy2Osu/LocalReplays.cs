using osu.Framework.Input;
using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using osu.Framework.Bindables;
using osu.Framework.Graphics.Sprites;
using osu.Framework.Localisation;
using osu.Framework.Logging;
using osu.Game.Beatmaps;
using osu.Game.Configuration;
using osu.Game.Replays;
using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Replays;
using osu.Game.Rulesets.UI;
using osu.Game.Scoring;
using osuTK;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Tests")]

namespace osu.Game.Rulesets.Cy2Osu;

internal sealed partial class Cy2Recorder(Score score, Field field) : ReplayRecorder<Button>(score)
{
    protected override ReplayFrame HandleFrame(Vector2 position, List<Button> actions, ReplayFrame previousFrame)
    {
        var bounds = field.DrawSize;
        if (bounds.X <= 0 || bounds.Y <= 0) return null;
        // Lazer reuses the action list. Preserve the exact held state at every edge,
        // including same-time presses and releases and extra runtime hit keys.
        return new ActionFrame
        {
            Time = Time.Current, Lane = position.X / bounds.X, Y = position.Y / bounds.Y,
            Keys = [..actions], Touches = field.SnapshotTouches()
        };
    }
}

public sealed class Cy2ModLocalReplay : ModAutoplay
{
    public override string Name => "Local Replay";
    public override string Acronym => "LR";
    public override IconUsage? Icon => FontAwesome.Solid.History;
    public override LocalisableString Description => "Watch your saved play with the same difficulty and mod settings.";
    public override Type[] IncompatibleMods => [..base.IncompatibleMods, typeof(Cy2ModAutoplay)];

    [SettingSource("Recording", "1 is the newest matching play, 2 is the previous play.")]
    public BindableInt Recording { get; } = new(1) { MinValue = 1, MaxValue = 100 };

    internal string ReplayDirectory { get; init; }

    public override ModReplayData CreateReplayData(IBeatmap beatmap, IReadOnlyList<Mod> mods)
        => new(LocalReplays.Load(beatmap, mods, Recording.Value, ReplayDirectory), new ModCreatedUser { Username = "Local replay" });
}

internal sealed class UnavailableReplay : Replay
{
    public string Reason { get; }
    public UnavailableReplay(string reason)
    {
        Reason = reason;
        Frames.Add(new ActionFrame());
    }
}

internal static partial class LocalReplays
{
    internal sealed class LegacyReplay : Replay;
    private const int legacyMagic = 0x01325943; // Cy2catch first, three steps
    private const int magic = 0x02325943; // Cy2 first, two steps
    private const int touchMagic = 0x03325943; // Multi-touch snapshots
    private const int maxFrames = 2_000_000;

    private static string folder(string directory, IBeatmap map, IReadOnlyList<Mod> mods)
    {
        // Match settings as well as acronyms (e.g. DT speed, mirror axis and TP seed).
        var settings = mods.Where(m => m is not Cy2ModLocalReplay).OrderBy(m => m.Acronym, StringComparer.Ordinal)
            .Select(m => new { m.Acronym, Values = ((IConfiguredMod)m).Settings.OrderBy(p => p.Key, StringComparer.Ordinal) });
        var id = JsonSerializer.SerializeToUtf8Bytes(new { map.BeatmapInfo.MD5Hash, settings });
        // Also distinguish local charts without hashes and changes to conversion.
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(id);
        Span<byte> note = stackalloc byte[25];
        foreach (Pulse pulse in map.HitObjects)
        {
            BinaryPrimitives.WriteDoubleLittleEndian(note, pulse.StartTime);
            BinaryPrimitives.WriteDoubleLittleEndian(note[8..], pulse.EndTime);
            BinaryPrimitives.WriteSingleLittleEndian(note[16..], pulse.Lane);
            BinaryPrimitives.WriteSingleLittleEndian(note[20..], pulse.Height);
            note[24] = pulse.Chain ? (byte)1 : (byte)0;
            hash.AppendData(note);
        }
        return Path.Combine(directory ?? root, Convert.ToHexString(hash.GetHashAndReset()));
    }

    internal static ReplayEntry Save(IBeatmap map, IReadOnlyList<Mod> mods, Replay replay, string directory = null)
    {
        if (replay.Frames.Count == 0 || mods.Any(m => m is ICreateReplayData)) return null;
        try
        {
            var path = folder(directory, map, mods);
            Directory.CreateDirectory(path);
            string file = Path.Combine(path, $"{DateTime.UtcNow.Ticks:D19}-{Guid.NewGuid():N}.cy2r");
            string temp = file + ".tmp";
            try
            {
                using (var writer = new BinaryWriter(File.Create(temp)))
                {
                    bool touchReplay = replay.Frames.Cast<ActionFrame>().Any(f => f.Touches.Length != 0);
                    writer.Write(touchReplay ? touchMagic : magic);
                    writer.Write(replay.Frames.Count);
                    foreach (ActionFrame frame in replay.Frames)
                    {
                        writer.Write(frame.Time);
                        writer.Write(frame.Lane);
                        writer.Write(frame.Y);
                        writer.Write(checked((byte)frame.Keys.Count));
                        foreach (var key in frame.Keys) writer.Write((int)key);
                        if (!touchReplay) continue;
                        writer.Write(checked((byte)frame.Touches.Length));
                        foreach (var touch in frame.Touches)
                        {
                            writer.Write((byte)touch.Source);
                            writer.Write(touch.Position.X);
                            writer.Write(touch.Position.Y);
                        }
                    }
                }
                File.Move(temp, file);
            }
            finally { File.Delete(temp); }
            return new ReplayEntry(file, null);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Could not save Cy2Osu! local replay.");
            return null;
        }
    }

    internal static Replay Load(IBeatmap map, IReadOnlyList<Mod> mods, int index, string directory = null)
    {
        try
        {
            var path = folder(directory, map, mods);
            var file = Directory.Exists(path) ? Directory.EnumerateFiles(path, "*.cy2r")
                .OrderDescending(StringComparer.Ordinal).ElementAtOrDefault(index - 1) : null;
            if (file == null) return new UnavailableReplay($"No recording #{index} for this difficulty and mod setup");

            return Read(file);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Could not locate Cy2Osu! local replay.");
            return new UnavailableReplay("Cannot locate this recording");
        }
    }

    internal static Replay Read(string file)
    {
        try
        {
            using var reader = new BinaryReader(File.OpenRead(file));
            int format = reader.ReadInt32();
            Replay replay = format switch
            {
                legacyMagic => new LegacyReplay(),
                magic or touchMagic => new Replay(),
                _ => throw new InvalidDataException()
            };
            int count = reader.ReadInt32();
            if (count is < 1 or > maxFrames || count * 17L > reader.BaseStream.Length - 8)
                throw new InvalidDataException();
            for (int i = 0; i < count; i++)
            {
                var frame = new ActionFrame { Time = reader.ReadDouble(), Lane = reader.ReadSingle(), Y = reader.ReadSingle() };
                if (!double.IsFinite(frame.Time) || !float.IsFinite(frame.Lane) || !float.IsFinite(frame.Y))
                    throw new InvalidDataException();
                int keys = reader.ReadByte();
                for (int j = 0; j < keys; j++) frame.Keys.Add((Button)reader.ReadInt32());
                if (format == touchMagic)
                {
                    int contacts = reader.ReadByte();
                    if (contacts > osu.Framework.Input.States.TouchState.MAX_TOUCH_COUNT) throw new InvalidDataException();
                    frame.Touches = new Touch[contacts];
                    for (int j = 0; j < contacts; j++)
                    {
                        var source = (TouchSource)reader.ReadByte();
                        var position = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                        if (!Enum.IsDefined(source) || !float.IsFinite(position.X) || !float.IsFinite(position.Y))
                            throw new InvalidDataException();
                        frame.Touches[j] = new Touch(source, position);
                    }
                }
                replay.Frames.Add(frame);
            }
            if (reader.BaseStream.Position != reader.BaseStream.Length) throw new InvalidDataException();
            return replay;
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Could not read Cy2Osu! local replay.");
            return new UnavailableReplay("Cannot read this recording");
        }
    }
}
