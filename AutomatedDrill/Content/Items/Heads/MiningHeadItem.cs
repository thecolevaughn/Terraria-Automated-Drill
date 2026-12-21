using System.Collections.Generic;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace AutomatedDrill.Content.Items.Heads
{
	/// <summary>
	/// An interchangeable mining head. To add one, derive from this class, give it the four numbers below, an item
	/// sprite, and a "_Bit" sprite sheet of four animation frames stacked vertically. Nothing else needs changing.
	/// </summary>
	public abstract class MiningHeadItem : ModItem
	{
		/// <summary>Tiles cleared vertically, counted up from the drill's bottom row. At least 2 (the body).</summary>
		public abstract int TunnelHeight { get; }

		/// <summary>Same scale as a pickaxe's pick power.</summary>
		public abstract int PickPower { get; }

		/// <summary>Ticks per pickaxe hit.</summary>
		public abstract int HitTicks { get; }

		/// <summary>Ticks to glide one tile.</summary>
		public abstract int TravelTicks { get; }

		/// <summary>Sprite sheet of the spinning bit drawn on the front of the drill.</summary>
		public virtual string BitTexture => Texture + "_Bit";

		public override void SetDefaults()
		{
			Item.width = 28;
			Item.height = 28;
			Item.maxStack = 1;
			Item.value = Item.sellPrice(silver: 60);
			Item.rare = ItemRarityID.Green;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			tooltips.Add(new TooltipLine(Mod, "Tunnel", Language.GetTextValue("Mods.AutomatedDrill.Tooltips.Tunnel", TunnelHeight)));
			tooltips.Add(new TooltipLine(Mod, "Power", Language.GetTextValue("Mods.AutomatedDrill.Tooltips.Power", PickPower)));
		}

		/// <summary>Looks a head up by full name. Unknown names (a removed add-on) fall back to the standard head.</summary>
		public static MiningHeadItem Resolve(string fullName) =>
			!string.IsNullOrEmpty(fullName) && fullName.Contains('/') && ModContent.TryFind(fullName, out ModItem item) && item is MiningHeadItem head
				? head
				: ModContent.GetInstance<StandardHead>();
	}
}
