# Norvinsk Greenhouse 1.0.0

> [!IMPORTANT]
> The Forge closes on January 14, 2027. [GitHub Releases](https://github.com/Elespine331/Norvinsk-Greenhouse/releases) is now the main download page for Norvinsk Greenhouse. Please use [GitHub Issues](https://github.com/Elespine331/Norvinsk-Greenhouse/issues) to report bugs and share feedback.
>
> The Forge 将于 2027 年 1 月 14 日关闭。今后，温室的新版本和修复补丁主要在 [GitHub Releases](https://github.com/Elespine331/Norvinsk-Greenhouse/releases) 发布。遇到问题或有建议，欢迎到 [GitHub Issues](https://github.com/Elespine331/Norvinsk-Greenhouse/issues) 留言。

Grow 13 crops on six independent plots, cook 11 dishes at the Nutrition Unit and trade with Jaeger, Mechanic and Therapist.

[In-game tour](docs/Forge-EN.md) · [中文图文指南](docs/Forge-CN.md)

![Greenhouse in the Hideout](docs/assets/100-room.png)

[English player guide](Greenhouse-Release/README-en.md) · [Chinese guide](Greenhouse-Release/README.md) · [Release downloads](https://github.com/Elespine331/Norvinsk-Greenhouse/releases)

This version adds garlic, radishes, sweet peppers and strawberries. The first two soil plots unlock at Greenhouse level 1. At level 3, H1 can grow strawberries or lettuce and H2 grows mini cucumbers. The standard room is near the Gym. The optional [Hideout Extensions integration](Greenhouse-Release/README-en.md#room-layouts) targets one SPT 5.0 port and its default floor plan.

[What's new in 1.0.0](docs/Release-1.0.0.md) · [Level 3 overview](docs/assets/100-overview.png)

A carrot straight from the garden, strawberries from a paper bag and a spoonful of borscht. [See what your PMC takes to Shoreline](docs/Forge-EN.md#lunch-on-shoreline).

The standard layout was tested on SPT 5.0.0 and 5.0.1. Hideout Extensions testing used SPT 5.0.0 and build 79ac54e.

**Updating from 0.10.7?** Back up your profiles and settings, move the three old Greenhouse folders outside SPT and install both 1.0.0 plugins together. Keep a copy of your earlier mods with that backup. New items and orders may be unreadable on older builds.

## Build from source

1. Use a separate Windows SPT 5.0.0 installation paired with EFT 1.3.5.1-48982. Run SPT once so that `BepInEx\interop` exists. Close the game and server. The installer, game, interop assemblies, BepInEx and SPT server libraries are supplied locally and are excluded here.
2. Install the .NET 10 SDK and use Python 3.11 or newer. No Python packages or third-party mods are required. The SDK must include the ASP.NET Core targeting pack. Keep the supplied asset files intact.
3. In PowerShell at this repository's root, set the SPT folder to your own installation and build.

```powershell
$env:GREENHOUSE_SPT_ROOT = 'D:\SPT'
python -B .\Greenhouse-Release\package.py build
```

To select a particular SDK, append its full `dotnet.exe` path in quotes. The final line points to a fresh `dist` folder containing the ZIP and its SHA-256 file. The build reads references from the selected installation. It writes its output only to the source tree and never installs the package. For verification, compare the DLLs and the runtime file hashes listed in `NorvinskGreenhouse/Runtime.sha256`. Differences in SDK, local references or the zlib version may affect binary or archive hashes.

- `Greenhouse` contains the IL2CPP client and embedded art files. The client reads graphics data from `.ghp` and `.ghl` files.
- `Greenhouse-Server` contains item registration, translations, barters, production, stock and progression.
- `Greenhouse-Release` contains packaging, settings, guides, optional offline PowerShell utilities and 75 external room surface maps. The JSON file `forge.json` records the release identity. Keep the GUID stable across updates. The paired DLLs must use the same version.
- The ZIP contains both halves. Use the player guide to install them together.

### Verify the 1.0.0 binaries

The release client and server were built at different points in testing. The final changes affected only the client. Both source trees are included here. The .NET SDK embeds the build revision in each DLL. To reproduce the two published DLLs from the release tree with the same informational versions, run these commands after setting GREENHOUSE_SPT_ROOT above. The release used SDK 10.0.303 and the SPT 5.0.0 references.

~~~powershell
dotnet build Greenhouse/Greenhouse.csproj -c Release "-p:GameRoot=$env:GREENHOUSE_SPT_ROOT" -p:SourceRevisionId=082f2662bb81ca547e20790248968a18eceddf25 -p:UseSharedCompilation=false -t:Rebuild
dotnet build Greenhouse-Server/Harvest.csproj -c Release "-p:GameRoot=$env:GREENHOUSE_SPT_ROOT" -p:SourceRevisionId=96a7b095968effc8d5a22835f7c137ca3afc8658 -p:UseSharedCompilation=false -t:Rebuild
Get-FileHash Greenhouse/bin/Release/net10.0/NorvinskGreenhouse.dll, Greenhouse-Server/bin/Release/net10.0/Norvinsk.Harvest.dll
~~~

Compare these hashes with the matching lines in the downloaded Runtime.sha256. The optional asset tooling in Greenhouse-Baker/Handheld uses Pillow. The normal package build reads the prebuilt hand textures instead.

## Plant models

`Greenhouse-Baker` runs locally during packaging. It writes 245 Full and 133 Low binary glTF 2.0 models plus four shared RGBA maps. The client loads the prebuilt models at runtime. You can also run `dotnet run --project Greenhouse-Baker/Baker.csproj -c Release -- Plants` from the repository root with a fresh output folder.

To inspect a pose in Blender, import a GLB from `Resources/Crops/Full` or `Resources/Crops/Low`. Each file contains an entire plot in metres, relative to the plot anchor. The GLB materials give a color preview. Unity supplies the shared textures and shaders at runtime. Material names and the original UV layout identify the surfaces.

To replace an individual pose, put its edited GLB under `Greenhouse-Baker/Overrides/Full` or `Greenhouse-Baker/Overrides/Low` with the same filename. Keep a single mesh with applied transforms, no parent, no animation, one triangle primitive per original material and unchanged material names. Export normals, tangents and UVs with tightly packed float streams and unsigned 16-bit or 32-bit indices. Leave compression and extensions off. For the standalone command, append `Greenhouse-Baker/Overrides` as the second argument. The package builder checks the supported subset with the client reader.

## Terms

Project credit · Norvinsk Greenhouse

Forge profile · [Elespine233](https://sp-mod.com/user/121682/elespine233)

Read [LICENSE.md](LICENSE.md) and [NOTICES.md](NOTICES.md). MITNC-1.0 covers original code. Artwork and writing retain separate rights. The [original JRS MIT notice](Greenhouse/JRS-LICENSE.txt) remains in place.
