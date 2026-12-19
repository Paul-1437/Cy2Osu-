# Cy2Osu!

Experimental desktop ruleset for osu!(lazer). One chart drives three views. Press **Space** during play to cycle through them.

| View | How to play |
| --- | --- |
| Scan | Tap when the moving line reaches a note. Tap gold links like any other note or catch them by moving the mouse horizontally. |
| Guided | Notes ride the line. Tap when the outer ring closes. Mouse position is ignored. |
| Aim | Tap standard notes anywhere. Point at holds and chain links when pressing. A number shows how many keys to press. |

**Any hit key works for any lane.** Try **Z X** or **A S K L**. You can mix letters, numbers, punctuation, arrows, editing and navigation keys, and the numeric keypad. Space switches modes. Esc pauses. Tab, function keys, modifiers, and system shortcuts remain available to lazer and your operating system.

Press two different keys for two simultaneous notes. Hold purple notes until the white bar fills. For mixed chords, presses are assigned from left to right. The gold dot follows your horizontal position in Scan. Use the Auto mod to generate a Scan playthrough.

## Play on macOS

1. Quit and reopen lazer after installing the DLL. Select **Cy2Osu!** using the waveform icon and enable **Show converted** in song select.
2. Try an osu!standard difficulty first. The converter uses horizontal location and treats sustained objects as holds.
3. If a native mania difficulty is hidden by song select, export its set as an .osz from lazer. Run the following in this project folder, replacing the example path.

```sh
python3 bridge.py "/path/to/set.osz"
```

Import the resulting **set.cy2.osz** into lazer and search for the **Cy2** difficulty. The helper makes a separate practice copy tagged as standard for filtering, resets online IDs, preserves hold data, and omits storyboards and non-mania difficulties. Use it locally with maps you can use. It leaves the original archive intact and refuses to overwrite output. The practice copy is intended only for this ruleset.

## Build and verify

Developed on Apple Silicon with .NET SDK 10.0.405 and lazer 2026.1215.0. Open Cy2Osu.slnx in VS Code. The build references your local client libraries. Set LazerDir if your installation differs. Rebuild after updating lazer.

```sh
./check.sh
./check.sh "/path/to/difficulty.osu"
cp Cy2Osu/bin/Release/net10.0/osu.Game.Rulesets.Cy2Osu.dll "$HOME/Library/Application Support/osu/rulesets/"
```

Copy only that DLL. To uninstall, quit lazer and remove that DLL from the rulesets folder. Tests run a headless playfield and optionally decode supplied files through lazer's playable beatmap pipeline. An argument beginning with @ reads a list of file paths, one per line.

## Prototype choices

- Four beats per sweep, continuous through tempo changes. Slider velocity changes are ignored.
- The converter still limits chords and active holds to four notes combined, so the extra key choices don't make existing maps harder. Holds ending at that timestamp count toward the limit. Excess notes are omitted in source order.
- Binary hit or miss within 85 ms of the start. Hold releases may be up to 65 ms early. Holding a key never counts as a second press.
- Four or more consecutive single taps no more than 140 ms and 30% of the field apart become catch links in Scan.
- Space changes views over 360 ms. Standard taps ignore cursor position throughout. Aim checks the cursor for holds and chain links from the midpoint of its transition. Chords converge at their average horizontal position.
- Original geometric graphics. Star difficulty is a placeholder at zero. Custom skin support, saved player replays, and tuning the chart patterns and hit windows are future work. Autoplay frame generation is tested separately from playback.

## References

The [osu! wiki on game modes](https://osu.ppy.sh/wiki/en/Game_mode) describes desktop rulesets. See [converts](https://osu.ppy.sh/wiki/en/Beatmap/Converts) for native conversion behaviour and [ppy/osu](https://github.com/ppy/osu) for the ruleset templates and API.
