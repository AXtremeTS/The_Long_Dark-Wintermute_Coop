# The Long Dark · WINTERMUTE Co-op

**Experimental Windows preview for the opening of Episode 1.** Start or resume a story with one or two friends on a trusted LAN or private VPN. This is a community extension built around [13bit Multiplayer](https://github.com/13bitdev/13bit-Multiplayer). It does not use SkyCoop.

[**Download Installer.exe for Windows**](https://github.com/AXtremeTS/The_Long_Dark-Wintermute_Coop/releases/latest/download/Installer.exe) · [Release notes](https://github.com/AXtremeTS/The_Long_Dark-Wintermute_Coop/releases/latest)

## Install on each PC

1. Make sure each player has their own copy of the game with WINTERMUTE installed. This preview checks for the tested Windows x64 WINTERMUTE **2.25** executable build. The Survival version on the test installation is 2.61.
2. Close the game. Run **Installer.exe** from the release. Select the main game directory containing `tld_dlc\wintermute` and click **Install co-op**. Use a writable local NTFS folder.
3. Allow time for the first launch. Setup downloads the pinned 13bit 1.2.0 Windows package containing MelonLoader 0.7.3 and a private Microsoft .NET 6.0.36 runtime. It checks file hashes. MelonLoader downloads its own generation dependencies on first launch. No developer SDK or manual DLL copying is needed for players.
4. Setup launches the game into the co-op menu. It uses WINTERMUTE's main menu scene and font with custom in-game controls. For future sessions, double-click **`tld_Coop.exe`** beside `tld.exe` in the main game folder. It uses the icon from your own game. You can launch it from a desktop shortcut without a command prompt.

**Update everyone to 0.5.0 before hosting.** Close the launcher and game, then run the new **Installer.exe** again in the same game folder on each PC. It updates the mod and launcher in place, retaining the existing client folder and test saves. The launcher checks GitHub on startup. Choose Yes to download and verify the new installer, install it and play. A failed check allows offline play.

The installer is unsigned. Compare its SHA-256 with the release checksum. The original game files, 13bit, MelonLoader and runtime are not included in this repository or redistributed in the installer. The downloads remain subject to their authors' terms. This project is independent of Hinterland and 13bit.

## Host and join

1. Choose **Host New Game**, enter a name, choose two or three players including yourself and check **Host IP**. Click the field to type or paste your LAN or VPN IPv4 address, then select **Host Game**. In the lobby select **Copy Room Code** and share it privately.
2. Each guest selects **Join Game**, enters a name, uses **Paste Code** and clicks **Join**.
3. Everyone clicks **Ready**, including the host. The host can select **Start Game** once the whole group is present and ready.
4. A black loading screen covers the transition. The host schedules a common playback time after every client has buffered the opening. Teammates stay hidden during the story camera sequence.

## Episode 1 story checkpoints

See the [mission map and test routes](EPISODE1.md). Selected transitions wait for each client to reach the same native story state. Follow the same story route on each PC. If progress differs, load a matching checkpoint. There is no forced chapter skip.

## Hangar

Explore together or split up. The team earns one credit per distinct eligible discovery. A teammate can still inspect the same poster, photo or map for personal dialogue while the game makes it available. A later story phase may remove an interaction. Hold **F7** to see team discoveries, carried wood and tinder, fire progress and Milton supply totals. Wood stays with the player carrying it. The hangar uses the game's exploration threshold and fire objective, without adding a new three-wood requirement.

On eligible item-count objectives, each person's inventory contributes to the total. Native crafting, trading and fuel use still require your own items. The mod also combines counts for plane cargo and the Milton fuel and pantry objectives. It does not copy physical contents across containers.

When ready, use the bed and choose the same duration if the game asks. The scripted bed interaction waits for all players automatically. Each player must also interact with the ringing phone. The group waits until everyone has chosen the same action. Press **F8** to withdraw a phone or normal rest vote before the countdown. Scripted story transitions wait for the group. If the host disconnects, guests exit and can rejoin a new room using the last committed group save.

Teammates have collision capsules in free movement. Ordinary interactions no longer hide nearby avatars. Taking loose items removes them for teammates without sharing your backpack. Fixed stoves replicate burn time, flames and heat. Randomized spawns can differ. Containers and player drops are separate.

## Save and continue

- The game takes a first group checkpoint after everyone regains control. For another checkpoint, press **F6** as host while all players have free movement. Wait for **Checkpoint saved** on each PC before quitting. If someone is in a scene change, the request waits up to 30 seconds.
- On the original host PC select **Resume** for the newest listed checkpoint, or **Load Game** to choose a checkpoint by local time, scene and campaign ID. Check **Host IP**, select **Host Game** and copy the new room code.
- Guests join using that code. Each PC needs its own matching checkpoint. Everyone selects **Ready**, then the host selects **Load Save**. The game loads each player's local character and waits for the group before revealing the scene.
- Only committed co-op checkpoints appear here. Loading an earlier one preserves the other checkpoints. Ordinary solo saves are separate. Older campaigns may appear as **Legacy save** on either PC because they lack role metadata. Use the original host and player count.
- If a save is missing on one PC, select an older checkpoint available on every PC. There is no cloud transfer or mid-session rejoin.

## Connection and troubleshooting

For **Radmin VPN**, join the same private VPN network as your friends. Enter the IPv4 address shown in your Radmin app in **Host IP** without a port. Guests paste the complete room code. The field changes the address shared with guests. It does not restrict which network adapters the host listens on.

The room code contains the host's IPv4 address, player count and a campaign ID plus the checkpoint ID when resuming. Use UDP 31854 on a trusted private network. No authentication, encryption, internet relay or public hosting support is provided. Do not port-forward this test build. Separate physical PCs have not been verified.

If a client leaves during loading, the group should exit and restart the room. A failed intro load times out after two minutes. For installation issues check `WintermuteCoopRuntime\client-0.2.0\MelonLoader\Latest.log` and `client.log` inside that client folder. Redact addresses, player names and personal paths before sharing logs.

## What works and what needs testing

- **Use disposable campaigns only.** Tests cover the opening through the hangar. The rest of Episode 1 is unverified and Episodes 2–5 are unsupported.
- Each player keeps a local character and inventory. The 13bit model now follows supported worn layers and head pitch. Missing torso and leg layers use a cosmetic shirt and jeans. Some gloves, held items and animations may be missing.
- The lobby skips the first-run day/night brightness comparison on isolated profiles. This keeps the comparison out of the intro. The clients keep running when you switch windows.
- Opening and closing ordinary doors is shared separately from unlocking. The host relays changes for active doors in the same scene. The opening hangar office doors use the game's own animations. Scene transitions, scripted barriers, containers and safes are outside this feature.
- Prybar unlocks are tracked separately from tool ownership. Tests cover a game lock fixture and competing unlock requests. Real doors throughout the campaign still need testing.
- The host starts supported NPC conversations and picks dialogue choices. The gathering radius is eight metres. Escape cancels a pending interaction. Only some unique mission props are synchronized. Missions, unmatched loot, containers, time, wildlife, portable fires and dropped items can diverge.
- Ordinary knockdowns after a checkpoint have a 250-second rescue window. Hold **R** for six seconds within three metres with two dressings and one painkiller. Hold **K** for three seconds to give up and trigger a group reload. Successful medical rescue and scripted deaths are still experimental.
- Voice, combat, later cinematic timing and clipping remain unverified.

### Isolation

Setup creates a dedicated client folder with a directory junction to the existing WINTERMUTE data. **Do not edit or delete files inside the linked tld_Data folder.** Co-op test saves are inside the installed client's Campaigns folder. Running the original game normally does not load this extension.

## Developer workflow

Clone into a directory named `WintermuteCoop` directly under the game folder. The separate source build workflow expects Windows PowerShell, the .NET 10 SDK, the .NET 6 runtime, .NET Framework 4.8 and the matching original 13bit and MelonLoader installation with its generation cache. Player setup above does not require these developer tools.

```powershell
.\tools\Prepare.ps1
.\tools\Build.ps1 -Build wintermute
.\tools\Test.ps1
.\tools\Installer.ps1
.\tools\Start-Lab.ps1 -Smoke -Count 3
.\tools\Start-Lab.ps1 -Smoke -Story -Count 2 -Menu
```

Use **Load Episode 1 Lab.cmd** to open two in-game menus. Host from the first window and join from the second. These profiles have their own save list, separate from the installed client. For a direct fresh start, use **Play Episode 1 Lab.cmd** for two local windows in the source checkout. Switch between them to click Ready in each window. The first window hosts. For three windows use `.\tools\Start-Lab.ps1 -Play -Count 3`. The separate Episode 5 compatibility check requires `.\tools\Prepare.ps1 -AllBuilds` followed by `.\tools\Start-Lab.ps1 -Smoke -Count 2 -Build episode5`.

The story smoke test uses disposable profiles, auto-readies test clients, delays a guest's buffering report, seeks past part of the opening titles and exercises changing outfits, opening and closing a hangar door, a host-only prybar, a knockdown and a group restore. Those test actions are disabled in the player launcher. No saved campaigns or generated bindings belong in Git.

For a two-client hangar test of ground pickups, stoves, the ready barrier, native sleep and host loss, also pass `-Objects` during a menu resume. Use `-Scripted` instead of `-Objects` to enter the real bed state in a disposable test campaign, delay the second participant, then test the phone sequence. This skips the exploration prerequisites. Use `-Team` for the team discovery and split inventory scenario. For a cold restart test, add `-Resume -Campaign <campaign-guid>` to the story smoke command with the same number of players. Use only a disposable campaign generated by the smoke test, which expects one host prybar.

### Publishing an update

Give every published update a new version in the mod, menu, installer and README. Add a matching entry to [CHANGELOG.md](CHANGELOG.md). Build and test before pushing. Run `tools/Installer.ps1` to generate Installer.exe, a versioned Windows ZIP and SHA256SUMS.txt. Publish those three files in a new GitHub release tagged at the pushed commit with that version's changelog. Keep earlier tags and assets intact.
