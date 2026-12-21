# Installing and testing

## Install

1. Get `AutomatedDrill.tmod` from the [latest release](https://github.com/thecolevaughn/Terraria-Automated-Drill/releases/latest)
   and put it in `Documents\My Games\Terraria\tModLoader\Mods`.
2. Start tModLoader, open **Workshop → Manage Mods**, enable **Automated Mining Drill**, reload.

Try it on a new or copied world first.

## Play through it (about ten minutes)

| Do this | You should see |
| --- | --- |
| At an anvil with 20 iron bars, 8 gold bars and 50 stone, craft the drill | One **Automated Mining Drill** |
| Hold it and point at open ground beside a rock wall | A green outline; red if it doesn't fit |
| Click | The drill tank sitting there, and the item gone |
| Right-click it, press **Start** | Smoke rises from the stack and hangs in front of the rock above, the bit spins, the wall comes apart, the cargo count climbs |
| Walk away, dig nearby, come back | It has carried on |
| Click a stack in the window, then right-click another | A full stack on your cursor, then a single item |
| Craft a Wide head, hold it, click the head slot | A taller tunnel; the old head in your hand; cargo unchanged |
| Put a chest in its path | It floats past; the chest and contents are untouched |
| Press **Pick up**, read the item's tooltip | Cargo count and fitted head |
| Place it again | The same cargo |
| Save and quit, then re-enter the world | The drill where you left it, cargo intact |
| Throw the drill item in the trash while it has cargo, type `/drill recover` | It comes back |

## With a friend

Both enable the mod, then join the same world (Host & Play or a server).

- Each of you sees the other's drill moving and the same tunnel.
- Open the same drill together and take items: the totals always add up, with nothing doubled.

## Automated checks

From a clone of the repository, with tModLoader installed through Steam and the .NET 8 SDK:

```powershell
powershell -File tools\dev.ps1 test     # about two minutes, no window
powershell -File tools\dev.ps1 ui       # opens the game and clicks through it; leave it alone while it runs
powershell -File tools\dev.ps1 mp       # a server and two game windows
powershell -File tools\dev.ps1 compat   # test and ui again with your enabled mods loaded
```

Each prints `pass` or `FAIL` per check and ends with `ALL PASSED`. The `compat` run moves your real mouse pointer
during the game part, because some mods read it directly.

## If something goes wrong

The error is usually in `tModLoader-Logs\client.log` (or `server.log`) in the tModLoader game folder. Note what you
were doing, the world seed, and your mod list.
