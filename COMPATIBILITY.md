# Compatibility

## Versions

| | |
| --- | --- |
| tModLoader | 2026.10.3.1 (stable). Other versions are untested. |
| Terraria | 1.4.4.9, the version that tModLoader is built on |
| Runtime | .NET 8 |
| Sides | Required on the server and every client |

The 1.4.5 preview branch of tModLoader is not supported.

## Other mods

**Tested** (21 December 2026): loaded together with 30 other mods, including Calamity and several of its companions,
storage, inventory and mining mods. The 88-check server suite at the time of writing and the in-game walkthrough passed,
and nothing about this mod appeared in the error log. Run the same check against your own list with
`powershell -File tools\dev.ps1 compat`.

That test shows they load and work side by side. It does not test every block or item those mods add.

**How modded content is handled**

- **Blocks:** no ID lists. A modded block is mined if a pickaxe of the head's strength could mine it, so `MinPick`,
  `MineResist`, `CanKillTile` and `KillTile` are all respected.
- **Drops:** whatever spawns while the block breaks goes into the hold, including extra drops added by other mods.
- **Items:** prefixes and mod data are kept. Items that differ in either stay separate.
- **A mod you disable:** its items in a hold become tModLoader's usual placeholder and turn back when you re-enable it.

**Possible friction**

- A mod that changes what drops from tiles at a distance, or delivers drops straight to a player, may bypass the hold.
- A modded machine that keeps data without using a `TileEntity`, a chest or a sign won't be recognised as valuable.
  Its author (or you) can protect it with the call below.
- If another mod's tile is a boss trigger, protect it the same way. Vanilla's two are already covered.

## Cross-mod call

```csharp
if (ModLoader.TryGetMod("AutomatedDrill", out Mod drill)) {
    drill.Call("AddProtectedTile", ModContent.TileType<MyFragileMachine>());
}
```

Call it from `PostSetupContent`. Returns `true` when accepted.

Other mods can also add mining heads by deriving from `AutomatedDrill.Content.Items.Heads.MiningHeadItem`.

## Removing the mod

Drills and cargo are part of the world's mod data. Empty your drills before removing the mod for good.
tModLoader keeps data belonging to a disabled mod so re-enabling should bring it back, but that round trip has not
been tested here.
