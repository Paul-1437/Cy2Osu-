# Cy2Osu! 1.1.0 — Double notes and three new mods

Converted osu!standard maps now include **double taps and double holds**. You can also change how fast the judgement line moves without changing the music, or turn every hold into a tap.

## Double notes

When two heads appear on the same beat, press any two different hit keys together, such as **D + K**. For a double hold, keep both keys down until the progress rings close. On touchscreens, use one finger per head. Each head scores independently.

The converter adds doubles at selected combo starts and beat accents, leaving at least four beats between generated pairs. It skips fast runs and overlapping holds. It never generates triples. Existing chords still support up to four simultaneous starts.

## New mods

| Mod | Category | Effect | Score |
| --- | --- | --- | ---: |
| **Double Length (DL)** | Conversion | The line crosses the field in 2 beats, twice its usual speed. | 1.00× |
| **Half Length (HL)** | Fun | The line crosses the field in 8 beats, half its usual speed. | 1.00× |
| **Hold Off (HO)** | Conversion | Short and long holds become taps at their start times. Double holds become double taps. | 0.90× |

Choose either DL or HL. Both keep music speed and judgement windows unchanged. A hold that crosses a reversal becomes a gold long hold.

## Readability and difficulty

**Animation optimization** — Note entrances and exits now follow the judgement line’s travel distance, keeping them in sync through tempo changes and reversals.

- The default preview increases from **850 ms to 1,000 ms**. Approach rings appear after the note heads, expand to twice the head diameter, then close slowly at first and accelerate toward the rim.
- Short hold bars extend farther for visibility and stop at the field boundaries. Long holds narrow gradually, then quickly near release. The last quarter of the width contracts during the exit animation. Release timing is unchanged.
- Star ratings give more weight to crowded passages, especially when nearby notes share much of their preview time.
- The length mods use matching outward and inward arrows. Both icons and Local Replay now match the size of the built-in mod icons.

## Before updating

**Some 1.0 local replays may no longer match converted charts**, especially charts that gained double notes. Back up the entire `Cy2Osu/Replays` folder in your active osu! data folder, including the JSON files. Keep a copy of the 1.0 DLL outside `rulesets` if you want to roll back.

## Install or update

1. Open **Settings → Open osu! folder** in lazer, then quit the game completely.
2. Extract the desktop ZIP. Copy only `osu.Game.Rulesets.Cy2Osu.dll` into the active osu! folder's `rulesets` subfolder. Create it if necessary. Replace any previous copy. Keep backups outside `rulesets`.
3. Restart lazer, select the split-circle icon, enable **Show converted** and choose an osu!standard map.

If the icon is missing, check that the DLL is directly inside `rulesets` and the client version matches. To roll back, quit lazer and restore the previous DLL or remove the new one. Leave the replay folder in place.

**Maintenance → Delete all scores** also deletes Cy2Osu! recordings and timing data, including legacy recordings.

## Compatibility and source

Cy2Osu! is a community ruleset for osu!(lazer) on Windows, macOS and Linux. The same AnyCPU DLL targets lazer 2026.1215.0, ruleset API 2026.818.0 and .NET 10. Replays are local only. Online ranking is unavailable.

The release build and headless gameplay tests passed on Apple Silicon macOS. Live desktop gameplay and physical touchscreen input remain unverified for 1.1.0.

The matching `Cy2Osu-1.1.0-source.zip` contains the source, build instructions, optional mania helper and tests. The license is GPL-3.0-only. Check the downloaded ZIP against `SHA256SUMS.txt` with PowerShell `Get-FileHash`, macOS `shasum -a 256` or Linux `sha256sum`.
