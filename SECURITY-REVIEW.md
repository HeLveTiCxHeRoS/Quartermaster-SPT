# Quartermaster Easy Mode 0.3.4 — source transparency review

## What changed

- Formatted all C# source with explicit braces, conventional indenting, one
  statement per line and readable nested initialization/argument layout.
- Unminified both MSBuild project files and the compact spawn JSON.
- Added source comments for stable game catalogue IDs, Harmony's indexed
  arguments, temporary access policy and local client communication.
- Pinned the Microsoft .NET SDK, used deterministic ordinary C# compilation,
  disabled machine-specific Git provenance in emitted debug metadata, and added
  a straightforward offline build and packaging script. Debugging is neither
  disabled nor obstructed; no obfuscator, IL rewriter, packer, encrypted source,
  anti-debugging tool or bundled third-party executable is used.
- Version 0.3.4 in both project files, native server metadata and client plugin
  metadata. Existing game IDs and behavior are unchanged.

## Security scope

The server reads its own local JSON/image assets inside the SPT mod directory
and modifies SPT's in-memory game tables. Explicit temporary-access toggles
save only the active local SPT profile using the game's native profile save API.
The only client communication is through the configured SPT server's
`/quartermaster/test-access` route, sending an in-game profile identifier and
an optional explicit boolean; there is no separate external endpoint,
telemetry, update checker, credential collection or download. The GitHub URL is
descriptive mod metadata, not a network request. File reads also include an
isolated development-server self-test marker; no runtime writes outside SPT
were found. SHA-256 in the server source generates ordinary unique catalogue
offer IDs, not encrypted code.

The 8-entry install ZIP includes exactly the two project-built DLLs, four
plain JSON data files, the original trader portrait, and MIT LICENSE. SDK/game
assemblies, profile data, credentials, machine paths and development tools
are not included. The repository contains the complete mod source and build
script. See BUILD-REFERENCES.sha256 for the exact referenced SPT assembly
hashes used in the validation build (paths relative to the SPT root).

## Verification

- Both server and client Release builds: zero errors and warnings.
- Official .NET C# whitespace and explicit-brace checks: passed.
- Recompiled independently from a clean copy containing only source/build
  inputs at a different filesystem path. Both generated install ZIPs matched
  byte-for-byte.
- Verified the previously published 0.3.3 Forge ZIP against its SHA-256.
  Compared method IL instructions/operands, locals and exception handlers of
  its original DLLs against the 0.3.4 DLLs: 250 server methods and 48 client
  methods identical (allowing only the requested 0.3.3→0.3.4 literal).
- All four JSON documents are semantically equal to the published 0.3.3
  documents; portrait and licence bytes retained.
- Verified each of the eight final ZIP entries exactly against its build input.
- Scanned candidate DLL strings for absolute local filesystem paths: none.
- Started the exact candidate ZIP's server files in the isolated SPT 5.0.1
  test runtime on localhost. All eight checks passed: recognized 0.3.4,
  5,002 one-ruble offers with zero exceptions, German/English repeated locale
  reads, reversible F12 access policy, two generated Customs raids, two
  day and two night Factory raids at their defined positions, server listening.
  The isolated test runtime was then stopped and all six pre-test mod file
  hashes were restored. The normal SPT install was not changed.

Still outstanding: full manual in-game quest and client UI walkthrough; exact
archive VirusTotal review; moderator re-review and approval. No claim of Forge
approval is made. Only SPT 5.0.1 compatibility is claimed.

Final package: Quartermaster-0.3.4-Forge.zip
Size: 2,707,564 bytes
SHA-256: 83353177B2565C0C2FE45F398F31DAD20D0A5590A9DD797C7AC9F529BBF643C1
