# Quartermaster

**Version 0.3.3 — English release candidate for local SPT 5.0.1.**

Quartermaster is a custom fictional trader for a local single-player game.
He sells eligible in-game catalogue items, including compatible mod-added
items, at **one in-game ruble each**. Global prices are not changed.

## A New Contact
Prapor's introductory quest unlocks Quartermaster:
- Find the lost shipping documents on Customs and extract.
- Find the sealed inventory list and depot access card on Factory (day/night).
- Hand over all three quest items, 1,000,000 in-game rubles and 10,000 in-game USD.
- Complete the quest to permanently unlock the trader.

Optional F12 test access allows trying the trader without completing the quest.
Turn it off to restore normal quest progression. A legitimately completed quest
remains unlocked. Other traders, maps, quest progress and money are untouched
by the test switch. Enable/disable from the main menu, not during a raid.

## Installation
1. Close SPT and its server.
2. Extract both the SPT_Runtime and BepInEx folders from the release ZIP into
   your SPT game root. Replace any earlier Quartermaster version, do not duplicate it.
3. Restart the server and game. Complete the Prapor quest or open F12,
   expand HeLveTiCxHeRoS-Quartermaster, and enable **Test access**.
4. Reopen the trading screen if needed; disable Test access to lock again.

For a full quest replay, use a fresh separate profile.
Uninstalling a custom trader may leave quest records in profiles; back up
your profile before updating or removing the mod. No automatic profile resets.

## Compatibility and testing
Built against SPTushonka 5.0.1 / IL2CPP. Server startup, generated loot, and
reversible unlock logic were tested on 5.0.1. Prior 0.3.1 client logs confirm
successful test-access requests. The English 0.3.3 build still needs a complete
in-game quest and client UI regression. Other 5.0.x patch versions are not verified.
Local single-player only; not for live EFT or multiplayer.

## Build
Use the .NET 10 SDK and your own SPT installation.
    dotnet build server/Quartermaster.csproj -c Release -p:SptRoot="C:/SPT"
    dotnet build client/Quartermaster.Client.csproj -c Release -p:SptRoot="C:/SPT"

Copy the server DLL and assets into SPT_Runtime/user/mods/Quartermaster,
and the client DLL into BepInEx/plugins/Quartermaster, only while the
game/server are stopped. No SDK or proprietary game binaries are distributed.

## Credits
HeLveTiCxHeRoS, with AI assistance. Original generated portrait. Native
game assets are referenced by their existing IDs, not redistributed.
MIT licensed. See LICENSE and NOTICE.md for attribution and terms.

## Download
[Download the installable release ZIP](release/Quartermaster-0.3.3-Forge.zip) (release candidate). Verify the optional [SHA-256 checksum](release/SHA256SUMS.txt).


## Forge submission notes
- Shared client/server GUID: com.helveticxheros.quartermaster.
- SPT compatibility: **5.0.1 only**.
- The optional F12 client sends the active in-game PMC identifier and optional
  test-access boolean to the configured SPT server's /quartermaster/test-access
  route for status and explicit toggles. No external services, telemetry or
  personal information are collected. The client is optional; removing its
  DLL disables this interface (turn test access off before removing it).
- The trader, quest and item IDs are unchanged; existing legitimate quest
  completion and progress are preserved.
- VirusTotal of the exact ZIP and fresh-install in-game tests are required.


