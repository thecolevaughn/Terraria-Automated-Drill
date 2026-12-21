# Progress

Last updated: 2026-12-21, early morning.

## Done
- Drill entity, mining rules, drop capture, unlimited storage, four mining heads, recipes.
- Multiplayer protocol (server authoritative), cargo window, renderer, original sprites.
- Headless server tests, including save, restart and reload: all passing (`tools\dev.ps1 test`).

## Next
1. Real client test (window, clicks, drawing) with an automated driver in the test mod.
2. Real multiplayer test: dedicated server plus clients.
3. Capture a gameplay GIF.
4. README with ASCII banner, the other docs, licence.
5. Copy the built mod into the user's Mods folder (leave it disabled), make the repo public.

## How to resume
- Build and test: `powershell -File tools\dev.ps1 test`
- The test sandbox is `..\_testdata` (isolated `-tmlsavedirectory`; never the real saves).
- Decompiled tModLoader and ExampleMod for reference: `C:\Development\_reference`.
- Tools installed without admin: .NET 8 SDK (`%LOCALAPPDATA%\Microsoft\dotnet`), MinGit and gh (`%LOCALAPPDATA%\Programs`).
