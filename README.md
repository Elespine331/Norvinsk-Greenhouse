# Norvinsk Greenhouse

Build a greenhouse behind the Gym, grow nine crops, cook seven meals and bring your harvest to three traders. This repository contains the source for the Windows single-player release. The [English player guide](Greenhouse-Release/README-en.md) and [中文安装指南](Greenhouse-Release/README.md) cover backups, compatibility, setup, configuration, network use and removal.

## Building version 0.10.7 r3

Use `v0.10.7-r3` for the combined stash and local Fika Hideout fixes. The original `v0.10.7` tag is preserved. Both plugins still use version 0.10.7. The revision is identified by the ZIP filename and checksum.

The r3 ZIP contains the tested client and the unchanged original 0.10.7 server. Both were compiled from the sources in this tag before the respective release commits, so their assembly metadata contains `bf4f9b4` and `bc72ad2`, respectively. To reproduce those bytes with the same SDK and game references, use the following commands in a clean checkout after setting `GREENHOUSE_SPT_ROOT` as described below.

```powershell
dotnet build Greenhouse/Greenhouse.csproj -c Release "-p:GameRoot=$env:GREENHOUSE_SPT_ROOT" -p:SourceRevisionId=bf4f9b43eb1a295847836c642fe5327a18f2892c
dotnet build Greenhouse-Server/Harvest.csproj -c Release "-p:GameRoot=$env:GREENHOUSE_SPT_ROOT" -p:SourceRevisionId=bc72ad27fc907fa3950d54f88e729f68e55d6613
python -B Greenhouse-Release/package.py runtime
python -B Greenhouse-Release/package.py release
```

The last step writes to `Greenhouse-Release/dist`. For an ordinary build using your own revision metadata, follow these steps.

1. Use a separate Windows SPT 5.0.0 installation paired with EFT 1.3.5.1-48982. Run SPT once so that `BepInEx\interop` exists. Close the game and server. The installer, game, interop assemblies, BepInEx and SPT server libraries are supplied locally and are excluded here.
2. Install the .NET 10 SDK and use Python 3.11 or newer. No Python packages or third-party mods are required. The release was built with .NET SDK 10.0.303. The SDK must include the ASP.NET Core targeting pack. Keep the supplied asset files intact.
3. In PowerShell at this repository's root, set the SPT folder to your own installation and build.

```powershell
$env:GREENHOUSE_SPT_ROOT = 'D:\SPT'
python -B .\Greenhouse-Release\package.py build
```

To select a particular SDK, append its full `dotnet.exe` path in quotes. The final line points to a fresh `dist` folder containing the ZIP and its SHA-256 file. The build reads references from the selected installation. It writes its output only to the source tree and never installs the package. For verification, compare both DLLs and the 338 runtime hashes inside the ZIP. Differences in SDK, local references or the zlib version may affect binary or archive hashes.

- `Greenhouse` contains the IL2CPP client and five embedded art files. The client reads graphics data from `.ghp` and `.ghl` files.
- `Greenhouse-Server` contains item registration, translations, barters, production, stock and progression.
- `Greenhouse-Release` contains packaging, settings, guides, optional offline PowerShell utilities and 75 external room surface maps. The JSON file `forge.json` records the release identity. Keep the GUID stable across updates. The paired DLLs must use the same version.
- The ZIP contains both halves. Use the player guide to install them together.

## Plant models

`Greenhouse-Baker` runs locally during packaging. It writes 165 Full and 89 Low binary glTF 2.0 models plus four shared RGBA maps. The client contains the plot selector, file reader and renderer. It does not compile the plant generator. You can also run `dotnet run --project Greenhouse-Baker/Baker.csproj -c Release -- Plants` from the repository root with a fresh output folder.

To inspect a pose in Blender, import a GLB from `Resources/Crops/Full` or `Resources/Crops/Low`. Each file contains an entire plot in metres, relative to the plot anchor. The GLB materials give a color preview. Unity supplies the shared textures and shaders at runtime. Material names and the original UV layout identify the surfaces.

To replace an individual pose, put its edited GLB under `Greenhouse-Baker/Overrides/Full` or `Greenhouse-Baker/Overrides/Low` with the same filename. Keep a single mesh with applied transforms, no parent, no animation, one triangle primitive per original material and unchanged material names. Export normals, tangents and UVs with tightly packed float streams and unsigned 16-bit or 32-bit indices. Leave compression and extensions off. For the standalone command, append `Greenhouse-Baker/Overrides` as the second argument. The package builder checks the supported subset with the client reader.

## Terms

Project credit · Norvinsk Greenhouse  
Forge profile · [Elespine233](https://sp-mod.com/user/121682/elespine233)

Read [LICENSE.md](LICENSE.md) and [NOTICES.md](NOTICES.md). MITNC-1.0 covers original code. Artwork and writing retain separate rights. The [original JRS MIT notice](Greenhouse/JRS-LICENSE.txt) remains in place.
