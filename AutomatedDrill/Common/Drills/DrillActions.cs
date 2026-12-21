using System;
using System.Collections.Generic;
using System.Linq;
using AutomatedDrill.Common.Net;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;
using Terraria;

namespace AutomatedDrill.Common.Drills
{
	/// <summary>
	/// Everything a player can ask of a drill, checked and carried out where the world is owned (server or single
	/// player). A failed request returns a localization key suffix under "Mods.AutomatedDrill.Messages".
	/// </summary>
	public static class DrillActions
	{
		/// <summary>How close a player must be to place a drill or open its window, in pixels.</summary>
		public const float Reach = 16 * 14;

		/// <summary>
		/// How far the drill may wander while its window stays usable. A working drill moves away from you, so this
		/// is much longer than <see cref="Reach"/>: roughly as long as it stays on screen.
		/// </summary>
		public const float ControlRange = 16 * 48;

		public static Guid WorldId => Main.ActiveWorldFileData.UniqueId;

		public static bool InReach(Player player, Vector2 target, float range = Reach) =>
			player.active && !player.dead && Vector2.Distance(player.Center, target) <= range;

		/// <summary>Whether a drill body fits with its bottom middle on the given tile.</summary>
		public static string CheckPlacement(int tileX, int tileY)
		{
			Rectangle area = Drill.AreaAt(tileX - 1, tileY);
			if (area.Left < 45 || area.Right > Main.maxTilesX - 45 || area.Top < 45 || area.Bottom > Main.maxTilesY - 45) {
				return "OutOfBounds";
			}

			for (int x = area.Left; x < area.Right; x++) {
				for (int y = area.Top; y < area.Bottom; y++) {
					Tile tile = Main.tile[x, y];
					if (tile.HasTile && !tile.IsActuated && Main.tileSolid[tile.TileType] && !Main.tileSolidTop[tile.TileType]) {
						return "NoRoom";
					}
				}
			}

			return DrillSystem.AnyDrillOverlaps(area, Guid.Empty) ? "DrillThere" : null;
		}

		public static string Deploy(Player player, DrillKey key, int tileX, int tileY, int direction, out Drill drill)
		{
			drill = null;
			if (key.Id == Guid.Empty) {
				return "NoRoom";
			}

			if (DrillSystem.Drills.ContainsKey(key.Id)) {
				return "AlreadyDeployed";
			}

			if (!InReach(player, new Vector2(tileX * 16 + 8, tileY * 16 + 8))) {
				return "TooFar";
			}

			// Cargo never travels between worlds, so refuse rather than hide it.
			if (key.CargoCount > 0 && key.WorldId != WorldId) {
				return "OtherWorld";
			}

			string error = CheckPlacement(tileX, tileY);
			if (error is not null) {
				return error;
			}

			CargoRecord record = DrillSystem.RecordFor(key.Id);
			// The item says which head it carries, unless it is an old copy (from /drill recover, say). Letting an
			// old copy restore a head that has since been swapped out would mint spare heads.
			string head = key.Generation < record.Generation ? record.HeadName : key.HeadName;
			record.Generation = Math.Max(record.Generation, key.Generation);
			record.HeadName = MiningHeadItem.Resolve(head).FullName;
			record.Owner = player.name;
			drill = new Drill {
				Id = key.Id,
				Left = tileX - 1,
				Floor = tileY,
				Direction = direction < 0 ? -1 : 1,
				HeadName = record.HeadName,
				CargoCount = record.Storage.TotalCount,
			};
			DrillSystem.Drills[drill.Id] = drill;
			DrillNet.SendState(drill);
			return null;
		}

		private static string Find(Player player, Guid id, out Drill drill)
		{
			if (!DrillSystem.Drills.TryGetValue(id, out drill)) {
				return "Gone";
			}

			return InReach(player, drill.Center, ControlRange) ? null : "TooFar";
		}

		public static string SetActive(Player player, Guid id, bool active)
		{
			string error = Find(player, id, out Drill drill);
			if (error is not null) {
				return error;
			}

			drill.Active = active;
			drill.Stop(DrillStatus.Off);
			DrillNet.SendState(drill);
			return null;
		}

		public static string TurnAround(Player player, Guid id)
		{
			string error = Find(player, id, out Drill drill);
			if (error is not null) {
				return error;
			}

			drill.Direction = -drill.Direction;
			drill.Stop(DrillStatus.Off);
			DrillNet.SendState(drill);
			return null;
		}

		public static string PickUp(Player player, Guid id, out DrillKey key)
		{
			key = default;
			string error = Find(player, id, out Drill drill);
			if (error is not null) {
				return error;
			}

			CargoRecord record = DrillSystem.RecordFor(id);
			record.HeadName = drill.HeadName;
			record.Owner = player.name;
			record.Generation++;
			key = KeyFor(id, record);
			DrillSystem.Drills.Remove(id);
			DrillNet.SendRemoved(id);
			return null;
		}

		private static DrillKey KeyFor(Guid id, CargoRecord record) => new DrillKey {
			Id = id,
			WorldId = WorldId,
			CargoCount = record.Storage.TotalCount,
			HeadName = record.HeadName,
			Generation = record.Generation,
		};

		public static string InstallHead(Player player, Guid id, string headName, out string removedHead)
		{
			removedHead = null;
			string error = Find(player, id, out Drill drill);
			if (error is not null) {
				return error;
			}

			MiningHeadItem head = MiningHeadItem.Resolve(headName);
			if (head.FullName != headName) {
				return "UnknownHead";
			}

			if (drill.HeadName == head.FullName) {
				return "SameHead";
			}

			removedHead = drill.Head.FullName;
			drill.HeadName = head.FullName;
			DrillSystem.RecordFor(id).HeadName = head.FullName;
			drill.Stop(DrillStatus.Off);
			DrillNet.SendState(drill);
			return null;
		}

		public static string Withdraw(Player player, Guid id, int entryId, int amount, out Item item)
		{
			item = null;
			string error = Find(player, id, out Drill drill);
			if (error is not null) {
				return error;
			}

			CargoRecord record = DrillSystem.RecordFor(id);
			item = record.Storage.Withdraw(entryId, amount);
			drill.CargoCount = record.Storage.TotalCount;
			DrillNet.SendState(drill);
			return null;
		}

		/// <summary>Removes up to <paramref name="maxStacks"/> full stacks.</summary>
		public static string TakeStacks(Player player, Guid id, int maxStacks, List<Item> into)
		{
			string error = Find(player, id, out Drill drill);
			if (error is not null) {
				return error;
			}

			CargoRecord record = DrillSystem.RecordFor(id);
			maxStacks = Math.Clamp(maxStacks, 0, 100);
			while (into.Count < maxStacks && !record.Storage.IsEmpty) {
				into.Add(record.Storage.Withdraw(record.Storage.Entries[0].Id, int.MaxValue));
			}

			drill.CargoCount = record.Storage.TotalCount;
			DrillNet.SendState(drill);
			return null;
		}

		/// <summary>Keys for every picked up drill in this world that still holds cargo.</summary>
		public static List<DrillKey> StoredKeys() => DrillSystem.Records
			.Where(pair => !DrillSystem.Drills.ContainsKey(pair.Key) && !pair.Value.Storage.IsEmpty)
			.Select(pair => KeyFor(pair.Key, pair.Value))
			.ToList();
	}
}
