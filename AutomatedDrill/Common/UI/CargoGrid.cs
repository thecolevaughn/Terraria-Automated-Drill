using System;
using System.Collections.Generic;
using System.Linq;
using AutomatedDrill.Common.Net;
using AutomatedDrill.Common.Storage;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.UI;

namespace AutomatedDrill.Common.UI
{
	public enum CargoSort
	{
		Kind,
		Name,
		Count,
	}

	/// <summary>
	/// The cargo slots. Only the visible rows are drawn, so a hold with thousands of different items costs no more
	/// to show than a small one.
	/// </summary>
	public sealed class CargoGrid : UIElement
	{
		public const int Columns = 10;
		public const int VisibleRows = 5;
		public const float SlotSize = 44f;
		private const float SlotScale = 0.8f;

		private static CargoSort _sortChoice = CargoSort.Kind;

		private readonly DrillUIState _owner;
		private readonly UIScrollbar _scrollbar;
		private List<StorageEntry> _sorted = new();
		private long _signature = -1;

		public CargoGrid(DrillUIState owner, UIScrollbar scrollbar)
		{
			_owner = owner;
			_scrollbar = scrollbar;
			Width.Set(Columns * SlotSize, 0f);
			Height.Set(VisibleRows * SlotSize, 0f);
		}

		public CargoSort Sort => _sortChoice;

		public int EntryCount => _sorted.Count;

		public void Reset()
		{
			_signature = -1;
			_sorted = new List<StorageEntry>();
			_scrollbar.ViewPosition = 0f;
		}

		public void CycleSort()
		{
			_sortChoice = (CargoSort)(((int)_sortChoice + 1) % 3);
			_signature = -1;
		}

		/// <summary>Ores first, then blocks, materials, consumables, gear and the rest.</summary>
		private static int Kind(Item item)
		{
			if (item.createTile >= TileID.Dirt && TileID.Sets.Ore[item.createTile]) {
				return 0;
			}

			if (item.createTile >= TileID.Dirt || item.createWall > 0) {
				return 1;
			}

			if (item.material) {
				return 2;
			}

			if (item.consumable) {
				return 3;
			}

			return item.damage > 0 || item.defense > 0 || item.accessory ? 4 : 5;
		}

		private void Refresh()
		{
			IReadOnlyList<StorageEntry> contents = DrillClient.Contents(_owner.DrillId);
			long signature = contents.Count;
			foreach (StorageEntry entry in contents) {
				signature = unchecked(signature * 31 + entry.Id * 1000003L + entry.Count);
			}

			if (signature == _signature) {
				return;
			}

			_signature = signature;
			IEnumerable<StorageEntry> ordered = _sortChoice switch {
				CargoSort.Name => contents.OrderBy(entry => entry.Item.Name, StringComparer.CurrentCultureIgnoreCase),
				CargoSort.Count => contents.OrderByDescending(entry => entry.Count).ThenBy(entry => entry.Item.type),
				_ => contents.OrderBy(entry => Kind(entry.Item)).ThenBy(entry => entry.Item.type),
			};
			_sorted = ordered.ToList();
		}

		private int TotalRows => Math.Max(VisibleRows, (_sorted.Count + Columns - 1) / Columns);

		private int FirstRow => (int)Math.Round(_scrollbar.ViewPosition);

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			Refresh();
			_scrollbar.SetView(VisibleRows, TotalRows);
		}

		private StorageEntry EntryAt(Vector2 mouse)
		{
			CalculatedStyle area = GetDimensions();
			int column = (int)((mouse.X - area.X) / SlotSize);
			int row = (int)((mouse.Y - area.Y) / SlotSize);
			if (column < 0 || column >= Columns || row < 0 || row >= VisibleRows) {
				return null;
			}

			int index = (FirstRow + row) * Columns + column;
			return index >= 0 && index < _sorted.Count ? _sorted[index] : null;
		}

		/// <summary>Left click takes a stack, right click one item, shift sends the stack to the inventory.</summary>
		private void Take(Vector2 mouse, bool single)
		{
			StorageEntry entry = EntryAt(mouse);
			if (entry is null) {
				return;
			}

			bool toInventory = Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.LeftShift)
				|| Main.keyState.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.RightShift);

			// A second click on a different item would otherwise swap what the cursor holds.
			if (!toInventory && !Main.mouseItem.IsAir && Main.mouseItem.type != entry.Item.type) {
				return;
			}

			SoundEngine.PlaySound(SoundID.Grab);
			DrillClient.Withdraw(_owner.DrillId, entry.Id, single ? 1 : Math.Max(1, entry.Item.maxStack), !toInventory);
		}

		public override void LeftClick(UIMouseEvent evt) => Take(evt.MousePosition, false);

		public override void RightClick(UIMouseEvent evt) => Take(evt.MousePosition, true);

		public override void ScrollWheel(UIScrollWheelEvent evt)
		{
			base.ScrollWheel(evt);
			_scrollbar.ViewPosition -= Math.Sign(evt.ScrollWheelValue);
		}

		private static string Shorten(long count) => count switch {
			< 10_000 => count.ToString(),
			< 1_000_000 => $"{count / 1000.0:0.#}k",
			_ => $"{count / 1_000_000.0:0.#}M",
		};

		protected override void DrawSelf(SpriteBatch spriteBatch)
		{
			CalculatedStyle area = GetDimensions();
			if (IsMouseHovering) {
				Main.LocalPlayer.mouseInterface = true;
				PlayerInput.LockVanillaMouseScroll("AutomatedDrill/Cargo");
			}

			float previousScale = Main.inventoryScale;
			Main.inventoryScale = SlotScale;
			StorageEntry hovered = IsMouseHovering ? EntryAt(Main.MouseScreen) : null;

			for (int row = 0; row < VisibleRows; row++) {
				for (int column = 0; column < Columns; column++) {
					int index = (FirstRow + row) * Columns + column;
					var position = new Vector2(area.X + column * SlotSize, area.Y + row * SlotSize);
					StorageEntry entry = index < _sorted.Count ? _sorted[index] : null;
					Item shown = entry?.Item ?? new Item();
					ItemSlot.Draw(spriteBatch, ref shown, ItemSlot.Context.ChestItem, position);
					if (entry is { Count: > 1 }) {
						Utils.DrawBorderString(spriteBatch, Shorten(entry.Count), position + new Vector2(6, 24), Color.White, 0.72f);
					}
				}
			}

			Main.inventoryScale = previousScale;

			if (hovered is not null) {
				Main.HoverItem = hovered.Item.Clone();
				Main.hoverItemName = hovered.Count > 1 ? $"{hovered.Item.Name} ({hovered.Count:N0})" : hovered.Item.Name;
			}
		}
	}
}
