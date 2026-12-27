# Norvinsk Greenhouse

Build a greenhouse behind the Gym, grow nine crops, cook six meals and bring your harvest to three traders. This repository contains the source for the Windows single-player release. The [English player guide](Greenhouse-Release/README-en.md) and [中文安装指南](Greenhouse-Release/README.md) cover backups, compatibility, setup, configuration, network use and removal.

## Building version 0.10.3

1. Use a separate Windows SPT 5.0.0 installation paired with EFT 1.3.5.1-48982. Run SPT once so that `BepInEx\interop` exists. Close the game and server. The installer, game, interop assemblies, BepInEx and SPT server libraries are supplied locally and are excluded here.
2. Install the .NET 10 SDK and use Python 3.11 or newer. No Python packages or third-party mods are required. The release was built with .NET SDK 10.0.303. The SDK must include the ASP.NET Core targeting pack. Keep the supplied asset files intact.
3. In PowerShell at this repository's root, set the SPT folder to your own installation and build.

```powershell
$env:GREENHOUSE_SPT_ROOT = 'D:\SPT'
python -B .\Greenhouse-Release\package.py build
```

To select a particular SDK, append its full `dotnet.exe` path in quotes. The final line points to a fresh `dist` folder containing the ZIP and its SHA-256 file. The build reads references from the selected installation. It writes its output only to the source tree and never installs the package. For verification, compare both DLLs and the 80 runtime hashes inside the ZIP. Differences in SDK, local references or the zlib version may affect binary or archive hashes.

- `Greenhouse` contains the IL2CPP client and the four embedded art data files. `.ghp` and `.ghl` contain graphics data read by the client.
- `Greenhouse-Server` contains item registration, translations, barters, production, stock and progression.
- `Greenhouse-Release` contains packaging, settings, guides, optional offline PowerShell utilities and 75 external surface maps. The JSON file `forge.json` records the release identity. Keep the GUID stable across updates. The paired DLLs must use the same version.
- The ZIP contains both halves. Use the player guide to install them together.

## Terms

Project credit · Norvinsk Greenhouse  
Forge profile · [Elespine233](https://sp-mod.com/user/121682/elespine233)

Read [LICENSE.md](LICENSE.md) and [NOTICES.md](NOTICES.md). MITNC-1.0 covers original code. Artwork and writing retain separate rights. The [original JRS MIT notice](Greenhouse/JRS-LICENSE.txt) remains in place.
