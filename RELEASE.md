# Cy2Osu! 1.0.0

A community ruleset for osu!(lazer) on Windows, macOS and Linux. The desktop package contains one AnyCPU DLL. It targets lazer 2026.1215.0, ruleset API 2026.818.0 and .NET 10. Use a compatible desktop client. This release does not provide online ranking or online replays.

## Install or update

1. Open **Settings → Open osu! folder** in lazer, then quit the game completely.
2. Extract the desktop ZIP. Copy only `osu.Game.Rulesets.Cy2Osu.dll` into the active osu! folder's `rulesets` subfolder. Create it if necessary. Replace any previous copy. Keep backups outside `rulesets`.
3. Restart lazer, select the split-circle icon, enable **Show converted** and choose an osu!standard map.

If the icon is missing, check that the DLL is directly inside `rulesets` and the client version matches. To roll back, quit lazer and restore the previous DLL or remove the new one. Leave the replay folder in place.

## Play

- **Cy2** starts with a full-width judgement line. Tap D, F, J or K on the beat. Use separate keys for simultaneous notes. Hold until the white progress ring closes.
- **Cy2catch** adds yellow links. Press M to switch, including during Autoplay. Steer with the mouse, Z and X, or the arrow keys.
- **Touch** the note heads on supported devices. Hold separate fingers for chords. Tap or swipe through yellow links inside their timing window for Perfect.
- **Results** include timing distribution and local replay controls. Search settings for **Browse local replays** to choose a recording.

## Before clearing scores

Back up the entire `Cy2Osu/Replays` folder inside the active osu! data folder. Confirming **Maintenance → Delete all scores** also clears Cy2Osu! recordings and timing data, including remaining legacy recordings. Keep recordings together with their JSON files. Older recordings can play differently when the chart or ruleset changes.

## Compatibility and source

The release build and headless gameplay tests ran on Apple Silicon macOS. Live Windows and Linux gameplay and physical touchscreen input remain unverified. Results and maintenance controls depend on lazer's interface and may need updates when the client changes.

The matching `Cy2Osu-1.0.0-source.zip` contains the source, build instructions, optional mania helper and tests. The license is GPL-3.0-only. Check the downloaded ZIP against `SHA256SUMS.txt` with PowerShell `Get-FileHash`, macOS `shasum -a 256` or Linux `sha256sum`.
