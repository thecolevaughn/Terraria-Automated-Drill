using System.Linq;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Net;
using AutomatedDrill.Common.UI;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;

namespace AutomatedDrill.Common
{
	public sealed class DrillPlayer : ModPlayer
	{
		public override void PreUpdate()
		{
			if (Player.whoAmI == Main.myPlayer && !Main.dedServ) {
				DrillUISystem.HandleWorldMouse(Player);
			}
		}

		public override void OnEnterWorld()
		{
			DrillClient.Reset();
			if (Main.netMode == NetmodeID.MultiplayerClient) {
				// Drills were already placed before we joined; ask where they are.
				DrillSystem.Drills.Clear();
				DrillNet.RequestSync();
			}
		}
	}

	/// <summary>Chat commands for the cases the normal controls cannot reach, such as a lost drill item.</summary>
	public sealed class DrillCommand : ModCommand
	{
		public override string Command => "drill";

		public override CommandType Type => CommandType.World;

		public override string Usage => "/drill <help|list|recover>";

		public override string Description => "Find drills and recover lost ones";

		public override void Action(CommandCaller caller, string input, string[] args)
		{
			string verb = args.Length > 0 ? args[0].ToLowerInvariant() : "help";
			switch (verb) {
				case "list": {
					foreach (Drill drill in DrillSystem.Drills.Values) {
						caller.Reply($"Placed at tile {drill.Left}, {drill.Floor}: {drill.Status}, {drill.CargoCount} items");
					}

					foreach (DrillKey key in DrillActions.StoredKeys()) {
						caller.Reply($"Picked up, last held by {DrillSystem.Records[key.Id].Owner}: {key.CargoCount} items");
					}

					if (DrillSystem.Drills.Count == 0 && DrillActions.StoredKeys().Count == 0) {
						caller.Reply("There are no drills in this world.");
					}

					break;
				}

				case "recover": {
					// Only drills this player last held, unless they are alone in the world.
					var keys = DrillActions.StoredKeys()
						.Where(key => Main.netMode == NetmodeID.SinglePlayer || DrillSystem.Records[key.Id].Owner == caller.Player.name)
						.ToList();
					foreach (DrillKey key in keys) {
						if (Main.netMode == NetmodeID.Server) {
							DrillNet.SendKey(key, caller.Player.whoAmI);
						}
						else {
							DrillClient.GiveDrill(key);
						}
					}

					caller.Reply(keys.Count == 0
						? "No picked up drill with cargo belongs to you here."
						: $"Returned {keys.Count} drill(s). Only one copy of each can be placed.");
					break;
				}

				default:
					caller.Reply("/drill list - show every drill in this world");
					caller.Reply("/drill recover - get back a drill item you lost, with its cargo");
					break;
			}
		}
	}
}
