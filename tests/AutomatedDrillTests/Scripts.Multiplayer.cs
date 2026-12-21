using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Net;
using AutomatedDrill.Common.UI;
using AutomatedDrill.Content.Items;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace AutomatedDrillTests
{
	/// <summary>
	/// Two real clients against a dedicated server. "mp-a" places and runs a drill; "mp-b" joins late and uses the
	/// same drill. They take turns through small signal files in the DRILL_SYNC folder.
	/// </summary>
	public sealed partial class Driver
	{
		private static string SyncDir => Environment.GetEnvironmentVariable("DRILL_SYNC");

		private static void Signal(string name, object value = null)
		{
			File.WriteAllText(Path.Combine(SyncDir, name), value?.ToString() ?? "");
			Log($"signal {name} {value}");
		}

		private static long Read(string name) => long.Parse(File.ReadAllText(Path.Combine(SyncDir, name)));

		private static bool Signalled(string name) => File.Exists(Path.Combine(SyncDir, name));

		private static IEnumerable<object> Until(Func<bool> condition, string what, int timeoutTicks = 3600)
		{
			for (int tick = 0; tick < timeoutTicks; tick++) {
				if (condition()) {
					yield break;
				}

				yield return 1;
			}

			Check("waited for " + what, false, "timed out");
		}

		private static void Approach(Drill drill) => Teleport(drill.Position + new Vector2(-64, -16));

		private static IEnumerable<object> OpenWindow(Drill drill)
		{
			foreach (var step in Each(ClickAt(OnScreen(drill.Center), right: true))) yield return step;
			foreach (var step in Until(() => DrillUISystem.IsOpen, "the window", 120)) yield return step;
		}

		/// <summary>Right clicks the first cargo slot repeatedly, banking each item taken.</summary>
		private static IEnumerable<object> Grab(int times)
		{
			for (int i = 0; i < times; i++) {
				foreach (var step in Each(ClickAt(CargoSlot(0), right: true, hold: 2))) yield return step;
				if (!Main.mouseItem.IsAir) {
					Me.GetItem(Me.whoAmI, Main.mouseItem.Clone(), GetItemSettings.InventoryUIToInventorySettings);
					Main.mouseItem.TurnToAir();
					Me.inventory[58].TurnToAir();
				}
			}
		}

		private static int SolidBehind(Drill drill)
		{
			int solid = 0;
			for (int x = Stage.Face; x < drill.Left; x++) {
				for (int y = drill.Floor - 2; y <= drill.Floor; y++) {
					Tile tile = Main.tile[x, y];
					if (tile.HasTile && Main.tileSolid[tile.TileType]) {
						solid++;
					}
				}
			}

			return solid;
		}

		private static IEnumerator MultiplayerFirst()
		{
			Outfit();
			Teleport(Stage.PlayerStart);
			yield return 240;
			Check("connected as a multiplayer client", Main.netMode == NetmodeID.MultiplayerClient);

			Point target = DeployTile;
			foreach (var step in Each(ClickAt(TileOnScreen(target.X, target.Y)))) yield return step;
			foreach (var step in Until(() => DrillSystem.Drills.Count == 1 && InventoryCount(i => i.ModItem is DrillItem) == 0, "the server to place the drill", 600)) yield return step;
			Check("placed through the server", DrillSystem.Drills.Count == 1);
			Drill drill = OnlyDrill;
			Guid id = drill.Id;

			foreach (var step in OpenWindow(drill)) yield return step;
			foreach (var step in Each(ClickAt(Button("Start")))) yield return step;
			foreach (var step in Until(() => drill.Active, "it to start", 300)) yield return step;
			Check("started through the server", drill.Active);
			yield return 200;
			Shot("mp-a-drilling");

			foreach (var step in Until(() => drill.CargoCount >= 25, "cargo")) yield return step;
			foreach (var step in Each(ClickAt(Button("Stop")))) yield return step;
			foreach (var step in Until(() => !drill.Active, "it to stop", 300)) yield return step;
			yield return 90;
			long mined = drill.CargoCount;
			Check("the client's cargo list matches the server", InCargo(id) == mined, $"list={InCargo(id)} count={mined}");
			Signal("a-stopped", mined);

			foreach (var step in Until(() => Signalled("b-ready"), "the second player", 7200)) yield return step;
			yield return 60;
			Approach(drill);
			yield return 20;
			Signal("race");
			foreach (var step in Grab(12)) yield return step;
			yield return 120;
			long mine = HeldAndCarried();
			Signal("a-taken", mine);
			foreach (var step in Until(() => Signalled("b-taken"), "the other player's count")) yield return step;
			yield return 90;
			long theirs = Read("b-taken");
			Check("both players could withdraw at once", mine > 0 && theirs > 0, $"a={mine} b={theirs}");
			Check("nothing was duplicated or lost", drill.CargoCount + mine + theirs == mined, $"{drill.CargoCount} left + {mine} + {theirs} = {mined}");
			Check("both see the same remaining cargo", InCargo(id) == drill.CargoCount, $"list={InCargo(id)} count={drill.CargoCount}");

			long remaining = drill.CargoCount;
			foreach (var step in Each(ClickAt(Button("Pick up")))) yield return step;
			foreach (var step in Until(() => DrillSystem.Drills.Count == 0 && InventoryCount(i => i.ModItem is DrillItem) == 1, "the pick up", 600)) yield return step;
			Item carried = Me.inventory.First(i => i.ModItem is DrillItem);
			Check("picked up with its cargo", ((DrillItem)carried.ModItem).Key.CargoCount == remaining);
			Signal("a-pickedup", remaining);
			foreach (var step in Until(() => Signalled("b-sawgone"), "the other player")) yield return step;

			// Keep a copy of the item, the way a duplication bug would, then place the original.
			Item copy = carried.Clone();
			int slot = Array.IndexOf(Me.inventory, carried);
			(Me.inventory[0], Me.inventory[slot]) = (Me.inventory[slot], Me.inventory[0]);
			Main.playerInventory = false;
			Me.selectedItem = 0;
			Teleport(Stage.PlayerStart);
			yield return 60;
			foreach (var step in Each(ClickAt(TileOnScreen(target.X, target.Y)))) yield return step;
			foreach (var step in Until(() => DrillSystem.Drills.Count == 1 && InventoryCount(i => i.ModItem is DrillItem) == 0, "it to be placed again", 600)) yield return step;
			Check("placed again with the same cargo", OnlyDrill?.Id == id && OnlyDrill.CargoCount == remaining);

			Me.inventory[0] = copy;
			yield return 30;
			foreach (var step in Each(ClickAt(TileOnScreen(target.X - 6, target.Y)))) yield return step;
			yield return 120;
			Check("a copied item cannot make a second drill", DrillSystem.Drills.Count == 1, $"drills={DrillSystem.Drills.Count}");
			Me.inventory[0].TurnToAir();
			Signal("a-replaced", remaining);

			drill = OnlyDrill;
			foreach (var step in Until(() => Signalled("b-head"), "the head swap")) yield return step;
			foreach (var step in Until(() => drill.Head is AdvancedHead, "the new head to reach us", 300)) yield return step;
			Check("sees the head the other player fitted", drill.Head is AdvancedHead, drill.HeadName);

			foreach (var step in Until(() => Signalled("b-second"), "the second drill")) yield return step;
			yield return 60;
			Check("sees both drills", DrillSystem.Drills.Count == 2, $"drills={DrillSystem.Drills.Count}");
			Approach(drill);
			yield return 30;
			Shot("mp-a-two-drills");
			yield return 30;
			Signal("a-done");
			foreach (var step in Until(() => Signalled("b-done"), "the other player to finish")) yield return step;
		}

		private static IEnumerator MultiplayerSecond()
		{
			Outfit();
			Teleport(Stage.PlayerStart);
			yield return 240;
			foreach (var step in Until(() => DrillSystem.Drills.Count == 1, "the existing drill", 600)) yield return step;
			Drill drill = OnlyDrill;
			Guid id = drill.Id;
			long mined = Read("a-stopped");
			Check("a late joiner sees the drill and its state", !drill.Active && drill.CargoCount == mined && drill.Head is StandardHead, $"count={drill.CargoCount}/{mined}");
			Approach(drill);
			yield return 90;
			Check("and the tunnel it dug", SolidBehind(drill) == 0 && drill.Left > Stage.Face, $"solid={SolidBehind(drill)} left={drill.Left}");
			Check("with no stray drops lying about", !Main.item.Take(Main.maxItems).Any(i => i.active && Vector2.Distance(i.Center, drill.Center) < 300));

			foreach (var step in OpenWindow(drill)) yield return step;
			foreach (var step in Until(() => InCargo(id) == mined, "the cargo list", 300)) yield return step;
			Check("receives the whole cargo list", InCargo(id) == mined, $"{InCargo(id)}/{mined}");
			Shot("mp-b-window");
			yield return 10;
			Signal("b-ready");
			foreach (var step in Until(() => Signalled("race"), "the race")) yield return step;
			foreach (var step in Grab(12)) yield return step;
			yield return 120;
			Signal("b-taken", HeldAndCarried());

			foreach (var step in Until(() => Signalled("a-pickedup"), "the pick up")) yield return step;
			yield return 60;
			Check("sees the drill go, and its window closes", DrillSystem.Drills.Count == 0 && !DrillUISystem.IsOpen);
			Signal("b-sawgone");

			foreach (var step in Until(() => Signalled("a-replaced"), "it to return")) yield return step;
			yield return 60;
			Check("sees it return", DrillSystem.Drills.Count == 1 && OnlyDrill.Id == id && OnlyDrill.CargoCount == Read("a-replaced"));
			drill = OnlyDrill;
			Approach(drill);
			yield return 30;
			foreach (var step in OpenWindow(drill)) yield return step;
			Main.mouseItem = new Item(ModContent.ItemType<AdvancedHead>());
			foreach (var step in Each(ClickAt(HeadSlotPosition()))) yield return step;
			foreach (var step in Until(() => drill.Head is AdvancedHead && Main.mouseItem.ModItem is StandardHead, "the head swap", 300)) yield return step;
			Check("swaps another player's head through the server", drill.Head is AdvancedHead && Main.mouseItem.ModItem is StandardHead, $"{drill.HeadName} cursor={Main.mouseItem.Name}");
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();
			Signal("b-head");

			// A second drill, heading the other way.
			DrillUISystem.Close();
			Main.playerInventory = false;
			Me.inventory[0] = new Item(ModContent.ItemType<DrillItem>());
			Me.selectedItem = 0;
			Teleport(Stage.PlayerStart + new Vector2(-32, 0));
			yield return 60;
			Me.direction = -1;
			long firstCargo = drill.CargoCount;
			foreach (var step in Each(ClickAt(TileOnScreen(Stage.Face - 13, Stage.Floor)))) yield return step;
			foreach (var step in Until(() => DrillSystem.Drills.Count == 2, "the second drill", 600)) yield return step;
			Drill second = DrillSystem.Drills.Values.First(d => d.Id != id);
			foreach (var step in OpenWindow(second)) yield return step;
			foreach (var step in Each(ClickAt(Button("Start")))) yield return step;
			foreach (var step in Until(() => second.CargoCount > 0, "the second drill to mine")) yield return step;
			Check("two drills run with separate cargo", second.CargoCount > 0 && drill.CargoCount == firstCargo && second.Direction == -1, $"first={drill.CargoCount} second={second.CargoCount} dir={second.Direction}");
			yield return 120;
			Shot("mp-b-two-drills");
			yield return 30;
			Signal("b-second");
			foreach (var step in Until(() => Signalled("a-done"), "the first player to finish")) yield return step;
			Signal("b-done");
		}

		private static IEnumerator GifScript()
		{
			yield break;
		}
	}
}
