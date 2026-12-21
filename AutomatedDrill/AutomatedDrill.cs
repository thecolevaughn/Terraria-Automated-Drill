using System.IO;
using AutomatedDrill.Common.Mining;
using AutomatedDrill.Common.Net;
using Terraria.ModLoader;

namespace AutomatedDrill
{
	public class AutomatedDrill : Mod
	{
		public override void HandlePacket(BinaryReader reader, int whoAmI) => DrillNet.HandlePacket(reader, whoAmI);

		/// <summary>
		/// Cross-mod API. <c>Call("AddProtectedTile", int tileType)</c> stops drills from ever mining that tile.
		/// </summary>
		public override object Call(params object[] args)
		{
			if (args is { Length: 2 } && args[0] is "AddProtectedTile" && args[1] is int type)
			{
				MiningRules.AddProtectedTile(type);
				return true;
			}

			return false;
		}
	}
}
