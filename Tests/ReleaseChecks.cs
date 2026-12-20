using System.Reflection;
using System.Reflection.PortableExecutable;
using osu.Game.Rulesets.Cy2Osu;

static class ReleaseChecks
{
    internal static void Run()
    {
        var assembly = typeof(Cy2Ruleset).Assembly;
        using var stream = File.OpenRead(assembly.Location);
        using var image = new PEReader(stream);
        var headers = image.PEHeaders;
        var flags = headers.CorHeader.Flags;
        if (headers.CoffHeader.Machine != Machine.I386 || !flags.HasFlag(CorFlags.ILOnly) ||
            (flags & (CorFlags.Requires32Bit | CorFlags.Prefers32Bit)) != 0 ||
            headers.CorHeader.ManagedNativeHeaderDirectory.Size != 0)
            throw new Exception($"Expected an AnyCPU IL-only assembly, found {headers.CoffHeader.Machine} {flags}");

        var references = assembly.GetReferencedAssemblies();
        foreach (var reference in references)
        {
            var name = reference.Name;
            if (!name.StartsWith("System.", StringComparison.Ordinal) &&
                name is not ("osu.Game" or "osu.Framework" or "osuTK" or "Realm" or "osu.Game.Rulesets.Osu" or "osu.Game.Rulesets.Mania"))
                throw new Exception($"Review new dependency before packaging: {name}");
            Assembly.Load(reference);
        }
        if (assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.NonPublic |
                BindingFlags.Static | BindingFlags.DeclaredOnly)).Any(m => m.Attributes.HasFlag(MethodAttributes.PinvokeImpl)))
            throw new Exception("Native import in ruleset");
        using var shader = assembly.GetManifestResourceStream("osu.Game.Rulesets.Cy2Osu.Shaders.sh_Cy2Oval.fs");
        if (shader == null || shader.Length == 0) throw new Exception("Missing embedded Flashlight shader");
        Console.WriteLine($"PASS AnyCPU, IL only, embedded shader, no native imports, {references.Length} resolved references");
        Console.WriteLine($"Cy2Osu! {assembly.GetName().Version}, osu.Game {typeof(osu.Game.OsuGame).Assembly.GetName().Version}, API {new Cy2Ruleset().RulesetAPIVersionSupported}");
    }
}
