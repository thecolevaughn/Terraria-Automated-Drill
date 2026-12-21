using System;
using System.Collections.Generic;
using System.IO;
using AutomatedDrill.Common;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Net;
using AutomatedDrill.Content.Items.Heads;
using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace AutomatedDrill.Content.Items
{
	/// <summary>The drill in item form. It carries a key to its cargo, not the cargo itself.</summary>
	public class DrillItem : ModItem
	{
		public DrillKey Key;

		public override void SetDefaults()
		{
			Item.width = 32;
			Item.height = 32;
			Item.maxStack = 1;
			Item.useStyle = ItemUseStyleID.Swing;
			Item.useTime = 20;
			Item.useAnimation = 20;
			Item.useTurn = true;
			Item.value = Item.sellPrice(gold: 2);
			Item.rare = ItemRarityID.Orange;
		}

		public override bool? UseItem(Player player)
		{
			if (player.whoAmI == Main.myPlayer) {
				DrillClient.Deploy(this, Player.tileTargetX, Player.tileTargetY);
			}

			return true;
		}

		public override void ModifyTooltips(List<TooltipLine> tooltips)
		{
			MiningHeadItem head = MiningHeadItem.Resolve(Key.HeadName);
			tooltips.Add(new TooltipLine(Mod, "Head", Language.GetTextValue("Mods.AutomatedDrill.Tooltips.Head", head.DisplayName.Value)));
			if (Key.CargoCount > 0) {
				tooltips.Add(new TooltipLine(Mod, "Cargo", Language.GetTextValue("Mods.AutomatedDrill.Tooltips.Cargo", Key.CargoCount.ToString("N0"))));
				if (Main.ActiveWorldFileData is not null && Key.WorldId != Main.ActiveWorldFileData.UniqueId) {
					tooltips.Add(new TooltipLine(Mod, "OtherWorld", Language.GetTextValue("Mods.AutomatedDrill.Messages.OtherWorld")) {
						OverrideColor = Microsoft.Xna.Framework.Color.OrangeRed,
					});
				}
			}
		}

		public override void SaveData(TagCompound tag)
		{
			if (Key.Id == Guid.Empty) {
				return;
			}

			tag["id"] = Key.Id.ToString();
			tag["world"] = Key.WorldId.ToString();
			tag["count"] = Key.CargoCount;
			tag["head"] = Key.HeadName ?? "";
			tag["generation"] = Key.Generation;
		}

		public override void LoadData(TagCompound tag)
		{
			Guid.TryParse(tag.GetString("id"), out Key.Id);
			Guid.TryParse(tag.GetString("world"), out Key.WorldId);
			Key.CargoCount = tag.GetLong("count");
			Key.HeadName = tag.GetString("head");
			Key.Generation = tag.GetInt("generation");
		}

		public override void NetSend(BinaryWriter writer) => Key.Write(writer);

		public override void NetReceive(BinaryReader reader) => Key = DrillKey.Read(reader);

		public override void AddRecipes()
		{
			CreateRecipe()
				.AddRecipeGroup(RecipeGroupID.IronBar, 20)
				.AddRecipeGroup(DrillRecipes.GoldBars, 8)
				.AddIngredient(ItemID.StoneBlock, 50)
				.AddTile(TileID.Anvils)
				.Register();
		}
	}
}
