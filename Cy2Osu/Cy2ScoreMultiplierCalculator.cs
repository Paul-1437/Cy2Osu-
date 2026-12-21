using osu.Game.Rulesets.Mods;
using osu.Game.Rulesets.Osu;
using osu.Game.Rulesets.Osu.Mods;
using osu.Game.Rulesets.Scoring;

namespace osu.Game.Rulesets.Cy2Osu;

// Lazer indexes multipliers by concrete mod type. Use the matching standard mod
// for scoring only, leaving gameplay and replay generation in this ruleset.
public sealed class Cy2ScoreMultiplierCalculator : ScoreMultiplierCalculator
{
    public Cy2ScoreMultiplierCalculator(ScoreMultiplierContext context) : base(context)
    {
        var standard = new OsuRuleset();
        var calculator = standard.CreateScoreMultiplierCalculator(context);
        Single<Cy2ModHoldOff>(_ => .9);
        Single<Cy2ModDifficultyAdjust>(multiplier);
        Single<Cy2ModEasy>(multiplier);
        Single<Cy2ModNoFail>(multiplier);
        Single<Cy2ModHalfTime>(multiplier);
        Single<Cy2ModHardRock>(multiplier);
        Single<Cy2ModDoubleTime>(multiplier);
        Single<OsuModTraceable>(multiplier);
        Single<Cy2ModFlashlight>(multiplier);
        Single<Cy2ModAutoplay>(multiplier);
        Single<Cy2ModHidden>(multiplier);
        Single<OsuModAccuracyChallenge>(multiplier);
        Single<Cy2ModTargetPractice>(multiplier);
        Single<Cy2ModMirror>(multiplier);
        Single<Cy2ModCinema>(multiplier);
        Single<Cy2ModMuted>(multiplier);
        Single<Cy2ModFreezeFrame>(multiplier);
        Single<Cy2ModSynesthesia>(multiplier);
        Single<Cy2ModGrow>(multiplier);
        Single<Cy2ModDeflate>(multiplier);
        Combination<Cy2ModHidden, Cy2ModGrow>(pair);
        Combination<Cy2ModHidden, Cy2ModDeflate>(pair);
        Combination<Cy2ModFlashlight, Cy2ModFreezeFrame>(pair);

        double multiplier(Mod mod) => calculator.CalculateFor([convert(mod)]);
        double pair(Mod first, Mod second) => calculator.CalculateFor([convert(first), convert(second)]);

        Mod convert(Mod mod)
        {
            var equivalent = standard.CreateModFromAcronym(mod.Acronym);
            equivalent.CopyCommonSettingsFrom(mod);
            return equivalent;
        }
    }
}
