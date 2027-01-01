**Norvinsk Greenhouse 1.0.0 · From Seed to Table**

Windows · Single-player SPT 5.0.0 and 5.0.1 · EFT 1.3.5.1-48982

Download `NorvinskGreenhouse-1.0.0-SPT5.0-EFT48982.zip` from Assets. It contains the client, server, guides and optional offline tools. Compare it with the accompanying SHA-256 file before installing.

[See the greenhouse in game](Forge-EN.md)

### What changed

- **Four new crops.** Buy garlic cloves, radish seeds, sweet pepper seeds and strawberry seedlings from Jaeger at loyalty level 1. Peppers and strawberries each give three harvests. Choose lettuce or strawberries in H1 and grow mini cucumbers in H2.
- **Four new dishes.** Make Russian-style fried potatoes with garlic, a pickled trio, lecho or strawberries with condensed milk at the Nutrition Unit.
- **Six plots.** Grow four soil crops and two hydroponic crops at the same time. Each plot has its own harvest.
- **Two entrances.** The standard room is by the Gym. The optional Hideout Extensions layout connects to Far Room and targets the [SPT 5.0 port at 79ac54e](https://github.com/Hazeofdream/HideoutExtensions/tree/79ac54ecc8fad0b47d8a03086fb6bd9b0ab926ea) with its default floor plan. We tested the standard layout on both SPT versions and HE on 5.0.0.
- **Harvests in hand.** Bite into a carrot or mini cucumber, pick strawberries from a paper bag and eat borscht with a spoon. Food disappears in stages. You can see all three in the [Shoreline clip](Forge-EN.md#lunch-on-shoreline), recorded on Low.

### Compatibility

Includes the stash and local Fika Hideout fixes from 0.10.7 r3. We tested the local Hideout with Fika 3.0.0 on SPT 5.0.0. Co-op raids, remote servers and running Fika and HE together remain unverified.

**Known issue.** In our SPT 5.0.0 tests, dragging items between open bags sometimes hitched about every five seconds with the generator running. We also saw this with both Greenhouse and Fika removed. The cause is still open.

### Updating from 0.10.7, including r3

Close the game, launcher and server. Back up all profiles and settings outside SPT. Move the three old Greenhouse folders out of SPT, install both 1.0.0 plugins together and transfer any custom settings to the two new server JSON files. Run the 1.0.0 Check-Saves.ps1 tool before removal. Restore the matching backup if you return to an older version.

Existing crops and orders use the same IDs. To protect your progress, keep your pre-update profiles and their matching mods together.

[Installation and saves](../Greenhouse-Release/README-en.md) · [Chinese guide](Forge-CN.md) · [Source](https://github.com/Elespine331/Norvinsk-Greenhouse/tree/v1.0.0)
