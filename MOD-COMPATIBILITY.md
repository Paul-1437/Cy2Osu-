# Cy2Osu! mod compatibility review

**Local result — passed on macOS with osu!(lazer) 2026.1215.0, ruleset API 2026.818.0 and .NET 10.** The review covered the existing nine mods before the changes and all 19 after them. It checked a desktop ruleset DLL against the installed client. Only osu! maintainers can complete the official release and service checks.

**Local Replay (LR)** was added separately from these 19 standard mods. It uses lazer’s replay player and a local Cy2Osu! recording. Headless tests cover recording, migration, disk reload, input playback at a different window size, restored mod settings, results controls, browser pagination, recording selection and confirmed deletion. In-client playback still needs a desktop smoke test.

## What the GitHub wiki covers

| Guidance | Finding |
| --- | --- |
| [Ruleset API changes](https://github.com/ppy/osu/wiki/Breaking-Changes) | The ruleset declares the client API version, creates a dedicated score multiplier calculator and collects replay input through the current method. The Release build produced zero compiler warnings or errors. |
| [Scoring](https://github.com/ppy/osu/wiki/Scoring) | Each playable note produces one judgement. Perfect, Good, Meh and Miss are valid results for the chosen maximum. Uncaught chain links deliberately award Meh. That result contributes to combo and accuracy as a hit. |
| [Hit object drawables](https://github.com/ppy/osu/wiki/Hitobject-drawables) and [gameplay clocks](https://github.com/ppy/osu/wiki/Gameplay-clocks) | The ruleset uses lazer's drawable lifetimes, state transforms, mod visibility hooks and gameplay time. The speed mods adjust playback. Beatmap timestamps remain unchanged. |
| [Mod deployment checklist](https://github.com/ppy/osu/wiki/Mod-deployment-checklist) | All 19 mod entries use the matching built-in mod icons. The custom split-circle logo identifies the ruleset. No new upstream mod artwork was introduced. |
| Official deployment and ranking | Upstream tags, website definitions, spectator packages, score processing, difficulty caches and medal eligibility depend on osu! infrastructure. This project made no changes to those services. A local multiplier or ranked flag does not confer online approval. |

## Verification

Run `./check.sh` with a compatible lazer installation. Use `./check.sh @maps.txt` to add a local list of difficulty files, one path per line.

- The baseline and final runs used 100 beatmaps containing 82,768 converted notes, including 30,326 holds and 2,396 chain links. The final run also generated practice targets on each map and checked Mirror together with Freeze Frame and Synesthesia.
- Tests compare all 19 names, categories, icons, default score factors, pairwise conflicts and compatible pair multipliers with the installed osu!standard ruleset. Separate tests exercise customised settings and special score combinations.
- Headless checks cover accuracy failure, track volume, seeded conversion, metronome selection, Cinema playback data, reflected sweeps, combo reveals, rhythm colours, visibility, approach scaling, input, hold progress and judgement feedback.

## Scope and adaptations

Cy2Osu! uses its own note layout and sweep. Target Practice uses lazer's beat generator, preserves the final hold endpoint and lays out the targets on that sweep. Maps without tempo markers use the same 120 BPM fallback as the normal sweep. Freeze Frame uses sweep groups when the source has no combo changes. Large groups can show more overlapping notes than normal play.

The run did not include interactive review of the settings screens, visual playback or audible mixing in the full client, or testing on Windows and Linux. The automated checks do not establish compatibility with future lazer versions. Rebuild and retest after API changes.
