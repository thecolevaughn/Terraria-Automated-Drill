using System;
using System.Collections.Generic;
using System.Linq;
using AutomatedDrill.Common.Net;
using AutomatedDrill.Common.Storage;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace AutomatedDrill.Common.Drills
{
	/// <summary>
	/// Cargo belonging to one drill. It lives in the world file, not in the drill item: the item is only a key,
	/// so copying an item can never copy cargo.
	/// </summary>
	public sealed class CargoRecord
	{
		public DrillStorage Storage = new();

		/// <summary>Last installed head, used when a lost drill is recovered.</summary>
		public string HeadName = "";

		/// <summary>Who last held the drill, shown by /drill list.</summary>
		public string Owner = "";

		/// <summary>Counts pick ups. An item made before the latest one may not decide which head is fitted.</summary>
		public int Generation;
	}

	/// <summary>Owns every drill in the current world.</summary>
	public sealed class DrillSystem : ModSystem
	{
		/// <summary>Deployed drills. Authoritative on the server and in single player; a mirror on clients.</summary>
		public static readonly Dictionary<Guid, Drill> Drills = new();

		/// <summary>Cargo of deployed and picked up drills. Empty on multiplayer clients.</summary>
		public static readonly Dictionary<Guid, CargoRecord> Records = new();

		public override void ClearWorld()
		{
			Drills.Clear();
			Records.Clear();
			DrillNet.ClearViewers();
		}

		public override void Unload()
		{
			Drills.Clear();
			Records.Clear();
		}

		public static CargoRecord RecordFor(Guid id)
		{
			if (!Records.TryGetValue(id, out CargoRecord record)) {
				Records[id] = record = new CargoRecord();
			}

			return record;
		}

		public static bool AnyDrillOverlaps(Rectangle tiles, Guid ignore) =>
			Drills.Values.Any(other => other.Id != ignore && other.OccupiedTiles.Intersects(tiles));

		public static Drill DrillAt(Vector2 worldPosition) =>
			Drills.Values.FirstOrDefault(drill => drill.HitboxPixels.Contains(worldPosition.ToPoint()));

		/// <summary>Runs in single player and on the server only.</summary>
		public override void PostUpdateWorld()
		{
			foreach (Drill drill in Drills.Values) {
				if (DrillSimulation.Update(drill, RecordFor(drill.Id).Storage)) {
					DrillNet.SendState(drill);
				}
			}

			DrillNet.UpdateViewers();
		}

		/// <summary>Clients move their copies along between server updates.</summary>
		public override void PostUpdateEverything()
		{
			if (Main.netMode != NetmodeID.MultiplayerClient) {
				return;
			}

			foreach (Drill drill in Drills.Values) {
				if (drill.Status is DrillStatus.Moving or DrillStatus.Drilling && drill.Timer < drill.Duration) {
					drill.Timer++;
				}
			}
		}

		public override void SaveWorldData(TagCompound tag)
		{
			// Empty records of picked up drills are kept too: they remember which head the drill really has.
			var cargo = Records
				.Where(pair => !pair.Value.Storage.IsEmpty || pair.Value.Generation > 0 || Drills.ContainsKey(pair.Key))
				.Select(pair => new TagCompound {
					["id"] = pair.Key.ToString(),
					["head"] = pair.Value.HeadName,
					["owner"] = pair.Value.Owner,
					["generation"] = pair.Value.Generation,
					["storage"] = pair.Value.Storage.Save(),
				})
				.ToList();

			var drills = Drills.Values.Select(drill => new TagCompound {
				["id"] = drill.Id.ToString(),
				["left"] = drill.Left,
				["floor"] = drill.Floor,
				["direction"] = drill.Direction,
				["active"] = drill.Active,
				["head"] = drill.HeadName,
			}).ToList();

			if (cargo.Count > 0) {
				tag["cargo"] = cargo;
			}

			if (drills.Count > 0) {
				tag["drills"] = drills;
			}
		}

		public override void LoadWorldData(TagCompound tag)
		{
			foreach (TagCompound saved in tag.GetList<TagCompound>("cargo")) {
				if (!Guid.TryParse(saved.GetString("id"), out Guid id)) {
					continue;
				}

				Records[id] = new CargoRecord {
					HeadName = saved.GetString("head"),
					Owner = saved.GetString("owner"),
					Generation = saved.GetInt("generation"),
					Storage = DrillStorage.Load(saved.GetCompound("storage")),
				};
			}

			foreach (TagCompound saved in tag.GetList<TagCompound>("drills")) {
				if (!Guid.TryParse(saved.GetString("id"), out Guid id)) {
					continue;
				}

				Drills[id] = new Drill {
					Id = id,
					Left = saved.GetInt("left"),
					Floor = saved.GetInt("floor"),
					Direction = saved.GetInt("direction") < 0 ? -1 : 1,
					Active = saved.GetBool("active"),
					HeadName = saved.GetString("head"),
					CargoCount = RecordFor(id).Storage.TotalCount,
				};
			}
		}
	}
}
