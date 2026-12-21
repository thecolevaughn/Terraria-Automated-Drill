using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Net;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.UI;

namespace AutomatedDrill.Common.UI
{
	/// <summary>Shows the fitted mining head. Click it while holding another head to swap them.</summary>
	public sealed class HeadSlot : UIElement
	{
		private const float SlotScale = 0.85f;

		private readonly DrillUIState _owner;
		private Item _shown = new();

		public HeadSlot(DrillUIState owner)
		{
			_owner = owner;
			Width.Set(44f, 0f);
			Height.Set(44f, 0f);
		}

		public override void LeftClick(UIMouseEvent evt)
		{
			if (Main.mouseItem.ModItem is MiningHeadItem) {
				SoundEngine.PlaySound(SoundID.Item37);
				DrillClient.InstallHeadFromCursor(_owner.DrillId);
			}
		}

		protected override void DrawSelf(SpriteBatch spriteBatch)
		{
			if (!DrillSystem.Drills.TryGetValue(_owner.DrillId, out Drill drill)) {
				return;
			}

			int type = drill.Head.Type;
			if (_shown.type != type) {
				_shown = new Item(type);
			}

			CalculatedStyle area = GetDimensions();
			float previousScale = Main.inventoryScale;
			Main.inventoryScale = SlotScale;
			ItemSlot.Draw(spriteBatch, ref _shown, ItemSlot.Context.EquipAccessory, new Vector2(area.X, area.Y));
			Main.inventoryScale = previousScale;

			if (IsMouseHovering) {
				Main.LocalPlayer.mouseInterface = true;
				if (Main.mouseItem.IsAir) {
					Main.HoverItem = _shown.Clone();
					Main.hoverItemName = _shown.Name;
				}
				else {
					Main.instance.MouseText(Language.GetTextValue("Mods.AutomatedDrill.UI.SwapHint"));
				}
			}
		}
	}
}
