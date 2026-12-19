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
        Single<Cy2ModDifficultyAdjust>(multiplier);
        Single<Cy2ModEasy>(multiplier);
        Single<Cy2ModNoFail>(multiplier);
        Single<Cy2ModHalfTime>(multiplier);
        Single<Cy2ModHardRock>(multiplier);
        Single<Cy2ModDoubleTime>(multiplier);
        Single<OsuModTraceable>(multiplier);
        Single<Cy2ModFlashlight>(multiplier);
        Single<Cy2ModAutoplay>(multiplier);

        double multiplier(Mod mod)
        {
            var equivalent = standard.CreateModFromAcronym(mod.Acronym);
            equivalent.CopyCommonSettingsFrom(mod);
            return calculator.CalculateFor([equivalent]);
        }
    }
}
