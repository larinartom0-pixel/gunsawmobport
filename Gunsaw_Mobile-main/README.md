# Gunsaw Mobile

![Platform](https://img.shields.io/badge/Platform-Android-green)
![Engine](https://img.shields.io/badge/Engine-Unity-blue)
![Port](https://img.shields.io/badge/Port-Unofficial-orange)
![License](https://img.shields.io/badge/License-HCRL%20v1.0-blue)

## About

Gunsaw Mobile is an unofficial mobile port of Gunsaw, originally developed by Orsoniks.

This project is independently developed by DoubDu (HGSoft) and aims to bring the original Gunsaw experience to mobile devices through mobile-specific controls, compatibility improvements, graphical enhancements, and performance optimizations.

## About This Repository

This repository publishes the **port-specific source code** of Gunsaw Mobile, so the mobile
changes can be read, reused and audited, together with the full source of the modified
multiplayer plugin that ships in the APK.

What is here:

| Path | What it is |
|---|---|
| `Assets/GunsawMobile/` | Mobile port code: touch controls, HGHaptics V2, localization, mod loader, HG Plaza, editor/build tools |
| `Assets/Plugins/Android/HGAndroidHelper.java` | Android helper (photo / file picker, refresh rate) |
| `Assets/Editor/HGGunsawMobileProjectSigning.cs` | Build signing helper |
| `MultiplayerPort/GunsawMultiplayer/` | Modified Gunsaw Multiplayer Mod (Pan4ur), complete corresponding source |
| `MultiplayerPort/Shims/`, `MultiplayerPort/Weaver/` | BepInEx/Harmony shims and the build-time patch weaver used on Android |

What is **not** here: the original Gunsaw game code (decompiled scripts), its sprites, sounds,
scenes and other assets, the Unity project settings, third-party binaries (BepInEx, HarmonyX,
Mono.Cecil, MonoMod, LiteNetLib) and the community translation packs bundled in the APK.

In the HGSoft-owned code (`Assets/`, `MultiplayerPort/Shims`, `MultiplayerPort/Weaver`) comments
and `Debug.Log` calls were removed for publication. `MultiplayerPort/GunsawMultiplayer/` is published
exactly as built, as the GPL requires.

## Building

**This repository cannot be built on its own.** The port code depends on the original game's
code and assets, which are not included and are not licensed for redistribution. It is published
for reference and reuse, not as a buildable project. Use the APKs on the Releases page to play.

## Licenses by Component

| Component | License |
|---|---|
| HGSoft port code (paths listed in [LICENSE](LICENSE)) | HGSoft Code Reuse License (HCRL) v1.0 |
| `MultiplayerPort/GunsawMultiplayer/` (incl. HGSoft changes) and `Assets/Resources/GunsawMPKR.json` | GNU GPL v3.0, see [its LICENSE](MultiplayerPort/GunsawMultiplayer/LICENSE) and [HG_MODIFICATIONS.md](MultiplayerPort/GunsawMultiplayer/HG_MODIFICATIONS.md) |
| `Assets/GunsawMobile/Resources/GunsawKR.json` | Korean translations: HCRL v1.0; English source text: original rights holders |
| Original Gunsaw game, code and assets | Not included; all rights remain with Orsoniks / the rights holders |

## Download

Download the latest version from the [Releases](../../releases) page.

## Copyright and Ownership

All rights to the original Gunsaw game, including its original source code, characters, artwork, sprites, textures, music, sound effects, animations, and other original game assets, remain with their respective rights holders.

HGSoft does not claim ownership of the original game or its underlying intellectual property.

## License and Code Reuse

All original port-specific code independently developed and owned by DoubDu (HGSoft) is licensed under the **HGSoft Code Reuse License (HCRL) v1.0**.

You are free to:

- Use and reuse the port-specific code.
- Copy, modify, and improve the code.
- Reverse engineer or decompile HGSoft-owned code.
- Integrate the code into other projects.
- Use the code for personal, non-commercial, or commercial purposes.
- Redistribute the original or modified HGSoft-owned code.

These permissions apply to both publicly available and non-public HGSoft-owned code.

The only requirement is proper attribution to the original port developer and project.

### Required Attribution

When using any HGSoft-owned code from this project, please include the following attribution in an accessible location, such as your README, credits, or source code comments:

- **Original developer:** DoubDu (HGSoft)
- **Original project:** Gunsaw Mobile

You are not required to disclose the source code of your own project.

### Exclusions

The HCRL does not grant any rights to the original Gunsaw source code, original game assets, or third-party intellectual property.

Permission to reuse HGSoft-owned code does not constitute permission to redistribute the original game or its assets.

For further information, see the [LICENSE](LICENSE) file.

## Disclaimer

Gunsaw Mobile is an unofficial fan-made mobile port and is not an official release of Gunsaw.

The software is provided "AS IS", without warranties of any kind, either express or implied.

## Credits

- **Orsoniks** — Original game developer
- **DoubDu (HGSoft)** — Mobile port developer
- **Community members** — Feedback, testing, and bug reports

---

Copyright © 2026 DoubDu (HGSoft).

All rights to the original Gunsaw game remain with their respective rights holders.

Original HGSoft-owned port code is licensed under HCRL v1.0.
