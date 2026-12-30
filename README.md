# Quartermaster

**Version 0.3.4 — English release candidate for local SPT 5.0.1.**

Quartermaster is a custom fictional trader for a local single-player game.
He sells eligible in-game catalogue items, including compatible mod-added
items, at **one in-game ruble each**. Global prices are not changed.

## A New Contact
Prapor's introductory quest unlocks Quartermaster from level 1:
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
successful test-access requests. A complete in-game quest and client UI regression
remains to be performed. Other 5.0.x patch versions are not verified.
Local single-player only; not for live EFT or multiplayer.

## Build from complete source

1. Install the official Microsoft .NET SDK **10.0.405** and own a working local
   SPT 5.0.1 installation, including its generated IL2CPP interop assemblies.
2. From the repository root, run the following in PowerShell:

   ```powershell
   .\build.ps1 -SptRoot 'C:\SPT'
   ```

   If the SDK is not on PATH, pass `-DotNet 'C:\path\to\dotnet.exe'`.
3. The script compiles both ordinary C# projects in Release configuration
   against local SPT references, then writes the 8-entry install ZIP and its
   SHA-256 checksum to `release/`. No obfuscation, source minification,
   IL rewriting, embedding of proprietary assets, third-party download, or
   executable post-processing is used. Path mapping, deterministic compiler
   settings and fixed ZIP entry ordering/timestamps support repeatable builds.
   Use identical SPT reference files and SDK/runtime versions when checking
   the published checksums.

The server project is `server/Quartermaster.csproj`. The optional F12 client
project is `client/Quartermaster.Client.csproj`. All mod behavior is visible
in the corresponding C# files; the `assets/` JSON files are plain text data.
The SHA-256 use in the game code creates stable in-game catalogue IDs only,
not encrypted or obscured code. Harmony's indexed argument names have their
normal patching meaning and are explained in the source.

The source tree contains no SPT or proprietary game assemblies.
See [SECURITY-REVIEW.md](SECURITY-REVIEW.md) for the exact release checks and
[BUILD-REFERENCES.sha256](BUILD-REFERENCES.sha256) for the input assembly fingerprints.

## Credits
HeLveTiCxHeRoS, with AI assistance. Original generated portrait. Native
game assets are referenced by their existing IDs, not redistributed.
MIT licensed. See LICENSE and NOTICE.md for attribution and terms.

## Download
[Download the installable release ZIP](release/Quartermaster-0.3.4-Forge.zip) (release candidate). Verify the optional [SHA-256 checksum](release/SHA256SUMS.txt).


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
