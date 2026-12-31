# Norvinsk Greenhouse 0.10.7 · A Place to Call Home

[中文说明](README.md) · Windows · SPT 5.0.0 single player · EFT 1.3.5.1-48982

Build a greenhouse behind the Gym. Start with two soil beds and expand to four beds, two hydroponic racks and a propagation bench. Save seeds from nine crops, prepare seven dishes at the Nutrition Unit and trade your harvest through eight barters.

## 0.10.7 revision 3 (r3)

After you left the Hideout, the greenhouse could keep looking for its closed overview every few seconds. It now reads the game's registered screen directly. This fixes a recurring hitch in the stash, even before you build the greenhouse.

**Already on 0.10.7?** Use the ZIP with `-r3-` in its name and update both halves together. Both plugins still report 0.10.7. Back up your profiles and settings first. No wipe or rebuild is needed.

Fixed a missing greenhouse in the Hideout with Fika installed. We checked the entrance, management panel and existing plots on a local Fika 3.0.0 setup. You can keep your current greenhouse. Thanks to el_saucier for the report.

Fixed recurring frame spikes with backpacks and nested containers open in the stash or in a raid. The mod now tracks individual inspection panels only for greenhouse items. This also benefits players who have yet to build the greenhouse. Existing profiles require no migration. Thanks to kumamoon and BeanMan456 for the reports.

**No third-party mod is required.** The mod uses the components bundled with SPT. Keep any other mods your character already needs. Greenhouse controls, messages and item descriptions are available in Chinese, English and Russian. The interface follows the game language and falls back to English. The optional offline tools use Chinese. Co-op raids, remote servers, other builds and modified Hideouts are untested.

## Install

1. Close the game, launcher and server. Locate the SPT folder that contains EscapeFromTarkov.exe, BepInEx and SPT_Runtime. Make a private backup of the entire `SPT_Runtime\user\profiles` folder and your mod settings outside the game folder.
2. Compare the ZIP with its companion SHA-256 file. Extract it into a separate empty directory. Keep the paths below intact. Check the compatibility notes before replacing any older installation.
3. Install both halves of the same release together. No character wipe is needed.

| Folder relative to the SPT root | Contents |
|---|---|
| `BepInEx\plugins\NorvinskGreenhouse\` | NorvinskGreenhouse.dll, JRS-LICENSE.txt with 75 maps in Resources\Surfaces and 254 plant models plus 4 maps in Resources\Crops |
| `SPT_Runtime\user\mods\Norvinsk-Harvest\` | Norvinsk.Harvest.dll and two JSON settings files |
| `NorvinskGreenhouse\` | Both guides, licenses, Runtime.sha256 and the optional Tools folder |

### Checked first install

Open Windows PowerShell 5.1 or PowerShell 7 in the **extracted folder**. Replace D:\SPT with your SPT root. Run one line at a time. Stop if any step fails.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Check -SptRoot "D:\SPT"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Install -SptRoot "D:\SPT"
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Verify -SptRoot "D:\SPT"
```

Check inspects the game version, package and known conflicts without writing anything. Install refuses existing copies and linked paths. It backs up profiles, including subfolders, to `NorvinskGreenhouse-Backups\Install-<timestamp>-<id>\profiles` under SPT. If no profiles directory exists, it records that fact. It then verifies the staged files before placing them in the game. Verify allows changes to the two JSON files.

### Manual install

If your system blocks the scripts, make your own backup and merge the three folder trees above into the SPT root. Preserve all unrelated files. Stop if prompted to replace existing files. Check for accidental nesting. Manual copying does not create a backup.

## First launch

Start the server and look for `[Norvinsk Greenhouse] Server 0.10.7 loaded`. Once the server is ready, use the matching launcher. Look in `BepInEx\LogOutput.log` for `Norvinsk Greenhouse 0.10.7 | EFT 48982` and `Greenhouse item icons loaded: 38`. If only one half loads, quit and check the installation before playing.

Finish dismantling the Defective Wall, including the final completion step in the Hideout. The room must reach stage 6 even if the Gym is already available. Look for the sprout next to the Gym on the bottom bar. A new greenhouse starts at 00. Open the build or upgrade screen to check the exact materials and available quantities. Confirming the handover consumes everything shown, including tools.

| Level | Requirements | Time | Unlocks |
|---|---|---:|---|
| 01 | Defective Wall 6, Gym 1, Generator 1, Nutrition Unit 1 | 1 h | Soil beds 01A and 01B for seven crops |
| 02 | Greenhouse 1, Workbench 2, Water Collector 2 | 4 h | Soil beds 02A and 02B |
| 03 | Greenhouse 2, Generator 2, Illumination 3, Medstation 2, Nutrition Unit 2 | 12 h | Lettuce and mini cucumber racks, propagation bench |

Construction continues offline without power. Reopen the Hideout to complete it. You can return to the planting screen and use your existing beds during upgrades.

### Planting and cooking

Select a free soil bed from the dropdown at the top of the greenhouse. The bed number beside each planting recipe updates to match. In first person, press F8 near the door, then aim at an active bed or rack and use the game's interaction key.

Growing crops and using the propagation bench require power. Jaeger sells seed stock and supplies. Use a full 0.6 L water bottle and either potting mix for soil or nutrient concentrate for hydroponics. Harvest or save seeds when ripe.

**Extracting seeds.** At **Nutrition Unit level 1**, you can use one tray of cherry tomatoes or one portion of mini cucumbers to make five packets of seeds for that crop. **Greenhouse level 3** unlocks the propagation bench for all nine crops. The same two recipes take five minutes at either station before crafting bonuses. Both stations accept only ordinary produce for propagation. Use raw potatoes for seed stock.

**Cooking meals.** The Nutrition Unit uses ordinary vegetables first and accepts choice produce of the same kind when needed. You can mix grades without changing cooking time or yield.

**Norvinsk borscht** requires a level 3 Nutrition Unit. Combine one beet, one cabbage, one bunch of dill and one small can of beef stew. A pot makes three servings in 40 minutes before crafting bonuses.

### Greenhouse controls

| In game | Action |
|---|---|
| 温室 · 建造 · 升级 | Greenhouse · Build · Upgrade |
| 种植 · 照料 | Plant · Tend |
| 采收 · 留种 · 确认留种 | Harvest · Save seeds · Confirm seed saving |
| 种料繁育 · 营养部 | Propagate · Nutrition Unit |
| 施工中 · 设施详情 | Under construction · Facility details |

## Settings and compatibility

### Client graphics

After the first launch, close the game and edit `Graphics` under `[Performance]` in `BepInEx\config\com.elespine233.norvinskgreenhouse.cfg`. Restart the client to apply changes. This setting affects only the greenhouse mod.

- `Auto` (default) selects Low if the client reports up to 4096 MB of video memory or up to 16384 MB of system memory. If neither value is available, it selects Full.
- `Low` halves the width and height of 36 large surface maps, simplifies crop geometry and uses the existing lower-detail hardware models. Signs, icons, item previews and food in your hands keep their original resolution.
- `Full` retains the original detail. Both presets spread loading across frames. Plants may appear one plot at a time when you enter the Hideout. Item models load on demand and expire from the cache after about 20 seconds of inactivity.

The package contains prebuilt plant meshes. The client loads only the models needed for the current preset, plot and growth stage. In Low, diagonal soil plots can share a mesh for the same crop and stage. The last plot to stop using a mesh releases it. Keep both preset folders in `Resources\Crops` so you can switch presets without reinstalling.

The uninstall tool leaves this graphics preference in place. To reset it, close the game and move the above `.cfg` file out of the config folder.

### Server settings

Edit the UTF-8 JSON files beside the server DLL while the server is stopped. Preserve field names and restart to apply changes.

- `Harvest-market.json` defaults to `ProtectVanillaFive=true`. It keeps both advanced textbooks, the GPS signal amplifier, current converter and microcontroller board off the flea while preserving trader barters and quest requirements. With UltimateFlea, look for `Vanilla flea restrictions 5/5 active`. There is no need to edit its pool. Setting this option to false leaves those five items to the effective game and mod settings. Greenhouse food remains player-supplied either way.
- `G02-loot.json` defaults to `Enabled=true`. Chances per eligible ration crate, technical crate, toolbox and duffle bag are 250, 150, 100 and 25 parts per million respectively. Use integers from 0 to 1000000. One optional G-02 packet supplements the normal soil inputs for one cycle. It halves growing time and doubles produce. Seed yield stays the same.
- **Hideout Extensions** uses the same wall and corridor. Choose separate installations. The check blocks known copies and the client disables the greenhouse scene if it detects a conflict. Load order cannot resolve the overlap. Hideout Extensions 1.4.0 and 1.5.1, Hideout Interiors 1.0.0 and 1.2.0, and K9 Companion 1.5.2 target SPT 4.1.x. That K9 version also requires Hideout Extensions. BrighterInteriors is a separate lighting mod.
- Detection covers known conflicts only. Check duplicate DLLs, matching builds and layout changes if the room fails to load. The client reads local game data and forms the openings in memory. The original scene files stay untouched.
- **Upgrading**. Close the game, launcher and server. Back up all profiles and settings. Move the previous client, server and guide folders outside SPT. Older clients may be in `BepInEx\plugins\GreenhouseLab`. Install the complete new release and transfer any custom JSON settings before starting the game.
- Version 0.10.3 gives both plugins one identifier. Items, plots and orders keep their existing IDs. Outstanding 0.9 crops, follow-up cycles and propagation orders retain the minimum greenhouse level needed to finish. Items in your stash alone do not unlock levels.

## Connection and saves

The greenhouse uses SPT's existing session with your selected single-player server. Requests to `/norvinsk/bed01` contain the action, plot, panel state, recipe ID and start time. The server returns construction and growing progress, power and water status, yields, propagation jobs and relevant stash counts. Material handovers, production, collection and trades use the standard SPT flows. Greenhouse progress stays in the character profile.

The server connection is required to synchronize the greenhouse. The mod contacts no outside service. It has no analytics, automatic updates or additional downloads. The optional tools work locally to check files, back up saves and install or remove the mod.

## Uninstall or roll back

**Keep both halves installed while a character depends on them.** Emptying the stash can leave references in mail, trades, construction and orders. The tools never edit a character.

1. Close the game, launcher and server. Make a separate copy of your current profiles. In the SPT root run the first line below.
2. Check-Saves inspects the top-level JSON files in `SPT_Runtime\user\profiles` only. Exit 0 means no known records were found. Exit 1 indicates references, including possible historical entries. Exit 2 indicates an incomplete check or an empty directory. Other locations, cloud copies and archives are outside this check. Either 1 or 2 blocks automatic removal.
3. Only after a clean check and a backup, run the second line. Uninstall verifies both halves, backs up the profiles and moves both runtime folders into `NorvinskGreenhouse-Backups\Uninstall-<timestamp>-<id>\retired`. It leaves the guides and backups in place. For manual removal, perform the same checks, then move both runtime folders out of the game together. Move the old guides out before reinstalling.
4. To roll back, keep a separate copy of the current state, then restore the entire pre-install profiles directory and its matching mods and settings while offline. Do not merge old and new characters. Confirm the backup predates the greenhouse and recheck before removing both halves. **This rolls back all progress since that backup for every character.** Keep the mod installed if you need to keep your current progress.

```powershell
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Check-Saves.ps1
# Only after a clean check and a verified backup
powershell.exe -NoProfile -ExecutionPolicy RemoteSigned -File .\NorvinskGreenhouse\Tools\Manage.ps1 -Action Uninstall
```

## Credits and licensing

Norvinsk Greenhouse · Forge user [Elespine233](https://sp-mod.com/user/121682/elespine233)

Original code is licensed under [MITNC-1.0](LICENSE.md). Artwork and writing remain all rights reserved. The overview interaction draws on K9 Companion by JRS. Keep `JRS-LICENSE.txt` beside the client DLL. See [notices and credits](NOTICES.md) for details. The package excludes the base game, SPT, third-party mod packages, profiles and login data.
