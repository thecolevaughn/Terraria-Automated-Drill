# Architecture

How the mod is put together and why. Paths are relative to `AutomatedDrill/`.

## The shape of it

```mermaid
flowchart LR
  subgraph Client
    UI[Drill window] --> DC[DrillClient]
    Item[Drill item] --> DC
    R[DrillRenderer]
  end
  subgraph Owner["World owner: server, or single player"]
    DA[DrillActions: checks every request]
    Sim[DrillSimulation: one step per tick]
    Sys[(DrillSystem: drills + cargo records)]
    DA --> Sys
    Sim --> Sys
  end
  DC -- "single player: call" --> DA
  DC -- "multiplayer: packet" --> DA
  Sys -- "state, cargo, items" --> R
  Sys -- "packets" --> UI
```

One rule holds everything together: **only the world owner changes anything.** `DrillClient` either calls
`DrillActions` directly (single player) or sends a packet that ends in the same call on the server. There is one
code path for rules, so single player testing covers multiplayer logic.

## A drill is data, not a tile

`Common/Drills/Drill.cs` is a plain object: position, direction, on/off, head name, status, timer. `DrillSystem`
(a `ModSystem`) owns a dictionary of them, ticks them in `PostUpdateWorld`, and saves them with the world.

Other choices were rejected:

| Option | Why not |
| --- | --- |
| Multi-tile with a `TileEntity` | Moving means destroying and re-placing tiles every step, the tiles displace liquid, and the body would block players. |
| Projectile | Projectiles have an owner and a lifetime and are limited in number. A drill must outlive its owner's session. |
| NPC | Brings despawning, targeting, damage and spawn limits that all have to be switched off. |

The cost: drawing, clicking and collision are ours. `DrillRenderer` draws in `PostDrawTiles`, `DrillUISystem`
hit-tests the mouse, and nothing collides with the body, which is what "floating" should mean here.

## The work cycle

`Common/Drills/DrillSimulation.cs`:

```
Off ──start──> look at the next column ──> something to mine ──> Drilling ──> mine it ──┐
                        ▲                └─> clear ──> Moving (glide one tile) ──┐      │
                        └──────────────────────────────────────────────────────┴──────┘
                                         └─> can't ──> Blocked (look again every second)
```

The time to clear a column is the number of pickaxe hits its blocks need, times the head's ticks per hit.
After mining it looks again before moving, so blocks that fell into the column are dealt with.

## Deciding what may be broken

`Common/Mining/MiningRules.cs` asks the game instead of keeping lists:

1. `Player.GetPickaxeDamage` (private; bound to a delegate once) answers "how much would a pick of this power do
   to this tile?". Vanilla thresholds, modded `MinPick`, `MineResist` and damage hooks all come along.
2. `WorldGen.CanKillTile` covers the rest, including mods' `CanKillTile` hooks and vanilla's "not while something
   stands on it" rules.
3. A short protected list on top: containers, tile entities, signs and gravestones (and what holds them), axe and
   hammer tiles, boss-summoning tiles, and anything another mod registers.

An obstacle only stops the drill if it is solid; otherwise the drill floats past.

## Catching the drops

`Common/Mining/DropCapture.cs` is a `GlobalItem` that records items spawned while the drill's `KillTile` calls
run, then moves them into the hold. This handles modded drops and chain reactions without knowing what any tile drops.

## Cargo

`Common/Storage/DrillStorage.cs` is a list of `{item prototype, count}` with a 64-bit count, so there are no slots
to fill. Two items share an entry only if their mods allow stacking **and** their saved form is byte-identical.
A withdrawal is never more than one full stack.

**Where it lives** matters most. Cargo is stored in the world file, keyed by the drill's GUID
(`DrillSystem.Records`). The item in your inventory holds only a `DrillKey`: GUID, world ID, a cargo count for the
tooltip, head name and a generation number. So:

- copying the item cannot copy the cargo, and only one drill per GUID can be placed;
- a lost item can be re-issued (`/drill recover`);
- the generation number (bumped on each pick up) stops an old copy from bringing back a head that was swapped out;
- cargo can't travel between worlds, and the mod refuses rather than hiding it.

## Networking

`Common/Net/DrillNet.cs`. One byte of packet type, then fields.

| Client → server | Server → client |
| --- | --- |
| `RequestSync` (on joining) | `DrillState` (broadcast on every change) |
| `Deploy` | `Deployed` (consume the item now) |
| `SetActive`, `TurnAround`, `PickUp`, `InstallHead` | `DrillRemoved`, `KeyReturned`, `HeadResult` |
| `OpenStorage`, `CloseStorage` | `StorageChunk` (only to players with the window open) |
| `Withdraw`, `TakeStacks` | `GiveItem`, `Failed` |

Notes:

- Clients advance `Timer` themselves between updates, so gliding is smooth without a packet per tick.
- Cargo is sent in chunks under the packet size limit, and refreshed at most four times a second while it changes.
- Tile changes use vanilla messages (`TileManipulation`, `SendTileSquare`).
- Trust model: the server checks reach and state, but (like vanilla) it trusts what a client says it is holding.

## Interface

`Common/UI/`: a `UIState` with a draggable panel. `CargoGrid` draws only the visible rows, so a hold with
thousands of kinds costs no more than an empty one. The window stays usable up to 48 tiles away, because a working
drill walks off while you watch it.

## Adding a mining head

Derive from `MiningHeadItem`, give it `TunnelHeight`, `PickPower`, `HitTicks` and `TravelTicks`, add an item sprite,
a `_Bit` sprite sheet (four frames stacked vertically), a localization entry and a recipe. Nothing else changes;
another mod can do the same. Heads are saved by full name, and an unknown name falls back to the Standard head.

## Tests

`tests/AutomatedDrillTests` is a second mod that only runs when an environment variable asks it to.

- `ServerTests.cs` runs inside a headless server as the world loads, drives the simulation tick by tick, and exits.
- `Driver.cs` and the `Scripts.*.cs` files drive a real client with a virtual mouse, check what happened, and take
  screenshots. The same driver records the README GIF.
- `tools/dev.ps1` builds, launches and collects results, always with its own `-tmlsavedirectory`.
