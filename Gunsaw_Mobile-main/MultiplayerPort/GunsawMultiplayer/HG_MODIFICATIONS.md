# Modifications by HGSoft (GPLv3 section 5 notice)

This folder is a modified version of **Gunsaw Multiplayer Mod** by Pan4ur and contributors
(https://github.com/Pan4ur/Gunsaw-Multiplayer-Mod), licensed under the GNU General Public License v3.0
(see `LICENSE` in this folder). The original copyright notices, `LICENSE` and `README.md` are kept unchanged.

- Based on upstream commit `c4a24bc7b2b27fc81c233d05e3a74c203cf4a824` (see `UPSTREAM_COMMIT.txt`).
- Modified by DoubDu (HGSoft) for Gunsaw Mobile, 2026-11 to 2026-12.
- This folder is the complete corresponding source of the multiplayer plugin shipped in
  Gunsaw Mobile v3.1.4 (comments and logging are left exactly as built).

## What was changed

- Android build: compiled with `HG_MOBILE`; Harmony patches are woven into the game assemblies at build
  time (see `../Weaver`) instead of being applied by BepInEx at run time.
- Input: keyboard/mouse reads go through `HGInput` so the touch controls can drive them.
- Touch UI: `Mobile/HGMobileMultiplayerControls.cs` (CHAT / PLAYERS / MARK / LAMP / SPRAY / CARRY /
  WHINE / EMOTE buttons, soft keyboard chat) and `Mobile/HGEngineHooks.cs` (engine call-site hooks).
- HG Plaza: the chat and player list also work in the HG Plaza (Casualties: Unknown shared plaza).
- Graffiti: photo picker and touch placement; file watcher made optional on Android.
- Korean UI text; PC-only features left out on mobile (Discord RPC, update check, cursor patches,
  headless-server-only patches).

## Files added

- `Mobile/HGEngineHooks.cs`
- `Mobile/HGMobileMultiplayerControls.cs`
- `UPSTREAM_COMMIT.txt`, `HG_MODIFICATIONS.md`

## Files changed from upstream

CustomProps/Core/AdvancedLogicEditorPicker.cs, CustomProps/Core/CustomPropDetails.cs,
CustomProps/Core/CustomPropEditorController.cs, CustomProps/Core/StationRuntime.cs,
CustomProps/Patches/CustomPropPatches.cs, CustomProps/Props/Arsenal.cs,
CustomProps/Props/Logic/AdvancedLogicInputControls.cs, CustomProps/Props/Logic/AdvancedLogicRuntime.cs,
CustomProps/Props/Logic/LogicTickService.cs, CustomProps/Props/PaperNoteRuntime.cs,
Debug/MultiplayerReplicationDebugMode.cs, Features/BlackoutRule.cs, Features/DiscordRPC.cs,
Features/Emotes/EmoteMenu.cs, Features/Emotes/PlayerEmotes.cs, Features/GraffitiSystem.cs,
Features/GunGameRule.cs, Features/PlayerCarryPair.cs, Features/PlayerCarrySystem.cs,
Features/PropHuntDisguise.cs, Features/PropHuntSystem.cs, GunsawMultiplayer.csproj,
GunsawMultiplayerPlugin.cs, Patches/Gameplay/MultiplayerGameplayPatches.cs,
Patches/Gameplay/ObserverPatches.cs, Patches/GraffitiSystemPatches.cs, Patches/GunGameRulePatches.cs,
Patches/Headless/HeadlessCanvasPatches.cs, Patches/Headless/HeadlessPresentationPatches.cs,
Patches/Input/EmoteInputPatches.cs, Patches/Interactions/MultiplayerInteractionPatches.cs,
Patches/Menu/UnlockContentPatch.cs, Patches/MultiplayerHudPatches.cs, Patches/TeamSystemPatches.cs,
Replication/Avatar/LocalPlayerReplication.cs, Replication/Avatar/NetworkAvatarManager.cs,
Replication/Editor/LevelEditorReplication.cs, Replication/Npc/NpcReplication.cs,
Replication/World/DroppedWeaponReplication.ControlledPickup.cs,
Replication/World/WorldEnvironmentReplication.cs, UI/HUD/MultiplayerHud.HeadlessVote.cs,
UI/HUD/MultiplayerHud.cs, UI/HUD/MultiplayerHudUi.cs, UI/Screens/EditorPermissionsUi.cs,
UI/Screens/MultiplayerLobbyUi.cs, UI/Screens/PaperNoteMenu.cs, UI/Screens/SawTunerUi.cs

Changes in these files are `#if HG_MOBILE` blocks, the `HGInput` input redirection, or the mobile adaptations
above, plus one parenthesis fix in `AdvancedLogicRuntime.cs` so it compiles with the Android toolchain.
