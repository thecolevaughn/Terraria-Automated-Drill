using System;
using AutomatedDrill.Common.Mining;
using AutomatedDrill.Common.Storage;
using AutomatedDrill.Content.Items.Heads;
using Terraria;
using Terraria.ID;

namespace AutomatedDrill.Common.Drills
{
	/// <summary>Server side behaviour: look at the next column, grind through it, glide forward, repeat.</summary>
	public static class DrillSimulation
	{
		private const int WorldMargin = 42;
		private const int RetryTicks = 60;

		/// <summary>Advances a drill by one tick. Returns true when clients need the new state.</summary>
		public static bool Update(Drill drill, DrillStorage storage)
		{
			if (!drill.Active) {
				if (drill.Status == DrillStatus.Off) {
					return false;
				}

				drill.Stop(DrillStatus.Off);
				return true;
			}

			switch (drill.Status) {
				case DrillStatus.Off:
					BeginStep(drill);
					return true;

				case DrillStatus.Blocked:
					// Someone may have removed the obstacle.
					if (++drill.Timer < RetryTicks) {
						return false;
					}

					BlockReason before = drill.Reason;
					BeginStep(drill);
					return drill.Status != DrillStatus.Blocked || drill.Reason != before;

				case DrillStatus.Drilling:
					if (++drill.Timer < drill.Duration) {
						return false;
					}

					MineColumn(drill, storage);
					// Sand or gravel may have dropped into the column, so look again before moving.
					BeginStep(drill);
					return true;

				case DrillStatus.Moving:
					if (++drill.Timer < drill.Duration) {
						return false;
					}

					drill.Left += drill.Direction;
					drill.Stop(DrillStatus.Off);
					BeginStep(drill);
					return true;

				default:
					return false;
			}
		}

		/// <summary>Picks what to do about the column in front: stop, mine it, or move into it.</summary>
		private static void BeginStep(Drill drill)
		{
			int column = drill.FrontColumn;
			if (column < WorldMargin || column >= Main.maxTilesX - WorldMargin) {
				drill.Stop(DrillStatus.Blocked, BlockReason.WorldEdge);
				return;
			}

			if (DrillSystem.AnyDrillOverlaps(Drill.AreaAt(drill.Left + drill.Direction, drill.Floor), drill.Id)) {
				drill.Stop(DrillStatus.Blocked, BlockReason.DrillInTheWay);
				return;
			}

			MiningHeadItem head = drill.Head;
			int hits = 0;
			for (int y = TunnelTop(drill, head); y <= drill.Floor; y++) {
				switch (MiningRules.Evaluate(column, y, head.PickPower, out int damage, out BlockReason reason)) {
					case TileVerdict.Obstacle:
						drill.Stop(DrillStatus.Blocked, reason);
						return;
					case TileVerdict.Mine:
						hits += (int)Math.Ceiling(100f / damage);
						break;
				}
			}

			drill.Status = hits > 0 ? DrillStatus.Drilling : DrillStatus.Moving;
			drill.Reason = BlockReason.None;
			drill.Timer = 0;
			drill.Duration = hits > 0 ? Math.Max(8, hits * head.HitTicks) : head.TravelTicks;
		}

		private static void MineColumn(Drill drill, DrillStorage storage)
		{
			MiningHeadItem head = drill.Head;
			int column = drill.FrontColumn;
			int top = TunnelTop(drill, head);

			DropCapture.Collect(() => {
				for (int y = top; y <= drill.Floor; y++) {
					if (MiningRules.Evaluate(column, y, head.PickPower, out _, out _) != TileVerdict.Mine) {
						continue;
					}

					WorldGen.KillTile(column, y);
					if (Main.netMode == NetmodeID.Server) {
						NetMessage.SendData(MessageID.TileManipulation, -1, -1, null, 0, column, y);
					}
				}
			}, storage);

			drill.CargoCount = storage.TotalCount;
			if (Main.netMode == NetmodeID.Server) {
				NetMessage.SendTileSquare(-1, column, top, 1, drill.Floor - top + 1);
			}
		}

		public static int TunnelTop(Drill drill, MiningHeadItem head) => Math.Max(WorldMargin, drill.Floor - head.TunnelHeight + 1);
	}
}
