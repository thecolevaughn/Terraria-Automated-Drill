# Terraria modding notes

Portable notes from building this mod, meant to be copied into a personal knowledge base and reused on the next
one. Written against tModLoader 2026.10.3.1 (Terraria 1.4.4.9) in December 2026. Re-check APIs on newer versions.

## Setting up

- tModLoader mods are C# class libraries. Each needs `build.txt`, a `.csproj` that imports `tModLoader.targets`,
  and a `Localization/*.hjson`.
- `dotnet build` compiles **and** packs the `.tmod`. To build away from `ModSources`, import
  `$(tMLDir)\tMLMod.targets` when `..\tModLoader.targets` doesn't exist.
- Needs the .NET 8 SDK.
- Useful launch arguments (run `dotnet tModLoader.dll …` from the game folder):

| Argument | Does |
| --- | --- |
| `-tmlsavedirectory <dir>` | Separate saves, mods and config. Use it for all testing. |
| `-server -world <file> -autocreate 1 -worldname X -port N -noupnp` | Headless server, creating a small world if needed |
| `-skipselect "Player:World"` | Client goes straight into a world |
| `-join <ip> -port N -plr <name>` | Client joins a server |
| `-build <modsrc>` | Build a mod and exit |

- Mod logs go to `tModLoader-Logs` under the game folder. Redirected stdout is useful too.

## Reading the game

- Decompile `tModLoader.dll` with ILSpy (`ilspycmd -p -o out tModLoader.dll`). It answers questions faster than
  any wiki: what `GetPickaxeDamage` does, where a UI element is drawn, what `CanKillTile` refuses.
- ExampleMod is the reference for hooks. Check out the branch matching your build (`stable`), not the default.
- `ilspycmd` 8 targets .NET 6; set `DOTNET_ROLL_FORWARD=Major` to run it on 8.

## C# patterns that paid off

- **Private game methods:** bind once with `MethodInfo.CreateDelegate` and throw loudly if missing. It's fast, and
  breakage shows at load rather than as odd behaviour.
- **Capture by hook:** set a static list, run the vanilla action, clear it in `finally`. `GlobalItem.OnSpawn` sees
  every drop, so nothing needs to know drop tables. Read the items afterwards, since other mods may edit them.
- **Stable names over IDs:** save and send `ModItem.FullName`, not type numbers, which change between sessions.
  Resolve with `ModContent.TryFind` and fall back to a default.
- **Localize through `.hjson`.** tModLoader rewrites the file on build (it reorders and drops quotes), so don't fight
  it. A value containing `{0}` or a leading `%` may need quotes.
- **`[Autoload(Side = ModSide.Client)]`** on anything that draws or plays sound.

## TileEntity, and when not to use one

A `ModTileEntity` is data attached to a placed tile: right for chests, machines and displays that **stay put**.

- Place it from the tile's `HookPostPlaceMyPlayer`; in multiplayer the client sends a placement request and the
  server creates it.
- Save with `SaveData`/`LoadData`, sync with `NetSend`/`NetReceive` plus a `TileEntitySharing` message.
- Kill it from the tile's `KillMultiTile`.
- `TileEntity.ByPosition` is a cheap way to ask "does this tile have state?" before breaking it.

This mod does not use one: its machine moves. For anything mobile and persistent, a data object owned by a
`ModSystem` (saved with `SaveWorldData`) is simpler and doesn't fight the tile grid. (The TileEntity notes above are
background; only the `ByPosition` check is exercised by this project.)

## Multiplayer

- `Main.netMode`: single player, client, server. Decide who owns each piece of state; make everyone else ask.
- Route single player through the same validation as the server, so there is one set of rules.
- `Mod.GetPacket()`, a leading type byte, and `HandlePacket`. Reject packet types that don't belong on that side.
- Packets have a size limit (about 65 KB). Chunk big lists.
- Sync state on change and let clients advance timers locally.
- A client joining late needs to ask (`OnEnterWorld`); broadcasts don't replay.
- Changing tiles on a server needs `NetMessage.SendData(MessageID.TileManipulation …)` or `SendTileSquare`.
- Items: `ItemIO.Send/Receive` carries prefix and mod data.
- Things that duplicate items: acting before the server answers, holding cargo inside an item (items get copied),
  and any "give a replacement" feature that leaves the original usable.

## Custom storage

- Don't model "unlimited" as more slots. Use `{prototype item, long count}` and cap each withdrawal at `maxStack`.
- Equality: same type and prefix, `ItemLoader.CanStack`, then identical `ItemIO.Save` bytes.
- **Write tags uncompressed when comparing them** (`TagIO.ToStream(..., compress: false)`). Compressed output is gzip
  with a timestamp, so identical items compare as different a second apart. This shipped as visible duplicate slots
  until a screenshot caught it.
- Keep valuables in world data and give the item a key. Then copying the item is harmless.
- Missing mods: `ItemIO.Load` returns `UnloadedItem`, which keeps the original data and unwraps when the mod returns.
  It reports `CanStack == false`.

## UI

- `UIState` + `UserInterface`, updated in `UpdateUI`, drawn from a layer inserted before `Vanilla: Mouse Text`.
- Set `Main.LocalPlayer.mouseInterface = true` over your panel so clicks don't swing tools.
- Draw only visible rows for big lists. `ItemSlot.Draw` renders real item slots.
- To open on a world click, handle it in `ModPlayer.PreUpdate` and clear `Main.mouseRightRelease` so vanilla skips it.

## Mod compatibility

- Ask the game rather than listing content: `GetPickaxeDamage` and `WorldGen.CanKillTile` pick up modded rules.
- Offer a `Mod.Call` for the cases you can't detect, and an abstract class for extension.
- Test with a real mod list in an isolated folder. A headless server with the mods copied in finds most load and
  logic clashes in about a minute.
- Some mods start helper server processes (subworlds) that stay alive after the parent exits. Clean them up in scripts.

## Testing without hands

- **Server tests:** a second mod that acts in `PostWorldLoad` when an environment variable is set, calls your
  system's update directly in a loop, writes results to a file and calls `Environment.Exit`. Seconds per run.
- **Client tests:** drive a virtual mouse from `PostUpdateInput` (set `Main.mouseX/Y`, the private
  `PlayerInput._originalMouseX/Y`, `Main.mouseLeft`, and `Main.hasFocus`). Find your UI elements by reflection and
  click their centres.
- Every `yield` in such a script costs at least a tick beyond its count. Size timings accordingly.
- A client may hang on `Environment.Exit`; killing the process is fine for a test run.
- Some mod sets re-read the hardware mouse mid-tick. Then `Mouse.SetPosition` is needed as well (opt in, since it
  takes the real pointer).
- Screenshots come from `GraphicsDevice.GetBackBufferData` in `Main.OnPostDraw`. **Look at them.** Both the
  duplicate-slot bug and a window covering the thing it controlled were only visible that way.

## Recording a gameplay GIF

- Capture a crop of the back buffer every N ticks; enlarge with nearest neighbour for a close up.
- Hold the camera still with `ModSystem.ModifyScreenPosition` and cut between shots. A scrolling background changes
  every pixel and triples the file size.
- Encode with ffmpeg `palettegen`/`paletteuse`, `dither=none`, `diff_mode=rectangle`. About 10 frames a second.
  Dithering and denoising both made pixel art *larger*.

## Workflow

1. Read the game code for the hooks you'll lean on.
2. Write the rules and state so they run headless, and test them that way first.
3. Then the client: interaction, drawing, screenshots.
4. Then two clients on a dedicated server.
5. Then your real mod list.

## Reusable pieces in this repo

| Piece | File | Use for |
| --- | --- | --- |
| Slotless item storage | `AutomatedDrill/Common/Storage/DrillStorage.cs` | Any bulk container |
| Drop capture | `AutomatedDrill/Common/Mining/DropCapture.cs` | Any automated harvesting |
| Break-permission rules | `AutomatedDrill/Common/Mining/MiningRules.cs` | Anything that mines on a player's behalf |
| Virtualized item grid | `AutomatedDrill/Common/UI/CargoGrid.cs` | Large item lists |
| Headless and client test harness | `tests/`, `tools/dev.ps1` | The next mod |
| Sprite and banner generators | `tools/make_sprites.ps1`, `tools/make_banner.ps1` | Art without an art program |

## Claude skills

Looked for in December 2026. No skill dedicated to tModLoader turned up in a web search, and none of the skills
installed in the session applied. The nearest public thing was a general "mod any game" plugin
(`rehan-remade/universal-modder`, MIT, actively updated) that covers tModLoader among others. It was **not
installed**: it also brings a paid external asset service (an MCP server needing an API key) and a skill that
contributes notes back to a public repository, and adding third-party agent instructions to a personal machine
deserves a person's say-so. Worth a read if you do more modding.

## Lessons

- A floating machine is easier as data than as a tile, projectile or NPC.
- "Unlimited storage" is a data model decision, not a UI one.
- Anything that hands out a replacement item is a duplication bug waiting; ask what the old copy can still do.
- The game protects the support under chests and trees but not under signs. Check what you assume it protects.
- Test against the real mod list before believing "compatible".
