using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terraria;
using Terraria.ModLoader;
using Terraria.ModLoader.IO;

namespace AutomatedDrill.Common.Storage
{
	/// <summary>One kind of item in a cargo hold, with an unbounded count.</summary>
	public sealed class StorageEntry
	{
		/// <summary>Stable within one hold, so network requests can name an entry without trusting list order.</summary>
		public int Id;

		/// <summary>A single item (stack 1) that keeps the prefix and any modded data.</summary>
		public Item Item;

		public long Count;

		private byte[] _fingerprint;

		public byte[] Fingerprint => _fingerprint ??= DrillStorage.Fingerprint(Item);
	}

	/// <summary>
	/// A cargo hold without slots: it grows with the number of different items, not with a fixed capacity.
	/// Items merge only when they are truly identical (type, prefix, mod data) and their mods allow stacking.
	/// </summary>
	public sealed class DrillStorage
	{
		private readonly List<StorageEntry> _entries = new();
		private int _nextId = 1;

		public IReadOnlyList<StorageEntry> Entries => _entries;

		/// <summary>Goes up on every change so viewers know when to refresh.</summary>
		public int Revision { get; private set; }

		public long TotalCount { get; private set; }

		public bool IsEmpty => _entries.Count == 0;

		internal static byte[] Fingerprint(Item item)
		{
			Item copy = item.Clone();
			copy.stack = 1;
			copy.favorited = false;
			using var stream = new MemoryStream();
			// Uncompressed on purpose: the compressed form carries a timestamp, so equal items would not compare equal.
			TagIO.ToStream(ItemIO.Save(copy), stream, compress: false);
			return stream.ToArray();
		}

		public void Add(Item item)
		{
			if (item is null || item.IsAir || item.stack <= 0) {
				return;
			}

			Add(item, item.stack);
		}

		private void Add(Item item, long count)
		{
			byte[] fingerprint = null;
			StorageEntry match = null;
			foreach (StorageEntry entry in _entries) {
				if (entry.Item.type != item.type || entry.Item.prefix != item.prefix || !ItemLoader.CanStack(entry.Item, item)) {
					continue;
				}

				fingerprint ??= Fingerprint(item);
				if (entry.Fingerprint.AsSpan().SequenceEqual(fingerprint)) {
					match = entry;
					break;
				}
			}

			if (match is null) {
				Item prototype = item.Clone();
				prototype.stack = 1;
				prototype.favorited = false;
				prototype.newAndShiny = false;
				match = new StorageEntry { Id = _nextId++, Item = prototype };
				_entries.Add(match);
			}

			match.Count += count;
			TotalCount += count;
			Revision++;
		}

		public StorageEntry Find(int entryId) => _entries.FirstOrDefault(entry => entry.Id == entryId);

		/// <summary>Removes up to <paramref name="amount"/> items (never more than one full stack).</summary>
		public Item Withdraw(int entryId, int amount)
		{
			StorageEntry entry = Find(entryId);
			if (entry is null || amount <= 0) {
				return null;
			}

			Item result = entry.Item.Clone();
			result.stack = (int)Math.Min(Math.Min(amount, entry.Count), Math.Max(1, result.maxStack));
			entry.Count -= result.stack;
			TotalCount -= result.stack;
			if (entry.Count <= 0) {
				_entries.Remove(entry);
			}

			Revision++;
			return result;
		}

		public TagCompound Save()
		{
			var list = _entries.Select(entry => new TagCompound {
				["item"] = ItemIO.Save(entry.Item),
				["count"] = entry.Count,
			}).ToList();
			return new TagCompound { ["entries"] = list };
		}

		public static DrillStorage Load(TagCompound tag)
		{
			var storage = new DrillStorage();
			foreach (TagCompound saved in tag.GetList<TagCompound>("entries")) {
				// Items from mods that are not loaded come back as tModLoader's UnloadedItem, which keeps their data.
				Item item = ItemIO.Load(saved.GetCompound("item"));
				long count = saved.GetLong("count");
				if (item.IsAir || count <= 0) {
					continue;
				}

				storage._entries.Add(new StorageEntry { Id = storage._nextId++, Item = item, Count = count });
				storage.TotalCount += count;
			}

			return storage;
		}

		/// <summary>Serialises the hold in pieces small enough for one mod packet each.</summary>
		public List<byte[]> ToNetworkChunks(int maxBytes = 30000)
		{
			var chunks = new List<byte[]>();
			var body = new MemoryStream();
			var writer = new BinaryWriter(body);
			int inChunk = 0;

			void Flush()
			{
				writer.Flush();
				var chunk = new MemoryStream();
				var header = new BinaryWriter(chunk);
				header.Write(inChunk);
				header.Write(body.ToArray());
				header.Flush();
				chunks.Add(chunk.ToArray());
				body.SetLength(0);
				inChunk = 0;
			}

			foreach (StorageEntry entry in _entries) {
				writer.Write(entry.Id);
				writer.Write(entry.Count);
				ItemIO.Send(entry.Item, writer);
				inChunk++;
				writer.Flush();
				if (body.Length >= maxBytes) {
					Flush();
				}
			}

			if (inChunk > 0 || chunks.Count == 0) {
				Flush();
			}

			return chunks;
		}

		public static List<StorageEntry> ReadNetworkChunk(BinaryReader reader)
		{
			int count = reader.ReadInt32();
			var entries = new List<StorageEntry>(count);
			for (int i = 0; i < count; i++) {
				int id = reader.ReadInt32();
				long amount = reader.ReadInt64();
				entries.Add(new StorageEntry { Id = id, Count = amount, Item = ItemIO.Receive(reader) });
			}

			return entries;
		}
	}
}
