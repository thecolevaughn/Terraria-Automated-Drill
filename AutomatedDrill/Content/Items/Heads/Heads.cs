using AutomatedDrill.Common;
using Terraria;
using Terraria.ID;

namespace AutomatedDrill.Content.Items.Heads
{
	/// <summary>Fitted to every new drill. Platinum pickaxe strength.</summary>
	public class StandardHead : MiningHeadItem
	{
		public override int TunnelHeight => 3;
		public override int PickPower => 59;
		public override int HitTicks => 10;
		public override int TravelTicks => 16;

		public override void AddRecipes() => CreateRecipe()
			.AddRecipeGroup(RecipeGroupID.IronBar, 8)
			.AddRecipeGroup(DrillRecipes.GoldBars, 4)
			.AddTile(TileID.Anvils)
			.Register();
	}

	/// <summary>A broad cutter for walkways and halls.</summary>
	public class WideHead : MiningHeadItem
	{
		public override int TunnelHeight => 5;
		public override int PickPower => 59;
		public override int HitTicks => 10;
		public override int TravelTicks => 20;

		public override void AddRecipes() => CreateRecipe()
			.AddRecipeGroup(RecipeGroupID.IronBar, 10)
			.AddRecipeGroup(DrillRecipes.EvilBars, 12)
			.AddTile(TileID.Anvils)
			.Register();
	}

	/// <summary>A slim, quick bit that only cuts what the body needs.</summary>
	public class PrecisionHead : MiningHeadItem
	{
		public override int TunnelHeight => 2;
		public override int PickPower => 59;
		public override int HitTicks => 7;
		public override int TravelTicks => 12;

		public override void AddRecipes() => CreateRecipe()
			.AddRecipeGroup(DrillRecipes.GoldBars, 8)
			.AddIngredient(ItemID.Glass, 5)
			.AddTile(TileID.Anvils)
			.Register();
	}

	/// <summary>Molten Pickaxe strength and much faster.</summary>
	public class AdvancedHead : MiningHeadItem
	{
		public override int TunnelHeight => 3;
		public override int PickPower => 100;
		public override int HitTicks => 6;
		public override int TravelTicks => 10;

		public override void SetDefaults()
		{
			base.SetDefaults();
			Item.value = Item.sellPrice(gold: 1);
			Item.rare = ItemRarityID.Orange;
		}

		public override void AddRecipes() => CreateRecipe()
			.AddIngredient(ItemID.HellstoneBar, 15)
			.AddRecipeGroup(DrillRecipes.GoldBars, 5)
			.AddTile(TileID.Anvils)
			.Register();
	}
}
