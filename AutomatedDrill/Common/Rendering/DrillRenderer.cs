using System;
using System.Linq;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Content.Items;
using AutomatedDrill.Content.Items.Heads;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ReLogic.Content;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent;
using Terraria.ID;
using Terraria.ModLoader;

namespace AutomatedDrill.Common.Rendering
{
	/// <summary>Draws the drills and everything you see and hear while they work. Never runs on a server.</summary>
	[Autoload(Side = ModSide.Client)]
	public sealed class DrillRenderer : ModSystem
	{
		private const int Frames = 4;
		private const int SmokeFrames = 16;
		private const string Art = "AutomatedDrill/Assets/";

		// The body sprite is one tile taller than the body, so the smokestack can rise above it.
		private const int BodyHeadroom = 16;

		// How far a bit's collar tucks into the front of the body.
		private const int BitOverlap = 8;

		// Spots on the sprites, in pixels, for a drill facing right. Facing left mirrors them.
		private static readonly Vector2 StackMouth = new(9f, -14f);
		private static readonly Vector2 SmokeAnchor = new(56f, 76f);
		private static readonly Vector2 Lamp = new(32f, -6f);

		private static Asset<Texture2D> Load(string path) => ModContent.Request<Texture2D>(path);

		/// <summary>Sparks, dust, light and noise for drills near the player.</summary>
		public override void PostUpdateEverything()
		{
			if (Main.gameMenu) {
				return;
			}

			foreach (Drill drill in DrillSystem.Drills.Values) {
				if (Vector2.DistanceSquared(drill.Center, Main.LocalPlayer.Center) > 1600f * 1600f) {
					continue;
				}

				if (!drill.Active) {
					continue;
				}

				Lighting.AddLight(drill.Center + new Vector2(drill.Direction * 32, 0), 1.05f, 0.9f, 0.6f);

				// The firebox glows.
				Lighting.AddLight(drill.Center + new Vector2(-drill.Direction * 8, 4), 0.45f, 0.28f, 0.1f);

				if (drill.Status != DrillStatus.Drilling) {
					continue;
				}

				MiningHeadItem head = drill.Head;
				uint beat = Main.GameUpdateCount + (uint)Math.Abs(drill.Id.GetHashCode() % 7);
				if (beat % 6 == 0) {
					int y = drill.Floor - Main.rand.Next(head.TunnelHeight);
					if (WorldGen.InWorld(drill.FrontColumn, y) && Main.tile[drill.FrontColumn, y].HasTile) {
						// fail + effectOnly: the tile's own dust and crack sound, with no change to the world.
						WorldGen.KillTile(drill.FrontColumn, y, fail: true, effectOnly: true);
					}

					float tipX = drill.Direction > 0 ? drill.Position.X + Drill.WidthTiles * 16 + 22 : drill.Position.X - 22;
					Dust spark = Dust.NewDustDirect(new Vector2(tipX, drill.Center.Y - 8), 4, 16, DustID.MinecartSpark, -drill.Direction * 2f, -1f);
					spark.noGravity = true;
				}

				if (beat % 24 == 0) {
					SoundEngine.PlaySound(SoundID.Item23 with { Volume = 0.3f, MaxInstances = 3 }, drill.Center);
				}
			}
		}

		public override void PostDrawTiles()
		{
			SpriteBatch batch = Main.spriteBatch;
			batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp, DepthStencilState.None,
				Main.Rasterizer, null, Main.GameViewMatrix.TransformationMatrix);

			var screen = new Rectangle((int)Main.screenPosition.X - 128, (int)Main.screenPosition.Y - 128, Main.screenWidth + 256, Main.screenHeight + 256);
			Drill[] visible = DrillSystem.Drills.Values.Where(drill => screen.Intersects(drill.HitboxPixels)).ToArray();
			foreach (Drill drill in visible) {
				Draw(batch, drill);
			}

			// Smoke and steam last, so they hang in front of every block and drill.
			foreach (Drill drill in visible) {
				DrawSmoke(batch, drill);
			}

			DrawPlacementPreview(batch);
			batch.End();
		}

		private static void Draw(SpriteBatch batch, Drill drill)
		{
			Asset<Texture2D> body = Load(Art + "DrillBody");
			Asset<Texture2D> bit = Load(drill.Head.BitTexture);
			if (!body.IsLoaded || !bit.IsLoaded) {
				return;
			}

			bool right = drill.Direction > 0;
			SpriteEffects flip = right ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
			int time = (int)Main.GameUpdateCount;

			Vector2 origin = BodyOrigin(drill);
			Point lightAt = drill.Center.ToTileCoordinates();
			Color light = Color.Lerp(Lighting.GetColor(lightAt), Color.White, drill.Active ? 0.25f : 0f);

			// The bit is centred on the tunnel and tucks into the body's front face.
			int bitFrame = drill.Status switch {
				DrillStatus.Drilling => time / 2 % Frames,
				DrillStatus.Moving => time / 6 % Frames,
				_ => 0,
			};
			Rectangle source = bit.Value.Frame(1, Frames, 0, bitFrame);
			float tunnelCenter = drill.Floor * 16 + 16 - drill.Head.TunnelHeight * 8 - Main.screenPosition.Y;
			float bitX = right ? origin.X + Drill.WidthTiles * 16 - BitOverlap : origin.X - source.Width + BitOverlap;
			var bitAt = new Vector2(bitX, tunnelCenter - source.Height / 2f);

			// The treads roll while the drill glides to the next column.
			int bodyFrame = drill.Status == DrillStatus.Moving ? time / 2 % Frames : 0;
			batch.Draw(body.Value, origin - new Vector2(0, BodyHeadroom), body.Value.Frame(1, Frames, 0, bodyFrame), light, 0f, Vector2.Zero, 1f, flip, 0f);
			batch.Draw(bit.Value, bitAt, source, light, 0f, Vector2.Zero, 1f, flip, 0f);

			// Status lamp: green working, red stuck, grey off.
			Color lamp = !drill.Active ? Color.Gray : drill.Status == DrillStatus.Blocked ? (time / 20 % 2 == 0 ? Color.Red : Color.DarkRed) : Color.LimeGreen;
			Vector2 lampAt = origin + new Vector2(right ? Lamp.X : Drill.WidthTiles * 16 - Lamp.X - 4, Lamp.Y);
			batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)lampAt.X - 1, (int)lampAt.Y - 1, 6, 6), new Color(20, 20, 30));
			batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)lampAt.X, (int)lampAt.Y, 4, 4), lamp);
		}

		/// <summary>Top left of the body on screen. It shudders while it cuts.</summary>
		private static Vector2 BodyOrigin(Drill drill)
		{
			float shudder = drill.Status == DrillStatus.Drilling ? ((int)Main.GameUpdateCount / 2 % 2 == 0 ? 0.8f : -0.8f) : 0f;
			return drill.Position + new Vector2(shudder, 0f) - Main.screenPosition;
		}

		/// <summary>
		/// Coal smoke from the stack and steam from the whistle while the drill runs. It is drawn after the
		/// tiles, so it hangs in front of the blocks above the tunnel instead of being hidden by them.
		/// </summary>
		private static void DrawSmoke(SpriteBatch batch, Drill drill)
		{
			Asset<Texture2D> smoke = Load(Art + "Smoke");
			if (!drill.Active || !smoke.IsLoaded) {
				return;
			}

			bool right = drill.Direction > 0;
			Vector2 origin = BodyOrigin(drill);
			Rectangle source = smoke.Value.Frame(1, SmokeFrames, 0, (int)((Main.GameUpdateCount / 5 + (uint)Math.Abs(drill.Id.GetHashCode() % SmokeFrames)) % SmokeFrames));

			// The anchor is the stack mouth inside the frame; mirror both for a drill facing left.
			Vector2 mouth = origin + (right ? StackMouth : new Vector2(Drill.WidthTiles * 16 - StackMouth.X, StackMouth.Y));
			Vector2 anchor = right ? SmokeAnchor : new Vector2(source.Width - SmokeAnchor.X, SmokeAnchor.Y);
			SpriteEffects flip = right ? SpriteEffects.None : SpriteEffects.FlipHorizontally;

			// Light it from where the stack is: the blocks above are dark, and the plume should not be.
			Color light = Color.Lerp(Lighting.GetColor((mouth + Main.screenPosition).ToTileCoordinates()), Color.White, 0.4f);
			batch.Draw(smoke.Value, mouth - anchor, source, light, 0f, Vector2.Zero, 1f, flip, 0f);
		}

		/// <summary>While holding a drill, outline where it would go: green if it fits.</summary>
		private static void DrawPlacementPreview(SpriteBatch batch)
		{
			if (Main.LocalPlayer.HeldItem?.ModItem is not DrillItem || Main.LocalPlayer.mouseInterface || Main.playerInventory && Main.mouseItem.IsAir) {
				return;
			}

			int x = Player.tileTargetX;
			int y = Player.tileTargetY;
			if (!WorldGen.InWorld(x, y, 50)) {
				return;
			}

			bool fits = DrillActions.CheckPlacement(x, y) is null && DrillActions.InReach(Main.LocalPlayer, new Vector2(x * 16 + 8, y * 16 + 8));
			Rectangle area = Drill.AreaAt(x - 1, y);
			var pixels = new Rectangle(area.X * 16 - (int)Main.screenPosition.X, area.Y * 16 - (int)Main.screenPosition.Y, area.Width * 16, area.Height * 16);
			Color color = fits ? Color.LimeGreen : Color.OrangeRed;
			Texture2D pixel = TextureAssets.MagicPixel.Value;
			batch.Draw(pixel, pixels, color * 0.2f);
			batch.Draw(pixel, new Rectangle(pixels.X, pixels.Y, pixels.Width, 2), color * 0.8f);
			batch.Draw(pixel, new Rectangle(pixels.X, pixels.Bottom - 2, pixels.Width, 2), color * 0.8f);
			batch.Draw(pixel, new Rectangle(pixels.X, pixels.Y, 2, pixels.Height), color * 0.8f);
			batch.Draw(pixel, new Rectangle(pixels.Right - 2, pixels.Y, 2, pixels.Height), color * 0.8f);
		}
	}
}
