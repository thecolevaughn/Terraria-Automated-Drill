using System;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;

namespace AutomatedDrill.Common.Drills
{
	public enum DrillStatus : byte
	{
		Off,
		Drilling,
		Moving,
		Blocked,
	}

	public enum BlockReason : byte
	{
		None,
		Unbreakable,
		NeedsPower,
		Protected,
		WorldEdge,
		DrillInTheWay,
	}

	/// <summary>
	/// A deployed drill. The body covers 3x2 tiles and floats; it is not a tile, so liquids pass through it.
	/// The server (or single player) owns the real state. Multiplayer clients hold a copy that they animate.
	/// </summary>
	public sealed class Drill
	{
		public const int WidthTiles = 3;
		public const int BodyHeightTiles = 2;

		public Guid Id;

		/// <summary>Tile X of the leftmost body column.</summary>
		public int Left;

		/// <summary>Tile Y of the bottom row of the tunnel.</summary>
		public int Floor;

		/// <summary>1 drills to the right, -1 to the left.</summary>
		public int Direction = 1;

		public bool Active;
		public string HeadName = "";
		public DrillStatus Status;
		public BlockReason Reason;

		/// <summary>Ticks spent in the current step, and how long the step lasts.</summary>
		public int Timer;
		public int Duration;

		/// <summary>Number of items in the cargo hold. Kept here so clients can show it without the full list.</summary>
		public long CargoCount;

		public MiningHeadItem Head => MiningHeadItem.Resolve(HeadName);

		/// <summary>How far the drill has glided toward the next column, in pixels.</summary>
		public float Offset => Status == DrillStatus.Moving && Duration > 0 ? 16f * Math.Min(Timer, Duration) / Duration : 0f;

		/// <summary>Top left of the body in world pixels.</summary>
		public Vector2 Position => new Vector2(Left * 16 + Direction * Offset, (Floor - BodyHeightTiles + 1) * 16);

		public Rectangle HitboxPixels => new Rectangle((int)Position.X, (int)Position.Y, WidthTiles * 16, BodyHeightTiles * 16);

		public Vector2 Center => Position + new Vector2(WidthTiles * 8, BodyHeightTiles * 8);

		public Rectangle BodyTiles => AreaAt(Left, Floor);

		/// <summary>Tiles no other drill may enter. A gliding drill also claims the column it is moving into.</summary>
		public Rectangle OccupiedTiles => Status == DrillStatus.Moving ? Rectangle.Union(BodyTiles, AreaAt(Left + Direction, Floor)) : BodyTiles;

		public int FrontColumn => Direction > 0 ? Left + WidthTiles : Left - 1;

		public static Rectangle AreaAt(int left, int floor) => new Rectangle(left, floor - BodyHeightTiles + 1, WidthTiles, BodyHeightTiles);

		public void Stop(DrillStatus status, BlockReason reason = BlockReason.None)
		{
			Status = status;
			Reason = reason;
			Timer = 0;
			Duration = 0;
		}
	}
}
