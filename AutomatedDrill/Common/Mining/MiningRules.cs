using System;
using System.Collections.Generic;
using System.Reflection;
using AutomatedDrill.Common.Drills;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ObjectData;

namespace AutomatedDrill.Common.Mining
{
	public enum TileVerdict
	{
		/// <summary>Empty, or something the drill floats past.</summary>
		Ignore,
		Mine,
		/// <summary>A solid tile the drill may not break, so it has to stop.</summary>
		Obstacle,
	}

	/// <summary>
	/// Decides what a drill may break. It asks the game the same questions a player's pickaxe does, so vanilla
	/// pick power requirements and modded MinPick / MineResist / CanKillTile hooks apply without block lists.
	/// </summary>
	public sealed class MiningRules : ModSystem
	{
		private delegate int PickDamageMethod(Player player, int x, int y, int pickPower, int hitBufferIndex, Tile target);

		private static PickDamageMethod _pickDamage;
		private static Player _probe;
		private static readonly HashSet<int> Protected = new();

		public static void AddProtectedTile(int type) => Protected.Add(type);

		public override void PostSetupContent()
		{
			MethodInfo method = typeof(Player).GetMethod("GetPickaxeDamage", BindingFlags.Instance | BindingFlags.NonPublic);
			_pickDamage = method?.CreateDelegate<PickDamageMethod>()
				?? throw new MissingMethodException("Player.GetPickaxeDamage was not found; tModLoader has changed.");

			// Breaking these summons a boss. Nobody wants an unattended machine doing that.
			Protected.Add(TileID.PlanteraBulb);
			Protected.Add(TileID.Larva);
		}

		public override void Unload()
		{
			_pickDamage = null;
			_probe = null;
			Protected.Clear();
		}

		public static TileVerdict Evaluate(int x, int y, int pickPower, out int damage, out BlockReason reason)
		{
			damage = 0;
			reason = BlockReason.None;

			Tile tile = Main.tile[x, y];
			if (!tile.HasTile || tile.IsActuated) {
				return TileVerdict.Ignore;
			}

			int type = tile.TileType;
			bool solid = Main.tileSolid[type] && !Main.tileSolidTop[type];

			if (IsProtected(x, y, type)) {
				reason = BlockReason.Protected;
				return solid ? TileVerdict.Obstacle : TileVerdict.Ignore;
			}

			// Trees need an axe and altars a hammer. The drill only carries a pick.
			if (Main.tileAxe[type] || Main.tileHammer[type]) {
				reason = BlockReason.Unbreakable;
				return solid ? TileVerdict.Obstacle : TileVerdict.Ignore;
			}

			_probe ??= new Player();
			damage = _pickDamage(_probe, x, y, pickPower, 0, tile);
			if (damage <= 0 || !WorldGen.CanKillTile(x, y)) {
				// If a far stronger pick would manage it, say so instead of calling it unbreakable.
				reason = _pickDamage(_probe, x, y, 250, 0, tile) > 0 && WorldGen.CanKillTile(x, y) ? BlockReason.NeedsPower : BlockReason.Unbreakable;
				damage = 0;
				return solid ? TileVerdict.Obstacle : TileVerdict.Ignore;
			}

			return TileVerdict.Mine;
		}

		private static bool IsSign(int x, int y) => Main.tile[x, y].HasTile && Main.tileSign[Main.tile[x, y].TileType];

		private static bool IsHangingSign(int x, int y) => IsSign(x, y) && Main.tile[x, y].TileType != TileID.Tombstones;

		private static bool IsProtected(int x, int y, int type)
		{
			if (Protected.Contains(type) || Main.tileContainer[type] || TileID.Sets.BasicChest[type] || TileID.Sets.BasicDresser[type]) {
				return true;
			}

			// Signs and gravestones carry text, and dropping one loses it: spare them and whatever holds them up.
			// Gravestones only ever stand on the ground; signs can also hang from a ceiling or a side.
			if (Main.tileSign[type] || IsSign(x, y - 1) || IsHangingSign(x, y + 1) || IsHangingSign(x - 1, y) || IsHangingSign(x + 1, y)) {
				return true;
			}

			// Anything with stored state (item frames, mannequins, modded machines) is left alone.
			if (TileEntity.ByPosition.ContainsKey(new Point16(x, y))) {
				return true;
			}

			return TileObjectData.GetTileData(Main.tile[x, y]) is not null && TileEntity.ByPosition.ContainsKey(TileObjectData.TopLeft(x, y));
		}
	}
}
