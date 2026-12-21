using System;
using System.Collections.Generic;
using AutomatedDrill.Common.Storage;
using Terraria;
using Terraria.DataStructures;
using Terraria.ID;
using Terraria.ModLoader;

namespace AutomatedDrill.Common.Mining
{
	/// <summary>
	/// Moves whatever the world drops while the drill breaks a tile straight into the cargo hold. Hooking item
	/// spawning covers vanilla drops, modded drops and chain reactions (a torch falling off, a tree losing support).
	/// </summary>
	public sealed class DropCapture : GlobalItem
	{
		private static List<Item> _captured;

		public override void OnSpawn(Item item, IEntitySource source) => _captured?.Add(item);

		public static void Collect(Action breakTiles, DrillStorage storage)
		{
			var captured = new List<Item>();
			_captured = captured;
			try {
				breakTiles();
			}
			finally {
				_captured = null;
			}

			// Read the items only now: some mods add data to a drop after spawning it.
			foreach (Item item in captured) {
				if (item.IsAir || !item.active || ItemID.Sets.IsAPickup[item.type]) {
					continue; // Hearts and mana stars stay in the world.
				}

				storage.Add(item);
				int index = Array.IndexOf(Main.item, item);
				item.TurnToAir();
				item.active = false;
				if (index >= 0 && Main.netMode == NetmodeID.Server) {
					NetMessage.SendData(MessageID.SyncItem, -1, -1, null, index);
				}
			}
		}
	}
}
