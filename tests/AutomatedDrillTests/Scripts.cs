using System;
using System.Collections;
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
	public sealed partial class Driver
	{
		private static Drill OnlyDrill => DrillSystem.Drills.Values.FirstOrDefault();

		private static long InCargo(Guid id) => DrillClient.Contents(id).Sum(entry => entry.Count);

		private static int InventoryCount(Func<Item, bool> match) => Me.inventory.Take(58).Where(item => !item.IsAir && match(item)).Sum(item => item.stack);

		private static int HeldAndCarried() => InventoryCount(item => item.ModItem?.Mod.Name != "AutomatedDrill") + (Main.mouseItem.IsAir ? 0 : Main.mouseItem.stack);

		private static void Outfit()
		{
			foreach (Item item in Me.inventory) {
				item.TurnToAir();
			}

			Me.inventory[0] = new Item(ModContent.ItemType<DrillItem>());
			Me.armor[0] = new Item(ItemID.MiningHelmet);
			Me.selectedItem = 0;
			Me.AddBuff(BuffID.Shine, 60 * 600);
			Me.AddBuff(BuffID.NightOwl, 60 * 600);
		}

		private static void Teleport(Vector2 position)
		{
			Me.position = position;
			Me.velocity = Vector2.Zero;
			Me.fallStart = (int)(position.Y / 16);
		}

		/// <summary>Where the drill item is aimed: its bottom middle sits on this tile.</summary>
		private static Point DeployTile => new Point(Stage.Face - 3, Stage.Floor);

		private static IEnumerator Run(IEnumerator inner)
		{
			while (inner.MoveNext()) {
				yield return inner.Current;
			}
		}

		// ------------------------------------------------------------------ single player walkthrough

		private static IEnumerator UiScript()
		{
			Stage.Build();
			Outfit();
			Teleport(Stage.PlayerStart);
			yield return 90;

			// Make the drill the ordinary way: materials in the inventory, an anvil beside the player.
			Me.inventory[0].TurnToAir();
			WorldGen.PlaceTile(Stage.Face - 12, Stage.Floor, TileID.Anvils, mute: true, forced: true);
			Me.inventory[1] = new Item(ItemID.IronBar, 20);
			Me.inventory[2] = new Item(ItemID.GoldBar, 8);
			Me.inventory[3] = new Item(ItemID.StoneBlock, 50);
			Main.playerInventory = true;
			yield return 30;
			int recipe = Array.FindIndex(Main.availableRecipe, 0, Main.numAvailableRecipes, index => Main.recipe[index].createItem.ModItem is DrillItem);
			Check("the drill shows up as craftable at an anvil", recipe >= 0, $"available={Main.numAvailableRecipes}");
			Main.focusRecipe = recipe;
			Main.recFastScroll = true;
			yield return 30;
			// Where the game draws the focused recipe.
			Vector2 craftButton = new Vector2(46, 406 + (Main.screenHeight - 600) / 2);
			MoveTo(craftButton);
			yield return 10;
			Shot("00-crafting");
			yield return 5;
			foreach (var step in Each(ClickAt(craftButton))) yield return step;
			Check("clicking it crafts the drill", Main.mouseItem.ModItem is DrillItem, $"cursor={Main.mouseItem.Name}");
			Check("and uses the materials", InventoryCount(item => item.type is ItemID.IronBar or ItemID.GoldBar or ItemID.StoneBlock) == 0);
			Me.inventory[0] = Main.mouseItem.Clone();
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();
			Main.playerInventory = false;
			Me.selectedItem = 0;
			yield return 20;

			Point target = DeployTile;
			MoveTo(TileOnScreen(target.X, target.Y));
			yield return 10;
			Shot("01-placement-preview");
			yield return 5;
			foreach (var step in Each(ClickAt(TileOnScreen(target.X, target.Y)))) yield return step;
			yield return 20;
			Check("clicking with the drill item places a drill", DrillSystem.Drills.Count == 1);
			Check("and uses up the item", InventoryCount(item => item.ModItem is DrillItem) == 0);
			Drill drill = OnlyDrill;
			Guid id = drill.Id;

			MoveTo(OnScreen(drill.Center));
			yield return 10;
			Shot("02-hover");
			yield return 5;
			foreach (var step in Each(ClickAt(OnScreen(drill.Center), right: true))) yield return step;
			Check("right click opens the drill window", DrillUISystem.IsOpen);
			yield return 20;
			Shot("03-window-empty");
			yield return 5;

			foreach (var step in Each(ClickAt(Button("Start")))) yield return step;
			Check("the Start button starts it", drill.Active);
			yield return 600;
			Shot("04-drilling");
			yield return 5;
			Check("it tunnels into the rock", drill.Left + Drill.WidthTiles > Stage.Face + 2, $"left={drill.Left} face={Stage.Face} {drill.Status}/{drill.Reason}");
			Check("cargo appears in the window", DrillClient.Contents(id).Count >= 3, $"kinds={DrillClient.Contents(id).Count}");

			foreach (var step in Each(ClickAt(Button("Stop")))) yield return step;
			Check("the Stop button stops it", !drill.Active);
			yield return 30;

			var twins = DrillClient.Contents(id).GroupBy(entry => (entry.Item.type, entry.Item.prefix)).Where(group => group.Count() > 1).ToList();
			Check("each kind of item has one slot", twins.Count == 0, twins.Count == 0 ? "" : string.Join(" || ", twins.Take(1).SelectMany(group =>
				group.Take(2).Select(entry => $"{entry.Item.Name} x{entry.Count} {Terraria.ModLoader.IO.ItemIO.Save(entry.Item)} hash={Convert.ToHexString(entry.Fingerprint)}"))));

			long before = InCargo(id);
			foreach (var step in Each(ClickAt(CargoSlot(0)))) yield return step;
			Check("left click takes a stack onto the cursor", !Main.mouseItem.IsAir && InCargo(id) == before - Main.mouseItem.stack, $"cursor={Main.mouseItem.Name} x{Main.mouseItem.stack}");
			Shot("05-stack-on-cursor");
			yield return 5;

			// Park the cursor's stack in an empty inventory slot.
			Me.inventory[10] = Main.mouseItem.Clone();
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();

			before = InCargo(id);
			foreach (var step in Each(ClickAt(CargoSlot(0), right: true))) yield return step;
			Check("right click takes a single item", Main.mouseItem.stack == 1 && InCargo(id) == before - 1, $"cursor={Main.mouseItem.stack}");
			Me.inventory[11] = Main.mouseItem.Clone();
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();

			DrillUIState window = (DrillUIState)Window;
			foreach (var step in Each(ClickAt(Button("Sort: kind")))) yield return step;
			yield return 10;
			Shot("06-sorted-by-name");
			yield return 5;
			foreach (var step in Each(ClickAt(Button("Sort: name")))) yield return step;
			foreach (var step in Each(ClickAt(Button("Sort: count")))) yield return step;

			// Swap heads by holding a new one and clicking the head slot.
			before = InCargo(id);
			Main.mouseItem = new Item(ModContent.ItemType<WideHead>());
			foreach (var step in Each(ClickAt(HeadSlotPosition()))) yield return step;
			Check("clicking the head slot fits the held head", drill.Head is WideHead, drill.HeadName);
			Check("and hands back the old one", Main.mouseItem.ModItem is StandardHead, Main.mouseItem.Name);
			Check("without touching the cargo", InCargo(id) == before);
			yield return 10;
			Shot("07-wide-head");
			yield return 5;
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();

			foreach (var step in Each(ClickAt(Button("Start")))) yield return step;
			foreach (var step in Each(ClickAt(Button("Turn around")))) yield return step;
			Check("Turn around flips it", drill.Direction == -1);
			foreach (var step in Each(ClickAt(Button("Turn around")))) yield return step;
			Check("and back", drill.Direction == 1);
			yield return 300;
			Teleport(drill.Position + new Vector2(-64, -16));
			yield return 30;
			if (!DrillUISystem.IsOpen) {
				DrillUISystem.Open(id);
				yield return 10;
			}

			Shot("08-wide-tunnel");
			yield return 5;
			foreach (var step in Each(ClickAt(Button("Stop")))) yield return step;

			before = InCargo(id);
			int carried = HeldAndCarried();
			foreach (var step in Each(ClickAt(Button("Take all")))) yield return step;
			yield return 20;
			Check("Take all moves the cargo to the inventory", InCargo(id) == 0 && HeldAndCarried() - carried == before, $"was={before} gained={HeldAndCarried() - carried}");

			// Mine a little more so the pick up carries something.
			foreach (var step in Each(ClickAt(Button("Start")))) yield return step;
			yield return 250;
			Teleport(drill.Position + new Vector2(-64, -16));
			yield return 20;
			foreach (var step in Each(ClickAt(Button("Stop")))) yield return step;
			long held = InCargo(id);
			foreach (var step in Each(ClickAt(Button("Pick up")))) yield return step;
			yield return 20;
			Item carriedDrill = Me.inventory.Take(58).FirstOrDefault(item => item.ModItem is DrillItem);
			Check("Pick up returns the drill item", carriedDrill is not null && DrillSystem.Drills.Count == 0 && !DrillUISystem.IsOpen);
			Check("which remembers its cargo", held > 0 && carriedDrill is not null && ((DrillItem)carriedDrill.ModItem).Key.CargoCount == held, $"held={held}");

			// Lose the item, then get it back with the chat command.
			carriedDrill?.TurnToAir();
			Chat("/drill recover");
			yield return 30;
			carriedDrill = Me.inventory.Take(58).FirstOrDefault(item => item.ModItem is DrillItem);
			Check("/drill recover gives a lost drill back", carriedDrill is not null && ((DrillItem)carriedDrill.ModItem).Key.CargoCount == held);

			if (carriedDrill is not null) {
				int slot = Array.IndexOf(Me.inventory, carriedDrill);
				(Me.inventory[0], Me.inventory[slot]) = (Me.inventory[slot], Me.inventory[0]);
				Main.playerInventory = false;
				Me.selectedItem = 0;
				Teleport(Stage.PlayerStart);
				yield return 40;
				foreach (var step in Each(ClickAt(TileOnScreen(target.X - 4, target.Y)))) yield return step;
				yield return 20;
				Check("placing it again restores the cargo", OnlyDrill is not null && OnlyDrill.Id == id && InCargo(id) == held, $"drills={DrillSystem.Drills.Count}");
				Shot("09-replaced");
				yield return 10;
			}
		}

		/// <summary>Lets one script step run another and pass its waits through.</summary>
		private static System.Collections.Generic.IEnumerable<object> Each(IEnumerator inner)
		{
			while (inner.MoveNext()) {
				yield return inner.Current;
			}
		}
	}
}
