# Cy2Osu! 1.1.1 — Hold fixes and Autoplay improvements

- **Holds near a turn** now use a short bar when the judgement line barely moves in one direction. The bar follows the longer movement. Press and release times stay the same.
- **Autoplay** starts in Cy2. Press M or tap the mode label to switch during playback.
- **Double Length** is now marked ranked in the ruleset. The score multiplier stays at 1.00×. Online ranking remains unavailable.
- **The ruleset icon** has a larger circle and thinner rim to match the toolbar.

## Install or update

Back up `Cy2Osu/Replays` before updating.

1. Open **Settings → Open osu! folder** in lazer, then quit the game completely.
2. Extract the desktop ZIP. Copy only `osu.Game.Rulesets.Cy2Osu.dll` into the active osu! folder's `rulesets` subfolder. Create it if necessary. Replace any previous copy. Keep backups outside `rulesets`.
3. Restart lazer, select the split-circle icon, enable **Show converted** and choose an osu!standard map.

If the icon is missing, check that the DLL is directly inside `rulesets` and the client version matches. To roll back, quit lazer and restore the previous DLL or remove the new one. Leave the replay folder in place.

**Maintenance → Delete all scores** also deletes Cy2Osu! recordings and timing data, including legacy recordings.

## Compatibility and source

Cy2Osu! is a community ruleset for osu!(lazer) on Windows, macOS and Linux. The same AnyCPU DLL targets lazer 2026.1215.0, ruleset API 2026.818.0 and .NET 10. Replays are local only. Online ranking is unavailable.

The release build and headless gameplay tests passed on Apple Silicon macOS. Live desktop gameplay and physical touchscreen input remain unverified for 1.1.1.

The matching `Cy2Osu-1.1.1-source.zip` contains the source, build instructions, optional mania helper and tests. The license is GPL-3.0-only. Check the downloaded ZIP against `SHA256SUMS.txt` with PowerShell `Get-FileHash`, macOS `shasum -a 256` or Linux `sha256sum`.
