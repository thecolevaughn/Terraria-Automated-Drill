using System;
using System.Collections;
using System.Collections.Generic;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.UI;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.ModLoader;

namespace AutomatedDrillTests
{
	/// <summary>
	/// The recorded playthrough shown in the README. It is real gameplay: the script only moves the mouse,
	/// walks the character and holds the camera still between cuts.
	/// </summary>
	public sealed partial class Driver
	{
		// Both views come out as 800x500 frames. The close up is enlarged twice; the window view is 1:1.
		private static readonly Rectangle CloseUp = new(600, 325, 400, 250);
		private static readonly Rectangle WindowView = new(400, 395, 800, 500);

		private static void ShowCloseUp(Drill drill)
		{
			_recordArea = CloseUp;
			_recordScale = 2;
			// Drill a little left of the middle: room behind for the player, room ahead for the rock.
			_camera = drill.Center - new Vector2(CloseUp.X + 160, CloseUp.Y + 135);
		}

		private static void ShowWindow(Drill drill)
		{
			_recordArea = WindowView;
			_recordScale = 1;
			_camera = drill.Center - new Vector2(800, 440);
		}

		/// <summary>Moves the cursor smoothly, then clicks, so a viewer can follow it.</summary>
		private static IEnumerable<object> GlideClick(Func<Vector2> target, bool right = false)
		{
			foreach (var step in Glide(target)) yield return step;
			foreach (var step in Each(ClickAt(target(), right))) yield return step;
		}

		private static IEnumerable<object> Glide(Func<Vector2> target)
		{
			Vector2 from = _mouse;
			for (int i = 1; i <= 15; i++) {
				float t = i / 15f;
				MoveTo(Vector2.Lerp(from, target(), t * t * (3 - 2 * t)));
				yield return 1;
			}
		}

		/// <summary>Lets time pass while the player strolls along behind the drill, cutting to a new shot as needed.</summary>
		private static IEnumerable<object> Follow(Drill drill, int ticks)
		{
			for (int i = 0; i < ticks; i++) {
				float gap = (drill.Center.X - Me.Center.X) * drill.Direction;
				_walkRight = gap > 96f;
				if (drill.Center.X - _camera.Value.X > CloseUp.X + 310) {
					ShowCloseUp(drill);
				}

				// Rest the cursor outside the shot, where it cannot hover anything in view.
				MoveTo(new Vector2(CloseUp.Right + 40, CloseUp.Y - 40));
				yield return 1;
			}

			_walkRight = false;
		}

		private static void CloseWindow()
		{
			DrillUISystem.Close(sound: false);
			Main.playerInventory = false;
		}

		private static IEnumerable<object> Open(Drill drill)
		{
			// Recording pauses for the click itself, or one frame would catch the window in the close up.
			foreach (var step in Glide(() => OnScreen(drill.Center))) yield return step;
			_recording = false;
			foreach (var step in Each(ClickAt(OnScreen(drill.Center), right: true))) yield return step;
			ShowWindow(drill);
			yield return 2;
			_recording = true;
		}

		private static IEnumerable<object> Refit<T>(Drill drill) where T : MiningHeadItem
		{
			foreach (var step in Open(drill)) yield return step;
			yield return 30;
			Main.mouseItem = new Item(ModContent.ItemType<T>());
			foreach (var step in GlideClick(HeadSlotPosition)) yield return step;
			yield return 35;
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();
			CloseWindow();
			ShowCloseUp(drill);
		}

		private static IEnumerator GifScript()
		{
			Stage.Build();
			Outfit();
			Teleport(Stage.PlayerStart);
			Main.mapStyle = 0;
			yield return 150;

			Point target = DeployTile;
			_camera = new Vector2(target.X * 16 + 8, target.Y * 16) - new Vector2(CloseUp.X + 190, CloseUp.Y + 135);
			yield return 20;
			MoveTo(new Vector2(CloseUp.X + 120, CloseUp.Y + 50));
			_recordArea = CloseUp;
			_recordScale = 2;
			_recordEvery = 6;
			_recording = true;
			yield return 25;

			// Place it, look inside, switch it on.
			foreach (var step in GlideClick(() => TileOnScreen(target.X, target.Y))) yield return step;
			yield return 25;
			Drill drill = OnlyDrill;
			foreach (var step in Open(drill)) yield return step;
			yield return 25;
			foreach (var step in GlideClick(() => Button("Start"))) yield return step;
			yield return 25;
			CloseWindow();
			ShowCloseUp(drill);
			foreach (var step in Follow(drill, 150)) yield return step;

			// Faster head: straight through the ore and the lava pocket.
			foreach (var step in Refit<AdvancedHead>(drill)) yield return step;
			foreach (var step in Follow(drill, 110)) yield return step;

			// Wider head: a five tall hall, breaking into the water above.
			foreach (var step in Refit<WideHead>(drill)) yield return step;
			foreach (var step in Follow(drill, 170)) yield return step;

			// Everything it dug up is inside.
			foreach (var step in Open(drill)) yield return step;
			yield return 45;
			foreach (var step in GlideClick(() => CargoSlot(1))) yield return step;
			yield return 30;
			Me.inventory[10] = Main.mouseItem.Clone();
			Main.mouseItem.TurnToAir();
			Me.inventory[58].TurnToAir();
			foreach (var step in GlideClick(() => Button("Take all"))) yield return step;
			yield return 70;

			_recording = false;
			Check("recorded a playthrough", Frames.Count > 100, $"{Frames.Count} frames");
			Check("the drill travelled", drill.Left - (Stage.Face - 4) > 12, $"columns={drill.Left - (Stage.Face - 4)}");
			WriteFrames("frames");
		}
	}
}
