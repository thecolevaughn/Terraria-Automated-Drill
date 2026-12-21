using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace AutomatedDrillTests
{
	// Modded blocks and items that the drill knows nothing about, to prove it handles other mods generically.

	public abstract class TestBlock : ModTile
	{
		public override string Texture => "Terraria/Images/Tiles_1";

		public override void SetStaticDefaults()
		{
			Main.tileSolid[Type] = true;
			Main.tileBlockLight[Type] = true;
			AddMapEntry(new Color(200, 80, 200));
		}
	}

	public class SoftOreTile : TestBlock
	{
		public override void SetStaticDefaults()
		{
			base.SetStaticDefaults();
			MinPick = 50;
		}
	}

	public class HardRockTile : TestBlock
	{
		public override void SetStaticDefaults()
		{
			base.SetStaticDefaults();
			MinPick = 90;
		}
	}

	public class BedrockTile : TestBlock
	{
		public override bool CanKillTile(int i, int j, ref bool blockDamaged) => false;
	}

	public class SoftOreItem : ModItem
	{
		public override string Texture => "Terraria/Images/Item_12";

		public override void SetDefaults()
		{
			Item.DefaultToPlaceableTile(ModContent.TileType<SoftOreTile>());
		}
	}

	public class HardRockItem : ModItem
	{
		public override string Texture => "Terraria/Images/Item_3";

		public override void SetDefaults()
		{
			Item.DefaultToPlaceableTile(ModContent.TileType<HardRockTile>());
		}
	}

	/// <summary>A stackable item whose instances carry different data.</summary>
	public class ChargedGem : ModItem
	{
		public int Charge;

		public override string Texture => "Terraria/Images/Item_177";

		public override void SetDefaults()
		{
			Item.width = 16;
			Item.height = 16;
			Item.maxStack = 999;
		}

		public override void SaveData(TagCompound tag) => tag["charge"] = Charge;

		public override void LoadData(TagCompound tag) => Charge = tag.GetInt("charge");
	}
}
