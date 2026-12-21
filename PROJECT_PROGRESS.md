# Progress

Last updated: 2026-12-21. **Version 1.0.0 is complete and released.** What's left is optional and in [TODO.md](TODO.md).

## Done

- Drill, mining rules, drop capture, unlimited storage, four mining heads, recipes, window, sprites.
- Multiplayer (server authoritative).
- Test mod and `tools/dev.ps1` (build, test, ui, mp, compat, gif).
- README with ASCII banner and recorded gameplay, the other documents, MIT license, GitHub release.

## Verified, and how

| Check | Result |
| --- | --- |
| `dev.ps1 test`: 88 checks in a headless server, with a save, restart and reload | Passed |
| `dev.ps1 ui`: crafting and the whole window in a real client, 23 checks | Passed |
| `dev.ps1 mp`: dedicated server and two clients, concurrent withdrawal | Passed |
| `dev.ps1 compat`: `test` and `ui` with 30 other mods loaded (Calamity among them) | Passed |

The `mp` run predates the change that spares signs, which touches only the server's mining rules.

## Art update (unreleased)

The drill is now a boiler tank on treads with smoke and steam drawn over the blocks (see [CHANGELOG.md](CHANGELOG.md)).
Only art and drawing changed: the footprint is still 3x2 tiles, so mining, saving and networking are untouched.
`dev.ps1 test` (88 checks) and `dev.ps1 ui` (23 checks) were re-run on the new build and passed. `mp` and `compat`
were not, since they exercise no drawing. The tank has treads but needs no ground, so over open caves they hang in the air.

**Stale GIF:** `assets/gameplay.gif` still shows the old floating drill. Two attempts to re-record it with
`dev.ps1 gif` loaded the world and then wrote no frames before the 600 s timeout (the script produced no log lines,
so the cause is unknown; the `ui` run on the same build passed). Re-record it with the game window left alone and
in front, then commit the new GIF.

## Not verified

- Play across two machines or a real network; Steam Host & Play.
- Controller input.
- Sand or gravel falling into long tunnels.
- Disabling the mod, loading the world and re-enabling it (cargo from *other* disabled mods is covered by tests).
- Balance by feel. Speeds and recipe costs are reasoned, not play tested.
- Head speeds in the README are calculated from the timings.

## Needs a person

- Publishing to the Steam Workshop, if wanted.

## How to resume

- Build and test: `powershell -File tools\dev.ps1 test`
- The test sandbox is `..\_testdata` (its own `-tmlsavedirectory`; never the real saves).
- To read game code: decompile `tModLoader.dll` with ILSpy. See [MODDING_KNOWLEDGE.md](MODDING_KNOWLEDGE.md).
- On the original machine: decompiled sources in `C:\Development\_reference`; .NET 8 SDK in
  `%LOCALAPPDATA%\Microsoft\dotnet`; MinGit and gh in `%LOCALAPPDATA%\Programs`; ffmpeg installed with winget.
