# Cy2Osu!

[Install on Windows, Linux or macOS](#install-cy2osu) · [Play your first map](#play-your-first-map) · [Build from source](#build-and-verify)

Community desktop ruleset for osu!(lazer). See the [1.1.1 release notes](RELEASE.md) for compatibility and installation. Play starts in **Cy2** with a plain white judgement line. Press **M** or tap the mode label at the top left to switch between Cy2 and Cy2catch. White borders and tick marks show where the white judgement line reverses. Every note stays in its assigned position, even during a switch. The outer 5% on each side stays clear of note heads. The line still spans the screen.

| View | How to play |
| --- | --- |
| Cy2 | Watch the line and tap when the outer ring closes on the note. Mouse position is ignored. |
| Cy2catch | Tap when the moving line reaches a note. Catch gold links with the yellow strip or tap them like other notes. |

**Touch controls** work on devices where lazer delivers native touch events. Tap a note head when the line reaches it. For a hold, keep that finger down until the progress ring closes. Use separate fingers for simultaneous notes. Lifting one finger releases only its own hold.

In **Cy2catch**, touch a yellow link or slide through it during its hit window to score Perfect immediately. No particular swipe direction or speed is required. A finger already covering the link catches it when the window opens. Gold long holds still need a press and hold. The yellow strip hides during touch play and returns when you steer with the mouse or keys.

**Steer the yellow strip in Cy2catch** with the mouse or hold **Z / ←** to move left and **X / →** to move right. Line up the centre of a gold link anywhere along the strip as the line reaches it. Releasing the keys leaves the strip in place until you move the mouse horizontally.

**Any hit key works for any lane.** Try **D F J K** or **A S K L**. The four steering keys also work as hit keys in Cy2. M switches modes. Esc pauses. Tab, function keys, modifiers, and system shortcuts remain available to lazer and your operating system.

**Blue taps and mauve short holds point up. Teal taps and red short holds point down.** A note right at a reversal uses the new direction. All circular outlines and approach circles are white. Chain links in Cy2catch and long holds have gold heads. Each visible note has a smaller inner circle with 50% less saturation and 50% more brightness, capped at maximum brightness. The head fades in over 90% of the approach time, independently of OD.

Animation times below describe the normal four-beat sweep. Note entrances, ring motion, bar transitions and hit and miss effects follow the distance travelled by the judgement line, including through reversals. At steady tempo, Double Length covers those distances in half the time. For example, a default note appears 500 ms before the beat and its ring closes from 90 ms to 10 ms before the beat. Hit windows and hold deadlines stay on the song clock.

The approach ring starts expanding and fading in 20% of the way through the approach (800 ms before the beat by default). It expands to twice the visible head diameter and finishes fading in alongside the head at 90% of the approach, targeting 75% opacity. It closes slowly at first, then accelerates through the last part of the contraction. It starts closing with 18% of the approach time left and meets the rim with 2% left (180 ms and 20 ms before the beat by default). Tap heads reach full size with 5% of the approach time left (50 ms by default). Hold heads keep growing until the beat. Thin rings can cross in tight chords or extend into the side margins.

When you press a tap within the Good window (including Perfect), its white outline contracts into the centre over 90 ms. Taps fade out in place over 300 ms, starting 200 ms before the miss deadline and finishing 100 ms after it. The outgoing fade starts no earlier than the early Good boundary. At fast approaches it can overlap the entrance. You can still hit them throughout the usual timing window. Uncaught chain links and unpressed short holds fade out over 240 ms after their hit window closes. Uncaught links still score Meh.

Song select shows **Taps**, **Short Holds** and **Long Holds** for the converted difficulty. Taps include chain links. A long hold needs visible travel in both directions. A hold that barely crosses a boundary stays short. The three counts add up to the number of playable notes.

Select **Hard Rock** for smaller notes, shorter previews and osu!standard's Hard Rock accuracy adjustment. Select **Easy** for larger notes, longer previews, wider hit windows and gentler HP drain.

| Setting | Note diameter | Appears before the beat | Long bar fade-in |
| --- | ---: | ---: | ---: |
| Easy | 164 units | Based on half the map's AR, typically 1,200–1,800 ms | 432–648 ms |
| Normal | 136 units | 1,000 ms | 360 ms |
| Hard Rock | 84 units | 550 ms | 198 ms |

## Practice mods

Open **Mods** in song select. Cy2Osu! supports 22 practice and automation mods plus Local Replay. See the [compatibility review](MOD-COMPATIBILITY.md) for the tested client version, coverage and online limitations.

| Mod | Default | Settings |
| --- | --- | --- |
| Easy (EZ) | 2 extra lives | 0 to 10 extra lives |
| No Fail (NF) | Play through zero health | Misses still count. |
| Half Time (HT) | 0.75× | 0.50× to 0.99× |
| Double Time (DT) | 1.50× | 1.01× to 2.00× |
| Accuracy Challenge (AC) | Fail when the best achievable accuracy drops below 90% | Choose a threshold, current or maximum achievable accuracy, and whether to restart |

Easy refills your health when it runs out, spending one extra life each time. It uses osu!standard’s Easy settings for HP, OD and AR. Cy2Osu! keeps mania column counts intact and spaces the larger notes during conversion. Easy and Hard Rock are mutually exclusive.

Choose one speed mod and open its settings to change speed in 0.01× steps. **Adjust pitch** is off by default and preserves the original pitch. Turn it on to lower pitch with Half Time or raise it with Double Time. No Fail works with either speed mod.

### Difficulty Adjust

Open **Mods → Conversion → Difficulty Adjust (DA)** and enable the settings you want to change. You can combine DA with No Fail and either speed mod. Turn off Easy and Hard Rock before using DA.

| Setting | What changes |
| --- | --- |
| HP Drain Rate (HP) | Higher values drain health faster. |
| Accuracy (OD) | Higher values tighten the timing windows for Perfect, Good and Meh. |
| Approach Rate (AR) | Higher values make notes appear later. At normal speed, AR 5 gives 1,200 ms of warning and AR 10 gives 450 ms. |

Leave a setting off to keep its usual behaviour. For example, if you only change HP, notes still appear 1,000 ms before the beat and keep their normal timing windows.

### Conversion mods

- **Hold Off (HO)** under **Mods → Conversion** replaces every short and long hold with a tap at its start. Double holds become double taps. There is no extra tap at release.
- **Double Length (DL)** is ranked in Cy2Osu! and appears under **Mods → Conversion**. It moves the judgement line from one edge to the other in two beats, half the usual four-beat bar. Music speed, note timings, judgement windows and score multiplier stay the same. The new reversal points can change which holds appear gold.

- **Target Practice (TP)** converts the map to single taps on the beat. Targets grow and brighten before the beat. Missing a target triggers the practice fail condition. Set a seed to repeat positions or turn off the metronome in the mod settings.
- **Mirror (MR)** flips lanes horizontally by default. Vertical reflection also reverses the judgement line and holds so the line reaches each note at the original time. Choose both axes to combine the effects.

## Visibility mods

Open **Mods → Difficulty Increase** to select visibility mods.

- **Hidden (HD)** removes approach rings and fades notes before the beat. Enable **Only fade approach circles** to keep the note bodies visible. Held notes show their progress once pressed.
- **Traceable (TC)** keeps the first note fully visible. For every later note, follow the expanding and contracting approach circle. Holds keep a hollow rail and a head outline until you finish or miss them. On long holds, a white progress ring fills inside the outline. Release when the ring closes. Timing feedback and grades still appear.
- **Flashlight (FL)** lights a wide oval centred on the judgement line in both views. Both ends stay lit as the oval gets thinner at 100 and 200 combo. It expands during breaks and dims while you hold a note. You can change the height or turn combo scaling off. Legacy follow delay is retained for older replay settings and has no effect on movement.

These mods change visibility and scoring. The current star formula does not estimate the extra difficulty of playing with limited visibility.

## Automation and Fun

| Mod | Behaviour |
| --- | --- |
| Local Replay (LR) | Watch a saved play on this computer. |
| Autoplay (AT) | Starts in the main Cy2 mode. |
| Cinema (CN) | Play the beatmap in the background with the playfield and HUD hidden. |
| Half Length (HL) | Under **Fun**, the line takes eight beats to cross the field. At steady tempo, animations last twice as long, so the default preview lasts 2,000 ms. Music speed and hit timing stay unchanged. Cannot be combined with Double Length. |
| Muted (MU) | Fade music with combo. Configure the combo threshold, inverse muting, hitsounds and metronome. |
| Freeze Frame (FR) | Reveal a combo together. Maps without combo changes reveal one sweep at a time (two beats with DL, eight with HL, four otherwise). |
| Synesthesia (SY) | Colour note heads and short-hold fills by rhythmic subdivision, overriding direction and chain colours. |
| Grow (GR) | Notes grow from half size by default. |
| Deflate (DF) | Notes shrink from double size by default. |

Grow and Deflate hide the approach rings. Adjust the starting scale in the mod settings. Both reach the usual size on the beat and keep the same judgement windows.

## Watch and manage local replays

Touch recordings save each finger’s position relative to the playfield. Keyboard and mouse recordings keep their existing format.

Recordings from the original three-mode version start in Cy2catch and play former Aim sections in Cy2. Those sections may score differently because cursor checks have been removed.

Finish a play through the results screen to save it automatically. Autoplay, Cinema and replay playback do not create new recordings.

- Select **Watch Replay** on the results screen to play that attempt again. On the classic results screen, this and **Replays** share the space normally used for the replay download button.
- Select **Replays** there or search Settings for **Browse local replays** under Cy2Osu! to open the library. The browser lists the newest recordings first, five per page, with the song, difficulty, local date and time, score, accuracy, max combo and mods. **Watch** loads the recorded difficulty and settings.
- Select **Delete** and then **Delete file** to remove the recording and its details. **Cancel** keeps both. Deleting a recording leaves the score in lazer.
- Confirming **Settings → Maintenance → Delete all scores** also removes all local Cy2Osu! recordings, score details and timing samples, including older recordings left in the previous folder. Back up any replays you want to keep first.
- You can still use **Mods → Automation → Local Replay (LR)** on the same difficulty with matching mods, speed and any Target Practice seed. Recording 1 is the latest matching play. Choose up to 100, then turn LR off to play again.

### Storage and migration

Use **Settings → Open osu! folder**. Recordings live in `Cy2Osu/Replays/` under that folder, including when you use a custom data location. Each chart and mod setup has its own subfolder. Back up the `.cy2r` input files together with their matching `.json` score details and `.timing.json` timing samples. The browser reads these files locally. They are separate from online replays.

The ruleset automatically migrates earlier recordings from the operating system’s local application data folder. It verifies the copied bytes before removing the original and preserves conflicting files. Older recordings contain inputs only. The browser tries to recover their details from a matching local score and chart. If it cannot, use LR on the original difficulty with the original settings. A score with no recorded inputs cannot be reconstructed.

Playback uses the current ruleset. The original beatmap must be installed, and changes to chart conversion can prevent a match. For the most faithful playback, watch from the start. Seeking or changing the aspect ratio may affect judgements.

## Star ratings

Cy2Osu! estimates difficulty from note density, simultaneous presses, sustained holds, reading time, note size and timing precision. Both views share the same rating. Easy, Half Time, Double Time, Hard Rock and changes to AR or OD affect stars. HP and No Fail only affect survival and scoring. The star scale is experimental and specific to this ruleset.

When several notes appear together, the calculator gives more weight to notes that share more preview time. Nearby heads add extra weight because they are harder to distinguish. This adjustment is capped at 8% of each note’s effort. Half Length and Double Length can affect the rating by changing the spacing between heads.

After that adjustment, the scale adds 15% to the portion of the rating above 3★. For example, 6★ becomes 6.45★ and 8★ becomes 8.75★. This final scaling step leaves ratings at or below 3★ unchanged.

## Score multipliers

Cy2Osu! uses osu!standard multipliers for matching mods. Hold Off follows osu!mania. These defaults were verified with lazer 2026.1215.0.

| Mod | Default multiplier |
| --- | ---: |
| Easy with 2 extra lives | 0.80× |
| No Fail | 0.50× |
| Half Time at 0.75× speed | 0.55× |
| Hard Rock | 1.09× |
| Double Time at 1.50× speed | 1.23× |
| Traceable | 1.02× |
| Flashlight | 1.20× |
| Traceable with default Flashlight | 1.224× |
| Difficulty Adjust with no changes | 1.00× |
| Autoplay | 1.00× |
| Hidden | 1.04× |
| Hold Off | 0.90× |
| Target Practice | 0.01× |
| Synesthesia | 0.99× |
| Accuracy Challenge, Double Length, Half Length, Mirror, Cinema, Muted, Freeze Frame, Grow or Deflate individually | 1.00× |

Difficulty Adjust uses osu!standard’s [score multiplier calculation](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Osu/Scoring/OsuScoreMultiplierCalculatorV2.cs). It compares enabled settings with the source difficulty. Moving a slider in either direction can lower the multiplier. For example, changing only OD from 5 to 5.5 gives 0.75×.

Changing playback speed or adding extra lives beyond the default updates the multiplier. Adjust pitch has no effect on scoring. Most compatible multipliers multiply together, so Hard Rock with default Double Time gives 1.3407×. Hidden with Grow or Deflate and Flashlight with Freeze Frame use lazer's special combination calculations.

## Controls and scoring

In Cy2Osu! settings you can rebind the four primary inputs, the mode switch and both keys for each direction. Other letters, numbers, punctuation, arrows, editing and navigation keys, and the numeric keypad work automatically as hit keys.

Each note uses lazer's judgement effects, with osu!standard's Argon animations by default. Hover over **Accuracy** in song select to see the timing windows for the current map and mods. Cy2Osu! uses osu!standard's Great, Ok and Meh windows for **Perfect**, **Good** and **Meh** respectively. Higher Accuracy (OD) gives you less time. These limits apply equally to early and late presses at normal speed.

| Accuracy | Perfect | Good | Meh |
| --- | ---: | ---: | ---: |
| 5 | ±49.5 ms | ±99.5 ms | ±149.5 ms |
| 6 | ±43.5 ms | ±91.5 ms | ±139.5 ms |
| 10 | ±19.5 ms | ±59.5 ms | ±99.5 ms |

An unplayed chain link earns **Meh** in every view. Other unplayed notes show **Miss**. Taps show **EARLY** in blue or **LATE** in orange with the difference in milliseconds. Taps within 15 ms show **ON TIME**.

Short and long holds show **EARLY** or **LATE** only when the first press earns **Meh**. Perfect and Good presses have no timing label. Holding through the end keeps the press grade. Releasing early caps that grade according to how much of the note you held. Time before the note starts doesn't count.

| Portion held before an early release | Best possible grade |
| --- | --- |
| 50% or less | Miss |
| More than 50% but less than 90% | Meh |
| 90% or more | Good |

Automatic catches award Perfect without a key timing label. Lazer’s hit-error meter records final judgements, including the end of a hold.

### Timing Distribution

On the results screen, bars left of zero show early presses and bars right of zero show late presses. **Average Hit Error** gives the average timing bias in milliseconds. **Unstable Rate** measures timing spread. Lower values mean more consistent timing.

The graph uses the initial press for successful holds, even if an early release lowered the final grade. It also includes taps and manually hit links. Misses, automatic catches and unpressed links are excluded. The bars use osu!standard’s colours for the equivalent timing windows. New local recordings save these samples with the replay. For older recordings, watch the replay to generate a fresh results panel.

For both hold types, press when the line reaches the head and hold until the white progress ring closes. Short bars fade in over 72% of the approach time (720 ms by default) at full length and width with both ends fixed. Long bars fade in over 36%. Each short bar extends up to 32 scaled playfield units beyond its timed length, stopping at the top or bottom boundary. Its fill and progress ring finish together at the original release time. Short bars normally reach 75% opacity. A press brightens the bar to 100% over 60 ms, then it settles back over 150 ms. The bar and head fade out in place over 160 ms on success or 240 ms on a miss, including a missed early release. The fill uses the note colour with 50% less saturation and 40% more brightness. The striped long-hold bar opens gradually to its full playing width by the beat. Pressing early keeps the opening animation running. The bar narrows slowly at first, then quickly contracts to 25% of its playing width at release. It shrinks from 18 to 2 scaled units over the next 160 ms.

**Double notes** appear as two heads on the same horizontal line. Press any two different hit keys together (for example, D + K). For double holds, keep both down until the rings close. Each side scores independently. Repeating one key cannot clear both heads. For mixed chords, presses are assigned from left to right. Autoplay starts in Cy2.

## Install Cy2Osu!

Use **osu!(lazer)** on desktop. You'll need `osu.Game.Rulesets.Cy2Osu.dll` built for a compatible version of lazer. If you have the source code, [build the DLL](#build-and-verify) first.

1. In lazer, open **Settings → Open osu! folder**. Keep that folder open and quit lazer.
2. Open the `rulesets` subfolder, creating it if needed. Copy only `osu.Game.Rulesets.Cy2Osu.dll` directly into it. Linux uses the same DLL as Windows and macOS.
3. Reopen lazer and look for the Cy2Osu! icon in the ruleset selector.

If you prefer to open the folder yourself, use the [default data location](https://osu.ppy.sh/wiki/en/Client/Release_stream/Lazer/File_storage) for your installation. If you moved your data, use the folder opened by lazer.

| Platform | How to open the rulesets folder |
| --- | --- |
| Windows | Press **Win + R**, paste `%APPDATA%\osu\rulesets` and press **Enter**. |
| Linux (AppImage or native) | In your file manager, press **Ctrl + L** and enter `~/.local/share/osu/rulesets`. |
| Linux ([Flatpak](https://github.com/flathub/sh.ppy.osu#where-is-the-game-directory-located)) | Press **Ctrl + L** and enter `~/.var/app/sh.ppy.osu/data/osu/rulesets`. |
| macOS | In Finder, press **Shift + Command + G** and enter `~/Library/Application Support/osu/rulesets`. |

**Missing icon?** Check that the DLL is directly inside the active `rulesets` folder. If lazer just updated, rebuild against the new version and replace the DLL while lazer is closed. To uninstall, quit lazer and remove just that DLL.

## Play your first map

1. Select **Cy2Osu!** using the split circle with a bold horizontal line extending past both sides. Enable **Show converted** in song select.
2. Choose an osu!standard difficulty. In Cy2, tap **D** or **F** when the line reaches a note. Hold the key for notes with a bar and press **M** to try Cy2catch.

### Optional mania practice maps

If a native mania difficulty is hidden by song select, export its set as an `.osz` from lazer. With Python 3 installed, run the command for your platform in this project folder, replacing the example path.

**Windows (PowerShell)**

```powershell
py -3 .\bridge.py "C:\Maps\set.osz"
```

**Linux and macOS**

```sh
python3 bridge.py "/path/to/set.osz"
```

Import the resulting **set.cy2.osz** into lazer and search for the **Cy2** difficulty. The helper makes a separate practice copy tagged as standard for filtering, resets online IDs, preserves hold data, and omits storyboards and non-mania difficulties. Use it locally with maps you can use. It leaves the original archive intact and refuses to overwrite output. The practice copy is intended only for this ruleset.

## Build and verify

Install the .NET 10 SDK and run the commands from the repository root. The build uses the folder containing your installed client's `osu.Game.dll` and `osu.Framework.dll` as `LazerDir`. The output is `Cy2Osu/bin/Release/net10.0/osu.Game.Rulesets.Cy2Osu.dll`. Follow the [installation steps](#install-cy2osu) above to play.

### Windows (PowerShell)

Search for `osu.Game.dll` under `%LOCALAPPDATA%\osulazer` in File Explorer. If several versions appear, use the folder matching your running client. Replace `C:\Games\lazer` with that folder.

```powershell
dotnet build Cy2Osu/Cy2Osu.csproj -c Release "-p:LazerDir=C:\Games\lazer"
```

### Linux

- **AppImage** — In the folder containing your AppImage, run `./osu.AppImage --appimage-extract` using its actual filename. Then run `find "$PWD/squashfs-root" -name osu.Game.dll`.
- **Flatpak** — Run `find "$(flatpak info --show-location sh.ppy.osu)/files" -name osu.Game.dll`.

From the repository root, replace `/path/to/lazer` with the absolute path to the folder containing `osu.Game.dll`.

```sh
dotnet build Cy2Osu/Cy2Osu.csproj -c Release "-p:LazerDir=/path/to/lazer"
```

### macOS

Developed on Apple Silicon with .NET SDK 10.0.405 and lazer 2026.1215.0. The default `LazerDir` is `/Applications/osu!.app/Contents/MacOS`. Run the first command for the headless tests. The second also checks a beatmap you supply.

```sh
./check.sh
./check.sh "/path/to/difficulty.osu"
```

To install from Terminal with the default data location, quit lazer and run the following commands.

```sh
mkdir -p "$HOME/Library/Application Support/osu/rulesets"
cp Cy2Osu/bin/Release/net10.0/osu.Game.Rulesets.Cy2Osu.dll "$HOME/Library/Application Support/osu/rulesets/"
```

Tests run a headless playfield and optionally decode supplied files through lazer's playable beatmap pipeline. An argument beginning with @ reads a list of file paths, one per line.

## Package a desktop release

Use Python 3.9+ and the .NET 10 SDK. Set `LazerDir` to the absolute path of the compatible client assemblies, using the platform instructions above. The macOS default is detected automatically. Run `python3 release.py` or `py -3 release.py` on Windows. Add `@maps.txt` to include a list of absolute beatmap paths.

The script stages public source files in a temporary folder, builds with warnings treated as errors, checks the assembly and runs the headless tests. It writes the standalone DLL, desktop ZIP, matching source ZIP and SHA-256 list under `dist/Cy2Osu-1.1.1/`. Publish the matching source alongside the binary. Do not upload the build output folder or the entire working directory.

## Gameplay details

- Four beats per sweep by default, two with Double Length or eight with Half Length, continuous through tempo changes. Slider velocity changes do not affect the judgement line.
- Each osu!standard slider becomes a continuous hold through its final span. Slider ticks and reverse arrows add no extra presses or judgements. The judgement line’s own turns determine the hold style.
- On osu!standard maps, isolated combo starts and every eighth beat on the sweep grid can become doubles. Generated doubles are spaced at least four beats apart. The converter leaves 180 ms clear before and after the entire note, skips links and existing chords, and never generates triples. Native mania patterns keep their original timing.
- The converter keeps the first four notes starting at each timestamp. Holds started earlier do not use up those four slots.
- The converter shifts crowded notes horizontally before play. Timing and height stay fixed. It reserves space for holds and judgement text. In extremely dense runs, notes at different times may overlap when no gap is available. Simultaneous heads stay separate.
- Holding a key never counts as a second press.
- Four or more consecutive single taps no more than 140 ms and 30% of the field apart become catch links in Cy2catch.
- Short holds use mauve (`#A15A8B`) for upward travel and red (`#904948`) for downward travel. When a hold crosses one turn, the line must travel more than one normal note radius on each side of the turn for the bar to appear gold. Otherwise the short bar follows the longer movement. A hold that barely crosses both ends of a single sweep also stays short. The game uses the same reference size across resolutions and Hard Rock. Hold until the original release time in every case.
- M toggles the yellow catch strip. The judgement line stays full width in both modes.
- Original geometric graphics. Custom skin support and tuning the chart patterns and hit windows are future work.

## References

Cy2Osu! uses lazer's [Traceable mod](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Osu/Mods/OsuModTraceable.cs) and [Flashlight overlay](https://github.com/ppy/osu/blob/master/osu.Game/Rulesets/Mods/ModFlashlight.cs). The oval tracks the line directly. Hold dimming follows [osu!standard's Flashlight](https://github.com/ppy/osu/blob/master/osu.Game.Rulesets.Osu/Mods/OsuModFlashlight.cs) with holds in place of slider tracking.

The [osu! wiki on game modes](https://osu.ppy.sh/wiki/en/Game_mode) describes desktop rulesets. See [converts](https://osu.ppy.sh/wiki/en/Beatmap/Converts) for native conversion behaviour and [ppy/osu](https://github.com/ppy/osu) for the ruleset templates and API.

## License

Cy2Osu! is licensed under the [GNU General Public License, version 3 only](LICENSE) (`GPL-3.0-only`).

If you distribute a modified version, you must license it under GPLv3. If you share a compiled DLL, you must also make the corresponding source code available to recipients under the terms of the license.
