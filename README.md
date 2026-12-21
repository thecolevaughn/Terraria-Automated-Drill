<p align="center">
  <img src="assets/banner.svg" width="718" alt="Terraria Automated Drill: the words auto drill in colored ASCII above a drill tank cutting into ore-flecked rock">
</p>

<p align="center">
  <img alt="tModLoader 2026.10" src="https://img.shields.io/badge/tModLoader-2026.10-1f6f9e?style=flat-square&labelColor=0f1822">
  <img alt="Terraria 1.4.4" src="https://img.shields.io/badge/Terraria-1.4.4-1d7a5a?style=flat-square&labelColor=0f1822">
  <img alt="Multiplayer supported" src="https://img.shields.io/badge/multiplayer-supported-5b4fd1?style=flat-square&labelColor=0f1822">
  <img alt="MIT license" src="https://img.shields.io/badge/license-MIT-b3701a?style=flat-square&labelColor=0f1822">
</p>

A tModLoader mod that adds a little steam-powered drill tank. Craft it, place it, press Start, and it tunnels sideways,
keeping everything it digs in a hold that never fills up.

<p align="center">
  <img src="assets/gameplay.gif" width="800" alt="Gameplay: the drill is placed and started, tunnels through ore, lava and water, has its mining head swapped twice, and its cargo is taken out">
</p>

<p align="center"><sub>Real gameplay, recorded in tModLoader by a script that moves the mouse and walks the character
(<code>tools\dev.ps1 gif</code>). The scene is built for the demo; the drill is the mod as shipped.</sub></p>

## What you get

- **A drill that works on its own.** It needs no ground, mines the column in front, glides forward and repeats, even while you are elsewhere in the world. Coal smoke rises from its stack as it works.
- **A hold with no size limit.** Identical items stack without a cap. Items with different prefixes or mod data stay separate.
- **Four mining heads.** Swap them from the drill's window. Your cargo stays put.
- **No duplicating, no losing.** Cargo is saved with the world. The drill item is only a key to it, so pick it up, move it and place it again.
- **Modded blocks work without a list.** It asks the game what a pickaxe of its strength could break.
- **It leaves your valuables alone.** Chests, dressers, signs, item frames, mannequins and modded machines are never broken.
- **Liquids are no obstacle.** It passes through water, lava and honey without deleting them.
- **Multiplayer.** The server decides what happens, so two players can't take the same item.

<p align="center">
  <img src="assets/cargo-window.png" width="420" alt="The drill's window: status, fitted mining head, Start, Turn around, Sort, Take all and Pick up buttons, and a grid of cargo slots">
</p>

## Install

**From a release (simplest)**

1. Download `AutomatedDrill.tmod` from the [latest release](https://github.com/thecolevaughn/Terraria-Automated-Drill/releases/latest).
2. Put it in `Documents\My Games\Terraria\tModLoader\Mods`.
3. Start tModLoader, open **Workshop → Manage Mods**, enable **Automated Mining Drill**, and reload.

**From source**

1. Copy the `AutomatedDrill` folder into `Documents\My Games\Terraria\tModLoader\ModSources`.
2. In tModLoader, open **Workshop → Develop Mods** and press **Build + Reload** (it asks for the .NET 8 SDK if you don't have it).

It is not on the Steam Workshop. In multiplayer, the server and every player need it enabled.

## Crafting

Everything is vanilla materials at an Iron or Lead Anvil. A new drill comes with the Standard head fitted.

| Item | Ingredients |
| --- | --- |
| Automated Mining Drill | 20 Iron or Lead Bar, 8 Gold or Platinum Bar, 50 Stone Block |
| Standard Mining Head | 8 Iron or Lead Bar, 4 Gold or Platinum Bar |
| Wide Mining Head | 10 Iron or Lead Bar, 12 Demonite or Crimtane Bar |
| Precision Mining Head | 8 Gold or Platinum Bar, 5 Glass |
| Advanced Mining Head | 15 Hellstone Bar, 5 Gold or Platinum Bar |

## Mining heads

| Head | Tunnel height | Pickaxe strength | Speed in plain stone* |
| --- | --- | --- | --- |
| Standard | 3 tiles | 59% (Platinum) | about 47 tiles a minute |
| Wide | 5 tiles | 59% (Platinum) | about 30 tiles a minute |
| Precision | 2 tiles | 59% (Platinum) | about 90 tiles a minute |
| Advanced | 3 tiles | 100% (Molten) | about 130 tiles a minute |

<sub>* Worked out from the head's timings, not timed in game.</sub>

The 59% heads can't cut Ebonstone, Crimstone or Hellstone. The Advanced head can, and also mines Cobalt and Palladium.
Nothing here mines Mythril tier or above yet.

## Using it

1. Hold the drill and click an open spot nearby. It needs a clear space 3 wide and 2 tall, and it faces the way you face.
2. Right-click the drill to open its window.
3. Press **Start**. It stops by itself if it meets something it can't pass, and the window says why.

| In the window | Does |
| --- | --- |
| Start / Stop | Switches the drill on or off |
| Turn around | Reverses its direction |
| Sort | Cycles between by kind, by name and by count |
| Take all | Moves as many stacks as your inventory has room for |
| Pick up | Puts the drill back in your inventory, cargo and all |
| Head slot | Click it while holding another head to swap |
| Cargo: left click | Takes a stack onto the cursor |
| Cargo: right click | Takes one item |
| Cargo: Shift + click | Sends a stack straight to your inventory |

Drag the window by any empty part of it.

**Chat commands.** `/drill list` shows every drill in the world. `/drill recover` gives back a drill item you lost, with its cargo.

### What it will and won't break

- **Never:** chests, dressers, signs, gravestones, anything that stores items or settings, trees, altars and other axe or hammer blocks, Plantera's bulb, Queen Bee larva.
- **Stops at:** a block too strong for the head, an unbreakable block, a block holding up a chest or sign, another drill, the edge of the world.
- **Floats past:** chests, signs and other things that aren't solid and mustn't be broken.
- **Does mine:** ordinary furniture, platforms, torches and pots in its path, and keeps what they drop. Walls are left alone.

## Multiplayer

- The server does all the mining and owns the cargo. Clients only send requests.
- Drills keep working for players who join later.
- There is no ownership: like a chest, anyone who can reach a drill can operate it, empty it or pick it up.
- `/drill recover` only returns drills you were the last to hold.
- Cargo belongs to the world it was mined in. A drill with cargo refuses to be placed in another world.

## Compatibility

Built and tested on tModLoader 2026.10.3.1 (Terraria 1.4.4.9). Also tested loaded alongside 30 other mods, Calamity among them.
Details and the cross-mod call are in [COMPATIBILITY.md](COMPATIBILITY.md).

## Where this stands

Version 1.0.0.

**Tested by script:** 88 server checks including a restart and reload, crafting at an anvil and a full walkthrough of
the window in a real game client, and two game clients on a dedicated server taking items at the same time.
All of it ran on one PC.

**Not tested:** play over a real network with lag, Steam's Host & Play, gamepad controls, sand or gravel falling into
long tunnels (it can refill the tunnel behind the drill), and very long play sessions.

## Development

Needs tModLoader from Steam and the .NET 8 SDK.

```powershell
powershell -File tools\dev.ps1 test     # headless server tests
powershell -File tools\dev.ps1 ui       # drive a real game client through the features
powershell -File tools\dev.ps1 mp       # dedicated server and two clients
powershell -File tools\dev.ps1 compat   # the same tests with your enabled mods loaded too
powershell -File tools\dev.ps1 gif      # record the GIF above (needs ffmpeg)
```

Tests run in their own save folder (`..\_testdata`), never your real one.

| Path | What's there |
| --- | --- |
| `AutomatedDrill/` | The mod |
| `tests/AutomatedDrillTests/` | A second, developer-only mod that runs the tests |
| `tools/` | Build and test helper, sprite generator, banner generator |
| `assets/` | Pictures for this page |

More: [TESTING.md](TESTING.md) (install and try it) · [ARCHITECTURE.md](ARCHITECTURE.md) ·
[MODDING_KNOWLEDGE.md](MODDING_KNOWLEDGE.md) · [CHANGELOG.md](CHANGELOG.md) · [TODO.md](TODO.md) (roadmap) ·
[PROJECT_PROGRESS.md](PROJECT_PROGRESS.md)

## License

[MIT](LICENSE). The sprites are original, drawn by code: `dotnet run --project tools\art` rewrites every one.
This is a fan-made mod; Terraria belongs to Re-Logic and the mod runs on tModLoader.
