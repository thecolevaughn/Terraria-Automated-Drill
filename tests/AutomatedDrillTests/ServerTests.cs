using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Storage;
using AutomatedDrill.Content.Items;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace AutomatedDrillTests
{
	/// <summary>
	/// Runs inside a dedicated server as soon as the world has loaded, then exits. Choose a run with the
	/// DRILL_TEST environment variable ("main", "save" or "load"); results go to DRILL_TEST_OUT.
	/// </summary>
	public sealed class ServerTests : ModSystem
	{
		private static readonly List<string> Lines = new();
		private static int _failures;
		private static Player _player;

		public override void PostWorldLoad()
		{
			string phase = Environment.GetEnvironmentVariable("DRILL_TEST");
			if (!Main.dedServ || string.IsNullOrEmpty(phase)) {
				return;
			}

			// The multiplayer run only needs the scene; the server then stays up for the clients.
			if (phase == "mp") {
				Stage.Build();
				return;
			}

			try {
				_player = new Player { active = true, name = "Tester" };
				switch (phase) {
					case "main":
						RunMain();
						break;
					case "save":
						PrepareSave();
						break;
					case "load":
						VerifyLoad();
						break;
				}
			}
			catch (Exception e) {
				_failures++;
				Lines.Add("FAIL  crashed: " + e);
			}

			Lines.Add(_failures == 0 ? "ALL PASSED" : $"{_failures} FAILED");
			File.WriteAllLines(Environment.GetEnvironmentVariable("DRILL_TEST_OUT") ?? "drill-tests.txt", Lines);
			Environment.Exit(_failures == 0 ? 0 : 1);
		}

		// ------------------------------------------------------------------ helpers

		private static void Check(string name, bool passed, string detail = "")
		{
			if (!passed) {
				_failures++;
			}

			Lines.Add($"{(passed ? "pass" : "FAIL")}  {name}{(detail.Length > 0 ? "  [" + detail + "]" : "")}");
		}

		private static void Clear(int x, int y, int width, int height)
		{
			for (int i = x; i < x + width; i++) {
				for (int j = y; j < y + height; j++) {
					Main.tile[i, j].ClearEverything();
				}
			}
		}

		private static void Fill(int x, int y, int width, int height, int type)
		{
			for (int i = x; i < x + width; i++) {
				for (int j = y; j < y + height; j++) {
					Tile tile = Main.tile[i, j];
					tile.ClearEverything();
					tile.HasTile = true;
					tile.TileType = (ushort)type;
				}
			}

			WorldGen.RangeFrame(x - 1, y - 1, x + width, y + height);
		}

		private static int Solid(int x, int y, int width, int height)
		{
			int n = 0;
			for (int i = x; i < x + width; i++) {
				for (int j = y; j < y + height; j++) {
					if (Main.tile[i, j].HasTile) {
						n++;
					}
				}
			}

			return n;
		}

		private static void Stand(int tileX, int tileY) => _player.Center = new Vector2(tileX * 16 + 8, tileY * 16 + 8);

		private static void Reach(Drill drill) => _player.Center = drill.Center;

		/// <summary>An empty sky strip with a placed drill whose floor row is <paramref name="floor"/>.</summary>
		private static Drill Arena(int floor, string head = "StandardHead", int x = 300, int direction = 1)
		{
			Clear(x - 5, floor - 8, 80, 12);
			Stand(x + 1, floor);
			var key = new DrillKey { Id = Guid.NewGuid(), HeadName = "AutomatedDrill/" + head };
			string error = DrillActions.Deploy(_player, key, x + 1, floor, direction, out Drill drill);
			if (error is not null) {
				throw new InvalidOperationException("deploy failed: " + error);
			}

			return drill;
		}

		private static void Tick(int ticks)
		{
			var system = ModContent.GetInstance<DrillSystem>();
			for (int i = 0; i < ticks; i++) {
				system.PostUpdateWorld();
			}
		}

		private static void Start(Drill drill, int ticks)
		{
			Reach(drill);
			DrillActions.SetActive(_player, drill.Id, true);
			Tick(ticks);
		}

		private static DrillStorage Cargo(Drill drill) => DrillSystem.RecordFor(drill.Id).Storage;

		private static long Stored(Drill drill, int itemType) => Cargo(drill).Entries.Where(e => e.Item.type == itemType).Sum(e => e.Count);

		private static int Loose(int itemType) => Main.item.Take(Main.maxItems).Where(i => i.active && i.type == itemType).Sum(i => i.stack);

		private static void Remove(Drill drill)
		{
			DrillSystem.Drills.Remove(drill.Id);
			DrillSystem.Records.Remove(drill.Id);
		}

		// ------------------------------------------------------------------ main run

		private static void RunMain()
		{
			foreach (Item item in Main.item) {
				item?.TurnToAir();
			}

			Mining();
			Obstructions();
			FurnitureAndSigns();
			ModdedBlocks();
			Liquids();
			Heads();
			Storage();
			PickUpAndReplace();
			MultipleDrills();
			Recipes();
			Serialisation();
		}

		private static void Mining()
		{
			const int floor = 100;
			Drill drill = Arena(floor);
			Check("new drill is off and does nothing", !drill.Active && drill.Status == DrillStatus.Off);
			Fill(303, floor - 4, 10, 5, TileID.Stone);
			Tick(200);
			Check("an inactive drill does not move or mine", drill.Left == 300 && Solid(303, floor - 4, 10, 5) == 50);

			Start(drill, 1500);
			Check("drill advanced through the wall", drill.Left > 312, $"left={drill.Left}");
			Check("standard head clears exactly 3 rows", Solid(303, floor - 2, 10, 3) == 0, $"remaining={Solid(303, floor - 2, 10, 3)}");
			Check("rows above the tunnel are untouched", Solid(303, floor - 4, 10, 2) == 20);
			Check("mined stone is in the cargo hold", Stored(drill, ItemID.StoneBlock) == 30, $"stored={Stored(drill, ItemID.StoneBlock)}");
			Check("no drops are left lying around", Loose(ItemID.StoneBlock) == 0, $"loose={Loose(ItemID.StoneBlock)}");
			// Drops from the world must merge, not just items the test makes itself.
			Check("repeated drops of one item share a slot", Cargo(drill).Entries.Count(e => e.Item.type == ItemID.StoneBlock) == 1,
				string.Join(" | ", Cargo(drill).Entries.Take(3).Select(e => $"{e.Count}x {Terraria.ModLoader.IO.ItemIO.Save(e.Item)} prefix={e.Item.prefix}")));
			Check("cargo count matches the hold", drill.CargoCount == Cargo(drill).TotalCount);

			int before = drill.Left;
			Reach(drill);
			DrillActions.TurnAround(_player, drill.Id);
			Tick(400);
			Check("turn around reverses travel", drill.Direction == -1 && drill.Left < before, $"left={drill.Left}");
			Reach(drill);
			DrillActions.SetActive(_player, drill.Id, false);
			before = drill.Left;
			Tick(200);
			Check("stop halts the drill", drill.Left == before && drill.Status == DrillStatus.Off);
			Stand(drill.Left + 60, floor);
			Check("out of reach players cannot control it", DrillActions.SetActive(_player, drill.Id, true) == "TooFar");
			Remove(drill);
		}

		private static void Obstructions()
		{
			const int floor = 130;

			Drill drill = Arena(floor);
			Fill(308, floor - 2, 2, 3, TileID.LihzahrdBrick);
			Start(drill, 600);
			Check("stops at a block needing more pick power", drill.Status == DrillStatus.Blocked && drill.Reason == BlockReason.NeedsPower, $"{drill.Status}/{drill.Reason}");
			Check("stops right before it", drill.Left == 305, $"left={drill.Left}");
			Check("and leaves it intact", Solid(308, floor - 2, 2, 3) == 6);
			Clear(308, floor - 2, 2, 3);
			Tick(200);
			Check("carries on once the obstacle is gone", drill.Left > 308, $"left={drill.Left}");
			Remove(drill);

			// A chest is not solid, so the drill floats past it like a player would.
			drill = Arena(floor);
			Fill(306, floor + 1, 6, 1, TileID.Stone);
			int chest = WorldGen.PlaceChest(308, floor);
			Main.chest[chest].item[0].SetDefaults(ItemID.GoldBar);
			Start(drill, 600);
			Check("floats past a chest without breaking it", drill.Left > 310 && Main.tile[308, floor].HasTile && Main.tile[308, floor].TileType == TileID.Containers, $"left={drill.Left}");
			Check("chest contents are safe", Main.chest[chest] is not null && Main.chest[chest].item[0].type == ItemID.GoldBar);
			Remove(drill);
			Chest.DestroyChestDirect(Main.chest[chest].x, Main.chest[chest].y, chest);
			Clear(306, floor - 3, 8, 5);

			// The block under a chest may not be mined, or the chest would fall.
			drill = Arena(floor);
			Fill(308, floor, 2, 1, TileID.Stone);
			chest = WorldGen.PlaceChest(308, floor - 1);
			Start(drill, 600);
			Check("will not dig out the block holding up a chest", drill.Status == DrillStatus.Blocked && Main.tile[308, floor].HasTile && Main.tile[308, floor - 1].HasTile, $"{drill.Status}/{drill.Reason} chest={chest}");
			Remove(drill);
			Chest.DestroyChestDirect(Main.chest[chest].x, Main.chest[chest].y, chest);
			Clear(306, floor - 3, 8, 5);

			drill = Arena(floor);
			Fill(307, floor, 1, 1, ModContent.TileType<BedrockTile>());
			Start(drill, 600);
			Check("stops at a modded unbreakable block", drill.Status == DrillStatus.Blocked && drill.Reason == BlockReason.Unbreakable, $"{drill.Status}/{drill.Reason}");
			Remove(drill);

			drill = Arena(floor, x: Main.maxTilesX - 60);
			Start(drill, 800);
			Check("stops at the edge of the world", drill.Status == DrillStatus.Blocked && drill.Reason == BlockReason.WorldEdge, $"{drill.Status}/{drill.Reason}");
			Remove(drill);
		}

		private static void FurnitureAndSigns()
		{
			const int floor = 145;

			Drill drill = Arena(floor);
			Fill(303, floor + 1, 30, 1, TileID.Stone);
			WorldGen.PlaceTile(307, floor, TileID.WorkBenches, mute: true);
			WorldGen.PlaceTile(311, floor, TileID.Platforms, mute: true);
			WorldGen.PlaceTile(313, floor, TileID.Torches, mute: true);
			bool placed = Main.tile[307, floor].HasTile && Main.tile[311, floor].HasTile && Main.tile[313, floor].HasTile;
			Start(drill, 700);
			Check("mines furniture, platforms and torches in its path", placed && Solid(303, floor - 2, 14, 3) == 0, $"placed={placed} left={drill.Left}");
			Check("and keeps what they drop", Stored(drill, ItemID.WorkBench) == 1 && Stored(drill, ItemID.WoodPlatform) == 1 && Stored(drill, ItemID.Torch) == 1,
				string.Join(", ", Cargo(drill).Entries.Select(e => $"{e.Count} {e.Item.Name}")));
			Remove(drill);

			// A sign standing on the floor and a gravestone: float past both.
			drill = Arena(floor);
			Fill(303, floor + 1, 30, 1, TileID.Stone);
			WorldGen.PlaceSign(307, floor, TileID.Signs);
			WorldGen.PlaceSign(311, floor - 1, TileID.Tombstones);
			Fill(313, floor, 1, 1, TileID.Dirt);
			int text = Sign.ReadSign(307, floor);
			if (text >= 0) {
				Sign.TextSign(text, "keep me");
			}

			placed = Main.tile[307, floor].TileType == TileID.Signs && Main.tile[311, floor].HasTile && Main.tile[311, floor].TileType == TileID.Tombstones;
			Start(drill, 700);
			Check("floats past a standing sign and keeps its text", placed && drill.Left > 312 && Main.tile[307, floor].TileType == TileID.Signs && Main.tile[307, floor].HasTile
				&& text >= 0 && Main.sign[text]?.text == "keep me", $"placed={placed} left={drill.Left} sign={text}");
			Check("and past a gravestone, still mining beyond it", Main.tile[311, floor].HasTile && !Main.tile[313, floor].HasTile);
			Remove(drill);

			// A sign hanging on the side of a block: that block stays.
			drill = Arena(floor);
			Fill(310, floor - 2, 1, 3, TileID.Stone);
			// Anchored to its right: the game places it just left of the given spot.
			WorldGen.PlaceSign(309, floor - 2, TileID.Signs);
			placed = Main.tile[309, floor - 2].HasTile && Main.tile[309, floor - 2].TileType == TileID.Signs;
			Start(drill, 700);
			Check("will not dig out the block a sign hangs on", placed && drill.Status == DrillStatus.Blocked && drill.Reason == BlockReason.Protected
				&& Solid(310, floor - 2, 1, 3) == 3 && Main.tile[309, floor - 2].HasTile, $"placed={placed} {drill.Status}/{drill.Reason}");
			Remove(drill);
		}

		private static void ModdedBlocks()
		{
			const int floor = 160;
			Drill drill = Arena(floor);
			Fill(305, floor - 2, 4, 3, ModContent.TileType<SoftOreTile>());
			Fill(312, floor - 2, 2, 3, ModContent.TileType<HardRockTile>());
			Start(drill, 1500);
			Check("mines a modded block within its power", Solid(305, floor - 2, 4, 3) == 0);
			Check("modded drops are stored", Stored(drill, ModContent.ItemType<SoftOreItem>()) == 12, $"stored={Stored(drill, ModContent.ItemType<SoftOreItem>())}");
			Check("respects a modded MinPick", drill.Status == DrillStatus.Blocked && Solid(312, floor - 2, 2, 3) == 6, $"{drill.Status}/{drill.Reason}");

			Reach(drill);
			long held = Cargo(drill).TotalCount;
			string error = DrillActions.InstallHead(_player, drill.Id, "AutomatedDrill/AdvancedHead", out string removed);
			Check("advanced head installs and returns the old one", error is null && removed == "AutomatedDrill/StandardHead", $"{error} {removed}");
			Check("changing heads keeps the cargo", Cargo(drill).TotalCount == held);
			Tick(600);
			Check("advanced head mines the hard modded block", Solid(312, floor - 2, 2, 3) == 0 && Stored(drill, ModContent.ItemType<HardRockItem>()) == 6);
			Reach(drill);
			Check("fitting the same head again is refused", DrillActions.InstallHead(_player, drill.Id, "AutomatedDrill/AdvancedHead", out _) == "SameHead");
			Check("a non-head is refused", DrillActions.InstallHead(_player, drill.Id, "AutomatedDrill/DrillItem", out _) == "UnknownHead");
			Remove(drill);
		}

		private static void Liquids()
		{
			const int floor = 190;
			Drill drill = Arena(floor);
			Fill(304, floor + 1, 20, 1, TileID.GrayBrick);
			int[] kinds = { LiquidID.Water, LiquidID.Lava, LiquidID.Honey };
			for (int k = 0; k < kinds.Length; k++) {
				for (int x = 306 + k * 4; x < 308 + k * 4; x++) {
					for (int y = floor - 2; y <= floor; y++) {
						Tile tile = Main.tile[x, y];
						tile.LiquidType = kinds[k];
						tile.LiquidAmount = 255;
					}
				}
			}

			Start(drill, 1200);
			Check("liquids do not stop the drill", drill.Left > 318, $"left={drill.Left} {drill.Status}");
			int liquid = 0;
			for (int x = 300; x < 330; x++) {
				for (int y = floor - 4; y <= floor; y++) {
					liquid += Main.tile[x, y].LiquidAmount;
				}
			}

			Check("liquids are not deleted", liquid == 18 * 255, $"amount={liquid}");
			Remove(drill);
		}

		private static void Heads()
		{
			int[] floors = { 215, 230 };
			Drill wide = Arena(floors[0], "WideHead");
			Fill(303, floors[0] - 6, 5, 7, TileID.Dirt);
			Start(wide, 900);
			Check("wide head clears 5 rows", Solid(303, floors[0] - 4, 5, 5) == 0 && Solid(303, floors[0] - 6, 5, 2) == 10);
			Remove(wide);

			Drill slim = Arena(floors[1], "PrecisionHead");
			Fill(303, floors[1] - 3, 5, 4, TileID.Dirt);
			Start(slim, 900);
			Check("precision head clears 2 rows", Solid(303, floors[1] - 1, 5, 2) == 0 && Solid(303, floors[1] - 3, 5, 2) == 10);
			Remove(slim);

			Drill standard = Arena(245);
			Fill(304, 243, 1, 3, TileID.Ebonstone);
			Start(standard, 400);
			Check("standard head cannot cut ebonstone", standard.Status == DrillStatus.Blocked, $"{standard.Status}/{standard.Reason}");
			Remove(standard);
		}

		private static void Storage()
		{
			var storage = new DrillStorage();
			for (int i = 0; i < 250; i++) {
				storage.Add(new Item(ItemID.StoneBlock, 100));
			}

			Check("identical items merge past the stack limit", storage.Entries.Count == 1 && storage.Entries[0].Count == 25000);

			// Regression: saved forms once carried a timestamp, so drops seconds apart landed in separate slots.
			System.Threading.Thread.Sleep(1100);
			storage.Add(new Item(ItemID.StoneBlock, 1));
			Check("items arriving seconds apart still merge", storage.Entries.Count == 1 && storage.Entries[0].Count == 25001, $"entries={storage.Entries.Count}");
			storage.Withdraw(storage.Entries[0].Id, 1);

			var sharp = new Item(ItemID.CopperShortsword);
			sharp.Prefix(PrefixID.Legendary);
			storage.Add(sharp);
			storage.Add(new Item(ItemID.CopperShortsword));
			Check("different prefixes stay separate", storage.Entries.Count == 3);

			var weak = new Item(ModContent.ItemType<ChargedGem>(), 3);
			((ChargedGem)weak.ModItem).Charge = 1;
			var strong = new Item(ModContent.ItemType<ChargedGem>(), 4);
			((ChargedGem)strong.ModItem).Charge = 9;
			storage.Add(weak);
			storage.Add(strong);
			storage.Add(weak.Clone());
			Check("modded items with different data stay separate", storage.Entries.Count(e => e.Item.type == weak.type) == 2);
			Check("and identical ones merge", storage.Entries.Any(e => e.Item.type == weak.type && e.Count == 6));

			long total = storage.TotalCount;
			int stone = storage.Entries[0].Id;
			Item taken = storage.Withdraw(stone, int.MaxValue);
			Check("a withdrawal is at most one stack", taken.stack == taken.maxStack && taken.stack < 25000, $"stack={taken.stack} max={taken.maxStack}");
			Check("totals are conserved", storage.TotalCount + taken.stack == total);
			Check("withdrawing a missing entry gives nothing", storage.Withdraw(9999, 1) is null);
			Item gem = storage.Withdraw(storage.Entries.First(e => e.Item.type == weak.type && e.Count == 4).Id, 2);
			Check("modded data survives a withdrawal", ((ChargedGem)gem.ModItem).Charge == 9 && gem.stack == 2);

			DrillStorage copy = DrillStorage.Load(storage.Save());
			Check("save and load keeps every entry", copy.Entries.Count == storage.Entries.Count && copy.TotalCount == storage.TotalCount);
			Check("save and load keeps prefixes and data",
				copy.Entries.Any(e => e.Item.prefix == PrefixID.Legendary) &&
				copy.Entries.Any(e => e.Item.ModItem is ChargedGem { Charge: 9 }));

			Unloaded();

			var huge = new DrillStorage();
			for (int i = 0; i < 4000; i++) {
				var item = new Item(ModContent.ItemType<ChargedGem>());
				((ChargedGem)item.ModItem).Charge = i;
				huge.Add(item);
			}

			Check("thousands of distinct items are accepted", huge.Entries.Count == 4000);
			List<byte[]> chunks = huge.ToNetworkChunks();
			Check("large holds are split into packet-sized chunks", chunks.Count > 1 && chunks.All(c => c.Length < 60000), $"chunks={chunks.Count} largest={chunks.Max(c => c.Length)}");
			var received = chunks.SelectMany(c => DrillStorage.ReadNetworkChunk(new BinaryReader(new MemoryStream(c)))).ToList();
			Check("chunks rebuild the whole hold", received.Count == 4000 && ((ChargedGem)received[1234].Item.ModItem).Charge >= 0 && received.Sum(e => e.Count) == 4000);
		}

		/// <summary>Cargo from a mod that has since been disabled must come back unchanged when the mod does.</summary>
		private static void Unloaded()
		{
			static TagCompound Missing(string name, long count) => new TagCompound {
				["item"] = new TagCompound { ["mod"] = "AModThatIsNotHere", ["name"] = name, ["data"] = new TagCompound { ["charge"] = 5 } },
				["count"] = count,
			};

			var tag = new TagCompound { ["entries"] = new List<TagCompound> { Missing("Widget", 30), Missing("Gadget", 4) } };
			DrillStorage storage = DrillStorage.Load(tag);
			Check("keeps items of a missing mod", storage.Entries.Count == 2 && storage.TotalCount == 34, $"entries={storage.Entries.Count} total={storage.TotalCount}");

			// tModLoader saves a placeholder wrapped around the original.
			var saved = storage.Save().GetList<TagCompound>("entries").Select(e => (Original: e.GetCompound("item").GetCompound("data"), Count: e.GetLong("count"))).ToList();
			Check("and saves them back with their original names and data", saved.Count == 2
				&& saved[0].Original.GetString("mod") == "AModThatIsNotHere" && saved[0].Original.GetString("name") == "Widget"
				&& saved[0].Original.GetCompound("data").GetInt("charge") == 5 && saved[0].Count == 30
				&& saved[1].Original.GetString("name") == "Gadget" && saved[1].Count == 4);

			Check("can stream them to a client", storage.ToNetworkChunks().SelectMany(c => DrillStorage.ReadNetworkChunk(new BinaryReader(new MemoryStream(c)))).Count() == 2);

			// The same wrapper around an item whose mod is present stands in for re-enabling the mod.
			var gem = new Item(ModContent.ItemType<ChargedGem>());
			((ChargedGem)gem.ModItem).Charge = 42;
			var returned = new TagCompound { ["entries"] = new List<TagCompound> { new TagCompound {
				["item"] = new TagCompound { ["mod"] = "ModLoader", ["name"] = "UnloadedItem", ["data"] = ItemIO.Save(gem) },
				["count"] = 30L,
			} } };
			StorageEntry back = DrillStorage.Load(returned).Entries.FirstOrDefault();
			Check("and turns them back into the real item when the mod returns", back is { Item.ModItem: ChargedGem { Charge: 42 }, Count: 30 }, back?.Item.Name ?? "nothing");
		}

		private static void PickUpAndReplace()
		{
			const int floor = 260;
			Drill drill = Arena(floor);
			Fill(303, floor - 2, 4, 3, TileID.Stone);
			Start(drill, 700);
			Reach(drill);
			DrillActions.InstallHead(_player, drill.Id, "AutomatedDrill/WideHead", out _);
			long held = Cargo(drill).TotalCount;

			Reach(drill);
			string error = DrillActions.PickUp(_player, drill.Id, out DrillKey key);
			Check("pick up works", error is null && !DrillSystem.Drills.ContainsKey(drill.Id), error ?? "");
			Check("the item remembers cargo and head", key.CargoCount == held && key.HeadName == "AutomatedDrill/WideHead", $"{key.CargoCount}/{held} {key.HeadName}");
			Check("stored drills can be recovered", DrillActions.StoredKeys().Any(k => k.Id == key.Id));

			Clear(330, floor - 6, 12, 8);
			Stand(334, floor);
			DrillKey elsewhere = key;
			elsewhere.WorldId = Guid.NewGuid();
			Check("cargo cannot be carried into another world", DrillActions.Deploy(_player, elsewhere, 334, floor, 1, out _) == "OtherWorld");
			Fill(334, floor, 1, 1, TileID.Stone);
			Check("cannot be placed inside blocks", DrillActions.Deploy(_player, key, 334, floor, 1, out _) == "NoRoom");
			Clear(334, floor, 1, 1);
			error = DrillActions.Deploy(_player, key, 334, floor, -1, out Drill again);
			Check("replacing restores the cargo", error is null && Cargo(again).TotalCount == held && again.CargoCount == held, error ?? "");
			Check("a copied item cannot duplicate the drill", DrillActions.Deploy(_player, key, 338, floor, 1, out _) == "AlreadyDeployed");

			Reach(again);
			DrillActions.Withdraw(_player, again.Id, Cargo(again).Entries[0].Id, 5, out Item five);
			Check("withdraw returns the requested amount", five is { stack: 5 } && again.CargoCount == held - 5);
			var all = new List<Item>();
			Reach(again);
			DrillActions.TakeStacks(_player, again.Id, 40, all);
			Check("take all empties the hold exactly", Cargo(again).IsEmpty && all.Sum(i => i.stack) == held - 5);
			Reach(again);
			DrillActions.PickUp(_player, again.Id, out DrillKey empty);
			Check("an emptied drill reports no cargo and is not offered for recovery",
				empty.CargoCount == 0 && !DrillActions.StoredKeys().Any(k => k.Id == empty.Id));
			OldCopies(floor);
		}

		/// <summary>/drill recover can leave two items for one drill; the older one must not bring back a swapped-out head.</summary>
		private static void OldCopies(int floor)
		{
			Clear(330, floor - 6, 12, 8);
			Stand(334, floor);
			var fresh = new DrillKey { Id = Guid.NewGuid(), HeadName = "AutomatedDrill/AdvancedHead" };
			DrillActions.Deploy(_player, fresh, 334, floor, 1, out Drill drill);
			Cargo(drill).Add(new Item(ItemID.GoldOre, 5));
			Reach(drill);
			DrillActions.PickUp(_player, drill.Id, out DrillKey original);
			DrillKey copy = DrillActions.StoredKeys().First(k => k.Id == fresh.Id);

			Stand(334, floor);
			DrillActions.Deploy(_player, original, 334, floor, 1, out drill);
			Reach(drill);
			DrillActions.InstallHead(_player, drill.Id, "AutomatedDrill/StandardHead", out _);
			Reach(drill);
			DrillActions.PickUp(_player, drill.Id, out DrillKey current);

			Stand(334, floor);
			DrillActions.Deploy(_player, copy, 334, floor, 1, out drill);
			Check("an old copy of the item cannot bring back a swapped-out head", drill is not null && drill.Head is StandardHead, drill?.HeadName ?? "not placed");
			Reach(drill);
			DrillActions.PickUp(_player, drill.Id, out _);

			// An emptied drill item may move to another world, change heads there, and come back.
			current.Generation += 2;
			current.HeadName = "AutomatedDrill/WideHead";
			Stand(334, floor);
			DrillActions.Deploy(_player, current, 334, floor, 1, out drill);
			Check("a newer item still decides its own head", drill is not null && drill.Head is WideHead, drill?.HeadName ?? "not placed");
			Remove(drill);
		}

		private static void MultipleDrills()
		{
			const int floor = 280;
			Drill left = Arena(floor);
			Stand(331, floor);
			DrillActions.Deploy(_player, new DrillKey { Id = Guid.NewGuid() }, 331, floor, -1, out Drill right);
			Check("a second drill can be placed", right is not null);
			Check("drills cannot overlap", DrillActions.Deploy(_player, new DrillKey { Id = Guid.NewGuid() }, 331, floor, 1, out _) == "DrillThere");
			Fill(304, floor - 2, 3, 3, TileID.Dirt);
			Fill(324, floor - 2, 3, 3, TileID.Stone);
			Start(left, 1);
			Start(right, 0);
			bool overlapped = false;
			for (int i = 0; i < 1500; i++) {
				Tick(1);
				overlapped |= left.BodyTiles.Intersects(right.BodyTiles);
			}

			Check("facing drills stop instead of overlapping", !overlapped
				&& (left.Reason == BlockReason.DrillInTheWay || right.Reason == BlockReason.DrillInTheWay), $"{left.Left}-{right.Left} {left.Reason}/{right.Reason}");
			Check("each drill keeps its own cargo", Stored(left, ItemID.DirtBlock) == 9 && Stored(right, ItemID.StoneBlock) == 9 && Stored(left, ItemID.StoneBlock) == 0);
			Remove(left);
			Remove(right);

			var many = Enumerable.Range(0, 8).Select(i => Arena(300 + i * 14)).ToList();
			foreach ((Drill drill, int i) in many.Select((d, i) => (d, i))) {
				Fill(305, 298 + i * 14, 6, 3, TileID.Dirt);
				Start(drill, 0);
			}

			// Long enough to clear the walls, short enough to stay inside the emptied strips.
			Tick(600);
			Check("eight drills work at once", many.All(d => Stored(d, ItemID.DirtBlock) == 18), string.Join(",", many.Select(d => Stored(d, ItemID.DirtBlock))));
			many.ForEach(Remove);
		}

		private static void Recipes()
		{
			int[] ours = {
				ModContent.ItemType<DrillItem>(), ModContent.ItemType<StandardHead>(), ModContent.ItemType<WideHead>(),
				ModContent.ItemType<PrecisionHead>(), ModContent.ItemType<AdvancedHead>(),
			};
			foreach (int type in ours) {
				var recipes = Main.recipe.Where(r => r is not null && r.createItem.type == type).ToList();
				string name = ModContent.GetModItem(type).Name;
				Check($"{name} has one recipe from vanilla materials at a vanilla station",
					recipes.Count == 1 && recipes[0].requiredItem.All(i => i.type < ItemID.Count) && recipes[0].requiredTile.All(t => t < TileID.Count),
					recipes.Count == 1 ? string.Join(" + ", recipes[0].requiredItem.Select(i => $"{i.stack} {ItemID.Search.GetName(i.type)}")) : $"recipes={recipes.Count}");
			}
		}

		private static void Serialisation()
		{
			var item = new Item(ModContent.ItemType<DrillItem>());
			var key = new DrillKey { Id = Guid.NewGuid(), WorldId = Guid.NewGuid(), CargoCount = 123456789L, HeadName = "AutomatedDrill/WideHead", Generation = 7 };
			((DrillItem)item.ModItem).Key = key;

			Item loaded = Terraria.ModLoader.IO.ItemIO.Load(Terraria.ModLoader.IO.ItemIO.Save(item));
			DrillKey saved = ((DrillItem)loaded.ModItem).Key;
			Check("the drill item survives saving", saved.Id == key.Id && saved.WorldId == key.WorldId && saved.CargoCount == key.CargoCount && saved.HeadName == key.HeadName && saved.Generation == 7);

			using var stream = new MemoryStream();
			Terraria.ModLoader.IO.ItemIO.Send(item, new BinaryWriter(stream));
			stream.Position = 0;
			DrillKey sent = ((DrillItem)Terraria.ModLoader.IO.ItemIO.Receive(new BinaryReader(stream)).ModItem).Key;
			Check("the drill item survives the network", sent.Id == key.Id && sent.CargoCount == key.CargoCount && sent.HeadName == key.HeadName && sent.Generation == 7);
			Check("cloning the item keeps its key", ((DrillItem)item.Clone().ModItem).Key.Id == key.Id);
		}

		// ------------------------------------------------------------------ persistence across restarts

		private const int SaveFloor = 120;

		private static void PrepareSave()
		{
			DrillSystem.Drills.Clear();
			DrillSystem.Records.Clear();

			Drill placed = Arena(SaveFloor);
			Fill(303, SaveFloor - 2, 5, 3, ModContent.TileType<SoftOreTile>());
			Start(placed, 900);
			var gem = new Item(ModContent.ItemType<ChargedGem>(), 7);
			((ChargedGem)gem.ModItem).Charge = 42;
			Cargo(placed).Add(gem);

			Drill carried = Arena(SaveFloor + 20);
			Cargo(carried).Add(new Item(ItemID.GoldOre, 9999));
			Cargo(carried).Add(new Item(ItemID.GoldOre, 9999));
			Reach(carried);
			DrillActions.PickUp(_player, carried.Id, out _);

			WorldFile.SaveWorld();
			Check("prepared a placed drill and a carried one", DrillSystem.Drills.Count == 1 && DrillSystem.Records.Count == 2);
		}

		private static void VerifyLoad()
		{
			Check("the placed drill is back", DrillSystem.Drills.Count == 1);
			Drill drill = DrillSystem.Drills.Values.FirstOrDefault();
			Check("where and how it was left", drill is { Active: true, Floor: SaveFloor, Direction: 1 } && drill.Left > 303, drill is null ? "" : $"left={drill.Left}");
			Check("with its cargo", drill is not null && Stored(drill, ModContent.ItemType<SoftOreItem>()) == 15);
			Check("and modded item data", drill is not null && Cargo(drill).Entries.Any(e => e.Item.ModItem is ChargedGem { Charge: 42 } && e.Count == 7));
			DrillKey stored = DrillActions.StoredKeys().FirstOrDefault();
			Check("a carried drill's cargo is kept too", stored.CargoCount == 19998, $"count={stored.CargoCount}");
		}
	}
}
