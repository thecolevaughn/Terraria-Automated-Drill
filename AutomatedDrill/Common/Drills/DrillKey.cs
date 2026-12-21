using System;
using System.IO;

namespace AutomatedDrill.Common.Drills
{
	/// <summary>What a drill item remembers about its drill.</summary>
	public struct DrillKey
	{
		public Guid Id;

		/// <summary>The world holding the cargo.</summary>
		public Guid WorldId;

		public long CargoCount;
		public string HeadName;

		/// <summary>How many times the drill had been picked up when this item was made. Marks out-of-date copies.</summary>
		public int Generation;

		public readonly void Write(BinaryWriter writer)
		{
			writer.Write(Id.ToByteArray());
			writer.Write(WorldId.ToByteArray());
			writer.Write(CargoCount);
			writer.Write(HeadName ?? "");
			writer.Write(Generation);
		}

		public static DrillKey Read(BinaryReader reader) => new DrillKey {
			Id = new Guid(reader.ReadBytes(16)),
			WorldId = new Guid(reader.ReadBytes(16)),
			CargoCount = reader.ReadInt64(),
			HeadName = reader.ReadString(),
			Generation = reader.ReadInt32(),
		};
	}
}
