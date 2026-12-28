# Norvinsk Greenhouse

Build a greenhouse behind the Gym, grow nine crops, cook seven meals and bring your harvest to three traders. This repository contains the source for the Windows single-player release. The [English player guide](Greenhouse-Release/README-en.md) and [中文安装指南](Greenhouse-Release/README.md) cover backups, compatibility, setup, configuration, network use and removal.

## Building version 0.10.5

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
