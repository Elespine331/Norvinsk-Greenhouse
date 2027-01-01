# Norvinsk Greenhouse 1.0.0

[中文说明](README.md) · Windows · Single-player SPT 5.0.0 and 5.0.1 · EFT 1.3.5.1-48982

Build a greenhouse in your Hideout, run six plots at once and cook what you grow. Version 1.0.0 adds four crops and four meals, bringing the total to 13 crops, 11 dishes and 8 barters.

**Updating from 0.10.7, including r3?** Close the game, launcher and server. Back up the **entire** `SPT_Runtime\user\profiles` folder and your mod settings outside SPT. Move the three old Greenhouse folders listed under [Install](#install) out of SPT. Older clients may be in `BepInEx\plugins\GreenhouseLab`. Keep your other mods in place. Install the new client, server and guides together, then transfer your custom settings into the two new JSON files before starting the server. Keep the backup and its matching mod versions. An older build cannot handle new crops and orders.

**Requirements.** Use Windows with SPT 5.0.0 or 5.0.1 and EFT 1.3.5.1-48982. We tested the standard room on both SPT versions and Hideout Extensions on 5.0.0. The standard room needs no extra mod. The interface and item descriptions follow the game language, with English, Chinese and Russian available and English as the fallback. The optional PowerShell tools use Chinese.

## Growing the four new crops

Jaeger sells all four at loyalty level 1. Use potting mix on soil plots. At greenhouse level 3, choose lettuce or strawberries in H1. H2 still grows mini cucumbers. Each cycle takes a full 0.6 L water bottle and fresh mix or hydroponic nutrients. Later cycles reuse the plant.

| Crop | Plot | First cycle | Produce per cycle | Cycles | Saved stock |
| --- | --- | ---: | ---: | ---: | ---: |
| Garlic | Soil | 4 h | 3 | 1 | 6 cloves |
| Radish | Soil | 2 h | 3 | 1 | 6 packets |
| Sweet pepper | Soil | 6 h | 2 | 3 | 5 packets |
| Strawberry | H1 | 7 h | 2 | 3 | 4 seedlings |

These are the base yields before saving seeds. Saving stock costs one portion. The second and third pepper and strawberry cycles take four hours each before bonuses. G-02 applies to one soil cycle.

### Four new dishes

Use one of each ingredient. The times below are before crafting bonuses. The level in the table is the kitchen requirement. To grow your own mini cucumbers or strawberries, you also need Greenhouse level 3.

| Dish | Nutrition Unit | Ingredients | Time | Servings |
|---|---:|---|---:|---:|
| Russian-style fried potatoes with garlic | 1 | Raw potato, garlic, onion | 14 min | 3 |
| Pickled trio | 1 | Radish, mini cucumber, dill | 12 min | 2 |
| Lecho | 2 | Sweet pepper, cherry tomatoes, onion | 24 min | 3 |
| Strawberries with condensed milk | 3 | Strawberries, condensed milk | 10 min | 2 |

### Eating in a raid

Your PMC bites straight into carrots and mini cucumbers, takes small fruit, cut vegetables and herring crackers from a paper bag, and uses a spoon for soups, salads and other boxed dishes. Both grades of each crop share the same animation.

Each item still counts as one serving. If you cancel after your PMC has started a bite, the game can finish that bite and consume the whole serving. Check your inventory before trying again.

## Install

1. Close the game, launcher and server. Locate the SPT folder that contains EscapeFromTarkov.exe, BepInEx and SPT_Runtime. Make a private backup of the entire `SPT_Runtime\user\profiles` folder and your mod settings outside the game folder.
2. Compare the ZIP with its companion SHA-256 file. Extract it into a separate empty directory. Keep the paths below intact. Check the compatibility notes before replacing any older installation.
3. Install both halves of the same release together. No character wipe is needed.

| Folder relative to the SPT root | Contents |
|---|---|
| `BepInEx\plugins\NorvinskGreenhouse\` | NorvinskGreenhouse.dll, JRS-LICENSE.txt with 75 maps in Resources\Surfaces and 378 plant models plus 4 maps in Resources\Crops |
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

Start the server and look for `[Norvinsk Greenhouse] Server 1.0.0 loaded`. Once the server is ready, use the matching launcher. Look in `BepInEx\LogOutput.log` for `Norvinsk Greenhouse 1.0.0 | EFT 48982` and `Greenhouse item icons loaded: 54`. If only one half loads, quit and check the installation before playing.

Finish dismantling the Defective Wall, including the final completion step in the Hideout. The room must reach stage 6 even if the Gym is already available. Look for the sprout next to the Gym on the bottom bar. A new greenhouse starts at 00. Open the build or upgrade screen to check the exact materials and available quantities. Confirming the handover consumes everything shown, including tools.

| Level | Requirements | Time | Unlocks |
|---|---|---:|---|
| 01 | Defective Wall 6, Gym 1, Generator 1, Nutrition Unit 1 | 1 h | Soil beds 01A and 01B for ten crops |
| 02 | Greenhouse 1, Workbench 2, Water Collector 2 | 4 h | Soil beds 02A and 02B |
| 03 | Greenhouse 2, Generator 2, Illumination 3, Medstation 2, Nutrition Unit 2 | 12 h | Lettuce or strawberries in H1, mini cucumbers in H2, propagation bench |

Construction continues offline without power. Reopen the Hideout to complete it. You can return to the planting screen and use your existing beds during upgrades.

### Planting and cooking

1. Open the sprout on the Hideout bar. The left column shows all six plots, including locked plots. Select an empty one to see just its recipes. For a first crop, buy garlic cloves and potting mix from Jaeger, add a full 0.6 L water bottle and select garlic in 01A. Click **Start**, review the items and confirm the handover.
2. **G-02 is optional.** If you have a packet, select **G-02** under a soil crop's name to preview the extra ingredient, half the growing time and twice the produce. Click **Remove** to return to the standard recipe. Changing plots clears the preview. Only a confirmed boosted handover spends the packet, for that cycle alone. Hydroponics cannot use it.
3. Leave the generator on. Crops keep growing offline while powered, and pause when power runs out. Propagation also needs power. Hydroponics requires a Water Collector or a usable water filter in your stash, plus the water and nutrients for the recipe.
4. Once a crop reaches halfway, use **Tend** before it ripens for one hand-selected portion. G-02 gives one such portion even without tending. These portions count towards the displayed total.
5. The active recipe appears first. A red cross under a paid ingredient shows what is missing from your stash now. The growing crop needs no second payment. When ready, click **Get items** to take the full harvest, or choose the planting stock option in the bottom bar and confirm to trade one portion for future planting material. You can leave a ripe crop until you have space.
6. If the plot says **Next crop**, supply fresh water and mix or nutrients to start another cycle on the same plant. The plot becomes available for a different crop after its final harvest.

At the standard entrance near the Gym, aim at the wall switch and use your interaction key (default **F**). Inside, aim at an unlocked plot and use the same key to open it. For the optional HE entrance, see [Room layouts](#room-layouts).

**Extracting seeds.** At **Nutrition Unit level 1**, you can use one tray of cherry tomatoes or one portion of mini cucumbers to make five packets of seeds for that crop. **Greenhouse level 3** unlocks the propagation bench for all thirteen crops. The same two recipes take five minutes at either station before crafting bonuses. Both stations accept only ordinary produce for propagation. Use raw potatoes for seed stock.

**Cooking meals.** The Nutrition Unit uses ordinary vegetables first and accepts choice produce of the same kind when needed. You can mix grades without changing cooking time or yield.

**Norvinsk borscht** requires a level 3 Nutrition Unit. Combine one beet, one cabbage, one bunch of dill and one small can of beef stew. A pot makes three servings in 40 minutes before crafting bonuses.

### Room layouts

- **Standard.** The door is off the Gym. Use the switch on either side of the door.
- **Hideout Extensions (HE).** Physical room integration targets the [SPT 5.0 port](https://github.com/JRS-Mods/HideoutExtensions/pull/2), version 2.0.0 at [revision 79ac54e](https://github.com/Hazeofdream/HideoutExtensions/tree/79ac54ecc8fad0b47d8a03086fb6bd9b0ab926ea), with the default layout. HE is optional and distributed separately. Complete **Far Room** to reach the greenhouse through the HE door. In HE's overview, F7 belongs to the floor plan editor.
- **No room yet?** Use the sprout to manage your plots while Far Room is unfinished. The physical room can also stay hidden if the layout conflicts or the revision is unsupported. Check the client log and confirm that HE loaded correctly before changing any files. Keep the mods your profile depends on.

### Compatibility

The 0.10.7 r3 stash and local Fika Hideout fixes are included. Do not assume support for co-op raids, remote servers, K9 Companion, custom HE floor plans or other HE versions. For a missing room, check for duplicate DLLs, mismatched client and server versions, and other mods that change the Gym wall. Room openings are created in memory. The original game scene files stay on disk unchanged.

For an issue report, include your SPT and game versions, the Greenhouse version shown by each plugin, other Hideout mods, graphics preset, plot ID and steps to reproduce the problem. Share only the relevant log excerpt after removing personal information. Keep profiles and credentials private.

## Settings and compatibility

### Client graphics

After the first launch, close the game and edit `Graphics` under `[Performance]` in `BepInEx\config\com.elespine233.norvinskgreenhouse.cfg`. Restart the client to apply changes. This setting affects only the greenhouse mod.

- `Auto` (default) selects Low if the client reports up to 4096 MB of video memory or up to 16384 MB of system memory. If neither value is available, it selects Full.
- `Low` halves the width and height of 36 large surface maps, simplifies crop geometry and uses the existing lower-detail hardware models. It also uses smaller textures for food in your hands. All eating animations and bite stages remain visible. Signs, icons and inspection models keep their original resolution.
- `Full` retains the original detail. Both presets spread loading across frames. Plants may appear one plot at a time when you enter the Hideout. Item models load on demand and expire from the cache after about 20 seconds of inactivity.

The package contains prebuilt plant meshes. The client loads only the models needed for the current preset, plot and growth stage. In Low, diagonal soil plots can share a mesh for the same crop and stage. The last plot to stop using a mesh releases it. Keep both preset folders in `Resources\Crops` so you can switch presets without reinstalling.

The uninstall tool leaves this graphics preference in place. To reset it, close the game and move the above `.cfg` file out of the config folder.

### Server settings

Edit the UTF-8 JSON files beside the server DLL while the server is stopped. Preserve field names and restart to apply changes.

- `Harvest-market.json` defaults to `ProtectVanillaFive=true`. It keeps both advanced textbooks, the GPS signal amplifier, current converter and microcontroller board off the flea while preserving trader barters and quest requirements. With UltimateFlea, look for `Vanilla flea restrictions 5/5 active`. There is no need to edit its pool. Setting this option to false leaves those five items to the effective game and mod settings. Greenhouse food remains player-supplied either way.
- `G02-loot.json` defaults to `Enabled=true`. Chances per eligible ration crate, technical crate, toolbox and duffle bag are 250, 150, 100 and 25 parts per million respectively. Use integers from 0 to 1000000. One optional G-02 packet supplements the normal soil inputs for one cycle. It halves growing time and doubles produce. Seed yield stays the same.
### Older characters

The two plugins have shared an identifier since 0.10.3. Existing items, plots and orders keep their IDs. A character with outstanding crops, follow-up cycles or propagation jobs from 0.9 retains the minimum level needed to finish them. Stash items alone do not unlock levels.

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

Thanks to el_saucier, kumamoon and BeanMan456 for the stash and Hideout reports.

Original code is licensed under [MITNC-1.0](LICENSE.md). Artwork and writing remain all rights reserved. The overview interaction draws on K9 Companion by JRS. Keep `JRS-LICENSE.txt` beside the client DLL. See [notices and credits](NOTICES.md) for details. The package excludes the base game, SPT, third-party mod packages, profiles and login data.
