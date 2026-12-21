using System;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Utilities;

namespace AutomatedDrillTests
{
	/// <summary>
	/// Builds the scene the scripts play in: a small cavern inside solid rock, with ores, gems and pockets of water
	/// and lava ahead. Everyone derives the same layout from the world size, so server and clients agree.
	/// </summary>
	public static class Stage
	{
		public static int Floor => (int)Main.rockLayer + 60;

		/// <summary>Tile column where the chamber's right wall (the rock face) begins.</summary>
		public static int Face => Main.maxTilesX / 2 + 320;

		public static Vector2 PlayerStart => new Vector2((Face - 9) * 16, (Floor - 2) * 16);

		private static void Place(int x, int y, int type)
		{
			Tile tile = Main.tile[x, y];
			tile.ClearEverything();
			tile.HasTile = true;
			tile.TileType = (ushort)type;
		}

		private static void Blob(UnifiedRandom random, int x, int y, int type, int size)
		{
			for (int i = 0; i < size; i++) {
				if (Main.tile[x, y].HasTile) {
					Place(x, y, type);
				}

				x += random.Next(-1, 2);
				y += random.Next(-1, 2);
			}
		}

		public static void Build()
		{
			var random = new UnifiedRandom(2026);
			int floor = Floor;
			int left = Face - 16;
			int right = Face + 70;

			for (int x = left - 30; x < right; x++) {
				for (int y = floor - 34; y < floor + 30; y++) {
					Place(x, y, random.Next(14) == 0 ? TileID.ClayBlock : y > floor + 2 || random.Next(9) > 0 ? TileID.Stone : TileID.Dirt);
					Main.tile[x, y].WallType = WallID.Stone;
				}
			}

			int[] ores = { TileID.Copper, TileID.Iron, TileID.Silver, TileID.Gold, TileID.Iron, TileID.Gold, TileID.Amethyst, TileID.Sapphire, TileID.Ruby, TileID.Emerald };
			for (int i = 0; i < 150; i++) {
				Blob(random, random.Next(Face + 1, right - 3), random.Next(floor - 8, floor + 8), ores[i % ores.Length], random.Next(3, 10));
			}

			// Make sure ore sits right in the drill's path, so the first seconds are interesting.
			for (int i = 0; i < 14; i++) {
				Blob(random, Face + 2 + i * 4, floor - random.Next(0, 3), ores[i % ores.Length], 6);
			}

			// The chamber the drill starts in.
			for (int x = left; x < Face; x++) {
				for (int y = floor - 6; y <= floor; y++) {
					Tile tile = Main.tile[x, y];
					tile.HasTile = false;
				}
			}

			// Water above the path, lava below it: both spill into the tunnel once it is opened.
			Pool(Face + 14, floor - 6, 4, 3, LiquidID.Water);
			Pool(Face + 26, floor - 6, 4, 3, LiquidID.Lava);

			// Small alcoves with torches along the route light the tunnel as it opens up.
			for (int x = Face + 3; x < right - 4; x += 7) {
				Tile alcove = Main.tile[x, floor - 4];
				alcove.ClearTile();
				alcove.LiquidAmount = 0;
			}

			WorldGen.RangeFrame(left - 31, floor - 35, right + 1, floor + 31);
			for (int x = left + 1; x < Face; x += 5) {
				WorldGen.PlaceTile(x, floor - 4, TileID.Torches, mute: true, forced: true);
			}

			for (int x = Face + 3; x < right - 4; x += 7) {
				WorldGen.PlaceTile(x, floor - 4, TileID.Torches, mute: true, forced: true);
			}
		}

		private static void Pool(int x, int y, int width, int height, int liquid)
		{
			for (int i = x; i < x + width; i++) {
				for (int j = y; j < y + height; j++) {
					Tile tile = Main.tile[i, j];
					tile.HasTile = false;
					tile.LiquidType = liquid;
					tile.LiquidAmount = 255;
				}
			}
		}
	}
}
