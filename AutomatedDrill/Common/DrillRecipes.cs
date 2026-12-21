using Terraria;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;

namespace AutomatedDrill.Common
{
	/// <summary>"Either ore type" groups, so every world can craft everything whichever metals it generated.</summary>
	public sealed class DrillRecipes : ModSystem
	{
		public const string GoldBars = "AutomatedDrill:GoldBar";
		public const string EvilBars = "AutomatedDrill:EvilBar";

		public override void AddRecipeGroups()
		{
			string any = Language.GetTextValue("LegacyMisc.37");
			RecipeGroup.RegisterGroup(GoldBars, new RecipeGroup(() => $"{any} {Lang.GetItemNameValue(ItemID.GoldBar)}", ItemID.GoldBar, ItemID.PlatinumBar));
			RecipeGroup.RegisterGroup(EvilBars, new RecipeGroup(() => $"{any} {Lang.GetItemNameValue(ItemID.DemoniteBar)}", ItemID.DemoniteBar, ItemID.CrimtaneBar));
		}
	}
}
