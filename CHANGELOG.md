# WINTERMUTE Co-op release history

## 0.5.0 · 29 December 2026

- A distinct hangar discovery counts once for the group. Another player can still trigger their own version of the poster, map and other eligible interactions while available. The game keeps voice and inspection flags local.
- Hold **F7** for team progress, including carried firewood, tinder, discoveries and supply totals. The team pools counts for supported mission checks. Each player still carries and consumes their own gear.
- Added shared checks for the hangar stove, cave fire objective, cargo requirements and Milton supply thresholds. Physical container contents and portable fire effects remain local.
- Ordinary first-person camera actions no longer use the global cinematic flag alone to hide teammates. Movies, story timelines, death and loading can still hide avatars.
- Team discovery credit is saved with group checkpoints. Earlier checkpoints lack this history. Update every player before connecting.

This is an experimental Episode 1 build. Later objectives, individual baggage animations and every note are not fully tested. Story choices and some journal entries can still differ. Complete different discoveries before leaving an area to avoid missing optional voice lines.

## 0.4.0 · 29 December 2026

- The 13bit animator now receives walking speed and direction from successive player samples. Nearby teammates remain visible during ordinary interactions and have standing and crouched collision capsules.
- Picking up supported loose gear removes the corresponding item for teammates. Personal inventory stays with its owner. Group checkpoints record taken items.
- Fixed stoves share ignition, remaining burn time, heat and flame effects. Portable campfires, cooking slots and simultaneous fuel additions are outside this preview.
- In the Episode 1 hangar, everyone must unlock sleep locally and choose the same hours. Each player must also use the ringing phone. Wait for the group countdown or press **F8** to withdraw before it begins.
- Selected Episode 1 story transitions wait for all players to reach the matching game state. The scripted bed interaction is separate from normal sleep. Later chapters remain unverified.
- Guests stop playing and exit when the host disconnects. Resume from a committed checkpoint.
- The launcher checks the latest GitHub release on startup. Accept the update to download and verify the installer, upgrade and play. Decline or launch offline to use your installed build.

Two local game processes passed a test that enters the scripted bed state with one player delayed, wakes both players to a ringing phone, answers at different times and checks that both play the airfield movie. The guest exited on host loss. The test bypasses the exploration prerequisites. It also verified shared tinder removal, active player colliders and three active stove lights on each client.

Update all players. The network version changed. Use a test campaign. Container contents, dropped items and missing or differently randomized spawns may still diverge. The complete hangar story and later missions remain experimental.

## 0.3.1 · 29 December 2026

- Click **Host IP** to replace the detected address with your LAN or VPN IPv4 address. This works for new games, Resume and Load Game.
- Room codes now accept Radmin VPN addresses. Guests paste the complete code as usual. Update everyone to 0.3.1.
- Invalid addresses show an error before the lobby opens. Enter the address without a port.

Two clients on one PC connected using its Radmin address and resumed the same hangar checkpoint. A connection between separate PCs remains untested.

## 0.3.0 · 29 December 2026

- Open **tld_Coop.exe** directly into WINTERMUTE. The co-op menu uses the game's main menu scene and font, with custom in-game controls for hosting, joining and the ready lobby.
- **Resume** selects the newest listed host checkpoint. **Load Game** lets the host choose an earlier checkpoint by date, location and campaign. Guests join using the new room code and load their own matching saves.
- Press **F6** on the host to request a group save. The game shows when the save completes. Loading validates local files, keeps a backup of the previous working save and checks personal inventory counts.
- Teammates now wear supported 13bit clothing layers. Changes to Will's starting outfit and head pitch are sent during play. A shirt and jeans cover missing or unsupported torso and leg layers.
- The installer keeps the existing client and campaigns. Update every PC before connecting. This release changes the network protocol.

**Preview limits** — Use disposable Episode 1 campaigns. The opening and hangar have been tested with two local clients. Later story events, world simulation, all clothing combinations and separate PCs have not been verified. Some gloves and held equipment may be missing. A legacy save may lack host information. Choose the original host and group size.

## 0.2.2 · 29 December 2026

Fixed the brightness comparison in the intro and synchronized supported doors, including the hangar door. Added door state to checkpoints.

## 0.2.1 · 29 December 2026

Added the Windows installer and a launcher using the local game icon.

## 0.2.0 · 29 December 2026

First Episode 1 co-op preview with the ready lobby, opening sequence and isolated player saves.
