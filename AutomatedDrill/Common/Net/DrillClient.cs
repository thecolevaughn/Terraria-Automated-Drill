using System;
using System.Collections.Generic;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Storage;
using AutomatedDrill.Content.Items;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace AutomatedDrill.Common.Net
{
	/// <summary>
	/// What the local player can do. In single player a request runs straight away; on a multiplayer client it
	/// goes to the server and the answer arrives through the same On... methods.
	/// </summary>
	public static class DrillClient
	{
		private static bool Remote => Main.netMode == NetmodeID.MultiplayerClient;

		private static Player Me => Main.LocalPlayer;

		// Deploy requests awaiting an answer, so a held mouse button does not send dozens.
		private static readonly Dictionary<Guid, uint> PendingDeploys = new();

		private static Guid _mirrorId;
		private static List<StorageEntry> _mirror = new();

		public static void Reset()
		{
			PendingDeploys.Clear();
			_mirrorId = Guid.Empty;
			_mirror = new List<StorageEntry>();
		}

		public static void ShowError(string error)
		{
			if (error is not null) {
				Main.NewText(Language.GetTextValue("Mods.AutomatedDrill.Messages." + error), new Color(255, 170, 90));
			}
		}

		public static void Deploy(DrillItem item, int tileX, int tileY)
		{
			if (item.Key.Id == Guid.Empty) {
				DrillKey fresh = item.Key;
				fresh.Id = Guid.NewGuid();
				item.Key = fresh;
			}

			int direction = Me.direction;
			if (!Remote) {
				string error = DrillActions.Deploy(Me, item.Key, tileX, tileY, direction, out _);
				if (error is null) {
					OnDeployed(item.Key.Id);
				}
				else {
					ShowError(error);
				}

				return;
			}

			if (PendingDeploys.TryGetValue(item.Key.Id, out uint sent) && Main.GameUpdateCount - sent < 120) {
				return;
			}

			PendingDeploys[item.Key.Id] = Main.GameUpdateCount;
			DrillNet.RequestDeploy(item.Key, tileX, tileY, direction);
		}

		/// <summary>The drill now stands in the world, so the item that placed it goes away.</summary>
		public static void OnDeployed(Guid id)
		{
			PendingDeploys.Remove(id);
			Consume(Main.mouseItem);
			foreach (Item item in Me.inventory) {
				Consume(item);
			}

			void Consume(Item item)
			{
				if (item?.ModItem is DrillItem drill && drill.Key.Id == id) {
					item.TurnToAir();
				}
			}
		}

		public static void SetActive(Guid id, bool active)
		{
			if (Remote) {
				DrillNet.RequestSetActive(id, active);
			}
			else {
				ShowError(DrillActions.SetActive(Me, id, active));
			}
		}

		public static void TurnAround(Guid id)
		{
			if (Remote) {
				DrillNet.Request(PacketType.TurnAround, id);
			}
			else {
				ShowError(DrillActions.TurnAround(Me, id));
			}
		}

		public static void PickUp(Guid id)
		{
			if (Remote) {
				DrillNet.Request(PacketType.PickUp, id);
				return;
			}

			string error = DrillActions.PickUp(Me, id, out DrillKey key);
			if (error is null) {
				GiveDrill(key);
			}
			else {
				ShowError(error);
			}
		}

		public static void GiveDrill(DrillKey key)
		{
			var item = new Item(ModContent.ItemType<DrillItem>());
			((DrillItem)item.ModItem).Key = key;
			GiveItem(item, false);
		}

		/// <summary>Fits the head held on the cursor. It leaves the cursor at once and returns if refused.</summary>
		public static void InstallHeadFromCursor(Guid id)
		{
			if (Main.mouseItem.ModItem is not MiningHeadItem head || !DrillSystem.Drills.TryGetValue(id, out Drill drill)) {
				return;
			}

			if (drill.Head.FullName == head.FullName) {
				ShowError("SameHead");
				return;
			}

			string wanted = head.FullName;
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();
			if (Remote) {
				DrillNet.RequestInstallHead(id, wanted);
			}
			else {
				string error = DrillActions.InstallHead(Me, id, wanted, out string removed);
				OnHeadResult(error, wanted, removed);
			}
		}

		public static void OnHeadResult(string error, string wanted, string removed)
		{
			ShowError(error);
			string giveBack = error is null ? removed : wanted;
			if (!string.IsNullOrEmpty(giveBack)) {
				GiveItem(new Item(MiningHeadItem.Resolve(giveBack).Type), true);
			}
		}

		public static void Withdraw(Guid id, int entryId, int amount, bool toCursor)
		{
			if (Remote) {
				DrillNet.RequestWithdraw(id, entryId, amount, toCursor);
				return;
			}

			ShowError(DrillActions.Withdraw(Me, id, entryId, amount, out Item item));
			if (item is not null) {
				GiveItem(item, toCursor);
			}
		}

		/// <summary>Moves as many stacks to the inventory as there are free slots.</summary>
		public static void TakeAll(Guid id)
		{
			int free = 0;
			for (int slot = 0; slot < 50; slot++) {
				if (Me.inventory[slot].IsAir) {
					free++;
				}
			}

			if (free == 0) {
				ShowError("InventoryFull");
				return;
			}

			if (Remote) {
				DrillNet.RequestTakeStacks(id, free);
				return;
			}

			var items = new List<Item>();
			ShowError(DrillActions.TakeStacks(Me, id, free, items));
			foreach (Item item in items) {
				GiveItem(item, false);
			}
		}

		public static void GiveItem(Item item, bool toCursor)
		{
			if (item is null || item.IsAir) {
				return;
			}

			if (toCursor && Main.playerInventory) {
				if (Main.mouseItem.IsAir) {
					Main.mouseItem = item;
					return;
				}

				if (Main.mouseItem.type == item.type && Main.mouseItem.stack + item.stack <= Main.mouseItem.maxStack
					&& ItemLoader.TryStackItems(Main.mouseItem, item, out _) && item.stack <= 0) {
					return;
				}
			}

			Item left = Me.GetItem(Me.whoAmI, item, GetItemSettings.InventoryUIToInventorySettings);
			if (!left.IsAir) {
				Me.QuickSpawnItem(Me.GetSource_Misc("AutomatedDrill"), left, left.stack);
			}
		}

		// ------------------------------------------------------------------ cargo window

		public static void OpenStorage(Guid id)
		{
			if (_mirrorId != id) {
				_mirrorId = id;
				_mirror = new List<StorageEntry>();
			}

			if (Remote) {
				DrillNet.Request(PacketType.OpenStorage, id);
			}
		}

		public static void CloseStorage(Guid id)
		{
			if (Remote) {
				DrillNet.Request(PacketType.CloseStorage, id);
			}
		}

		public static void OnStorage(Guid id, List<StorageEntry> entries)
		{
			if (id == _mirrorId) {
				_mirror = entries;
			}
		}

		public static IReadOnlyList<StorageEntry> Contents(Guid id)
		{
			if (!Remote) {
				return DrillSystem.Records.TryGetValue(id, out CargoRecord record) ? record.Storage.Entries : Array.Empty<StorageEntry>();
			}

			return id == _mirrorId ? _mirror : Array.Empty<StorageEntry>();
		}
	}
}
