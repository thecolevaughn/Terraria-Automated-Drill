using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Storage;
using Terraria;
using Terraria.ID;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace AutomatedDrill.Common.Net
{
	public enum PacketType : byte
	{
		// Client to server.
		RequestSync,
		Deploy,
		SetActive,
		TurnAround,
		PickUp,
		InstallHead,
		OpenStorage,
		CloseStorage,
		Withdraw,
		TakeStacks,

		// Server to client.
		DrillState,
		DrillRemoved,
		Deployed,
		KeyReturned,
		HeadResult,
		StorageChunk,
		GiveItem,
		Failed,
	}

	/// <summary>
	/// The multiplayer protocol. Clients only ever ask; the server checks, changes the world and reports back,
	/// so two players can never take the same item out of a hold.
	/// </summary>
	public static class DrillNet
	{
		private const int ViewerRefreshTicks = 15;

		// Which players have which drill's cargo window open, and the revision they last received.
		private static readonly Dictionary<int, (Guid Drill, int Revision)> Viewers = new();
		private static int _viewerTimer;

		private static bool IsServer => Main.netMode == NetmodeID.Server;

		private static ModPacket Packet(PacketType type)
		{
			ModPacket packet = ModContent.GetInstance<AutomatedDrill>().GetPacket();
			packet.Write((byte)type);
			return packet;
		}

		public static void ClearViewers() => Viewers.Clear();

		// ------------------------------------------------------------------ client to server

		public static void RequestSync() => Packet(PacketType.RequestSync).Send();

		public static void RequestDeploy(DrillKey key, int tileX, int tileY, int direction)
		{
			ModPacket packet = Packet(PacketType.Deploy);
			key.Write(packet);
			packet.Write(tileX);
			packet.Write(tileY);
			packet.Write((sbyte)direction);
			packet.Send();
		}

		public static void Request(PacketType type, Guid id)
		{
			ModPacket packet = Packet(type);
			packet.Write(id.ToByteArray());
			packet.Send();
		}

		public static void RequestSetActive(Guid id, bool active)
		{
			ModPacket packet = Packet(PacketType.SetActive);
			packet.Write(id.ToByteArray());
			packet.Write(active);
			packet.Send();
		}

		public static void RequestInstallHead(Guid id, string headName)
		{
			ModPacket packet = Packet(PacketType.InstallHead);
			packet.Write(id.ToByteArray());
			packet.Write(headName);
			packet.Send();
		}

		public static void RequestWithdraw(Guid id, int entryId, int amount, bool toCursor)
		{
			ModPacket packet = Packet(PacketType.Withdraw);
			packet.Write(id.ToByteArray());
			packet.Write(entryId);
			packet.Write(amount);
			packet.Write(toCursor);
			packet.Send();
		}

		public static void RequestTakeStacks(Guid id, int maxStacks)
		{
			ModPacket packet = Packet(PacketType.TakeStacks);
			packet.Write(id.ToByteArray());
			packet.Write(maxStacks);
			packet.Send();
		}

		// ------------------------------------------------------------------ server to client

		/// <summary>Does nothing outside a server, so callers need not check.</summary>
		public static void SendState(Drill drill, int toClient = -1)
		{
			if (!IsServer) {
				return;
			}

			ModPacket packet = Packet(PacketType.DrillState);
			packet.Write(drill.Id.ToByteArray());
			packet.Write(drill.Left);
			packet.Write(drill.Floor);
			packet.Write((sbyte)drill.Direction);
			packet.Write(drill.Active);
			packet.Write((byte)drill.Status);
			packet.Write((byte)drill.Reason);
			packet.Write(drill.HeadName);
			packet.Write(drill.Timer);
			packet.Write(drill.Duration);
			packet.Write(drill.CargoCount);
			packet.Send(toClient);
		}

		public static void SendRemoved(Guid id)
		{
			if (!IsServer) {
				return;
			}

			ModPacket packet = Packet(PacketType.DrillRemoved);
			packet.Write(id.ToByteArray());
			packet.Send();
		}

		public static void SendKey(DrillKey key, int toClient)
		{
			ModPacket packet = Packet(PacketType.KeyReturned);
			key.Write(packet);
			packet.Send(toClient);
		}

		private static void SendItem(Item item, bool toCursor, int toClient)
		{
			ModPacket packet = Packet(PacketType.GiveItem);
			packet.Write(toCursor);
			ItemIO.Send(item, packet, writeStack: true);
			packet.Send(toClient);
		}

		private static void SendFailure(string error, int toClient)
		{
			ModPacket packet = Packet(PacketType.Failed);
			packet.Write(error);
			packet.Send(toClient);
		}

		private static void SendStorage(Guid id, DrillStorage storage, int toClient)
		{
			List<byte[]> chunks = storage.ToNetworkChunks();
			for (int i = 0; i < chunks.Count; i++) {
				ModPacket packet = Packet(PacketType.StorageChunk);
				packet.Write(id.ToByteArray());
				packet.Write(i);
				packet.Write(chunks.Count);
				packet.Write(chunks[i].Length);
				packet.Write(chunks[i]);
				packet.Send(toClient);
			}
		}

		/// <summary>Refreshes open cargo windows while drills keep filling up.</summary>
		public static void UpdateViewers()
		{
			if (!IsServer || Viewers.Count == 0 || ++_viewerTimer < ViewerRefreshTicks) {
				return;
			}

			_viewerTimer = 0;
			foreach ((int player, (Guid id, int revision)) in Viewers.ToArray()) {
				if (!Main.player[player].active || !DrillSystem.Drills.ContainsKey(id)) {
					Viewers.Remove(player);
					continue;
				}

				DrillStorage storage = DrillSystem.RecordFor(id).Storage;
				if (storage.Revision != revision) {
					Viewers[player] = (id, storage.Revision);
					SendStorage(id, storage, player);
				}
			}
		}

		// ------------------------------------------------------------------ receiving

		private static Guid ReadId(BinaryReader reader) => new Guid(reader.ReadBytes(16));

		public static void HandlePacket(BinaryReader reader, int whoAmI)
		{
			var type = (PacketType)reader.ReadByte();
			bool fromClient = type <= PacketType.TakeStacks;
			if (fromClient && IsServer) {
				HandleRequest(type, reader, whoAmI);
			}
			else if (!fromClient && Main.netMode == NetmodeID.MultiplayerClient) {
				HandleReply(type, reader);
			}
		}

		private static void HandleRequest(PacketType type, BinaryReader reader, int whoAmI)
		{
			Player player = Main.player[whoAmI];
			string error = null;
			switch (type) {
				case PacketType.RequestSync:
					foreach (Drill drill in DrillSystem.Drills.Values) {
						SendState(drill, whoAmI);
					}

					break;

				case PacketType.Deploy: {
					DrillKey key = DrillKey.Read(reader);
					int x = reader.ReadInt32();
					int y = reader.ReadInt32();
					int direction = reader.ReadSByte();
					error = DrillActions.Deploy(player, key, x, y, direction, out _);
					if (error is null) {
						ModPacket packet = Packet(PacketType.Deployed);
						packet.Write(key.Id.ToByteArray());
						packet.Send(whoAmI);
					}

					break;
				}

				case PacketType.SetActive: {
					Guid id = ReadId(reader);
					error = DrillActions.SetActive(player, id, reader.ReadBoolean());
					break;
				}

				case PacketType.TurnAround:
					error = DrillActions.TurnAround(player, ReadId(reader));
					break;

				case PacketType.PickUp:
					error = DrillActions.PickUp(player, ReadId(reader), out DrillKey returned);
					if (error is null) {
						SendKey(returned, whoAmI);
					}

					break;

				case PacketType.InstallHead: {
					Guid id = ReadId(reader);
					string wanted = reader.ReadString();
					string failure = DrillActions.InstallHead(player, id, wanted, out string removed);
					ModPacket packet = Packet(PacketType.HeadResult);
					packet.Write(failure ?? "");
					packet.Write(wanted);
					packet.Write(removed ?? "");
					packet.Send(whoAmI);
					break;
				}

				case PacketType.OpenStorage: {
					Guid id = ReadId(reader);
					if (DrillSystem.Drills.ContainsKey(id)) {
						DrillStorage storage = DrillSystem.RecordFor(id).Storage;
						Viewers[whoAmI] = (id, storage.Revision);
						SendStorage(id, storage, whoAmI);
					}

					break;
				}

				case PacketType.CloseStorage:
					ReadId(reader);
					Viewers.Remove(whoAmI);
					break;

				case PacketType.Withdraw: {
					Guid id = ReadId(reader);
					int entry = reader.ReadInt32();
					int amount = reader.ReadInt32();
					bool toCursor = reader.ReadBoolean();
					error = DrillActions.Withdraw(player, id, entry, amount, out Item item);
					if (item is not null) {
						SendItem(item, toCursor, whoAmI);
					}

					break;
				}

				case PacketType.TakeStacks: {
					Guid id = ReadId(reader);
					var items = new List<Item>();
					error = DrillActions.TakeStacks(player, id, reader.ReadInt32(), items);
					foreach (Item item in items) {
						SendItem(item, false, whoAmI);
					}

					break;
				}
			}

			if (error is not null) {
				SendFailure(error, whoAmI);
			}
		}

		private static readonly List<StorageEntry> Incoming = new();

		private static void HandleReply(PacketType type, BinaryReader reader)
		{
			switch (type) {
				case PacketType.DrillState: {
					Guid id = ReadId(reader);
					if (!DrillSystem.Drills.TryGetValue(id, out Drill drill)) {
						DrillSystem.Drills[id] = drill = new Drill { Id = id };
					}

					drill.Left = reader.ReadInt32();
					drill.Floor = reader.ReadInt32();
					drill.Direction = reader.ReadSByte();
					drill.Active = reader.ReadBoolean();
					drill.Status = (DrillStatus)reader.ReadByte();
					drill.Reason = (BlockReason)reader.ReadByte();
					drill.HeadName = reader.ReadString();
					drill.Timer = reader.ReadInt32();
					drill.Duration = reader.ReadInt32();
					drill.CargoCount = reader.ReadInt64();
					break;
				}

				case PacketType.DrillRemoved:
					DrillSystem.Drills.Remove(ReadId(reader));
					break;

				case PacketType.Deployed:
					DrillClient.OnDeployed(ReadId(reader));
					break;

				case PacketType.KeyReturned:
					DrillClient.GiveDrill(DrillKey.Read(reader));
					break;

				case PacketType.HeadResult: {
					string error = reader.ReadString();
					string wanted = reader.ReadString();
					string removed = reader.ReadString();
					DrillClient.OnHeadResult(error.Length == 0 ? null : error, wanted, removed);
					break;
				}

				case PacketType.StorageChunk: {
					Guid id = ReadId(reader);
					int index = reader.ReadInt32();
					int total = reader.ReadInt32();
					byte[] bytes = reader.ReadBytes(reader.ReadInt32());
					if (index == 0) {
						Incoming.Clear();
					}

					using (var chunk = new BinaryReader(new MemoryStream(bytes))) {
						Incoming.AddRange(DrillStorage.ReadNetworkChunk(chunk));
					}

					if (index == total - 1) {
						DrillClient.OnStorage(id, Incoming.ToList());
						Incoming.Clear();
					}

					break;
				}

				case PacketType.GiveItem: {
					bool toCursor = reader.ReadBoolean();
					DrillClient.GiveItem(ItemIO.Receive(reader, readStack: true), toCursor);
					break;
				}

				case PacketType.Failed:
					DrillClient.ShowError(reader.ReadString());
					break;
			}
		}
	}
}
