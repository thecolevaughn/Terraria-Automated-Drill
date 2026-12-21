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
		private const string Art = "AutomatedDrill/Assets/";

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

				Lighting.AddLight(drill.Center + new Vector2(drill.Direction * 24, 0), 0.75f, 0.62f, 0.38f);
				Lighting.AddLight(drill.Center + new Vector2(0, 20), 0.15f, 0.35f, 0.55f);

				// Exhaust under the hovering body.
				if (Main.GameUpdateCount % 5 == 0) {
					Dust dust = Dust.NewDustDirect(drill.Position + new Vector2(8, drill.BodyTiles.Height * 16 - 2), 32, 2, DustID.Torch, 0f, 1.2f, 120, default, 0.8f);
					dust.noGravity = true;
				}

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

					float tipX = drill.Direction > 0 ? drill.Position.X + Drill.WidthTiles * 16 + 10 : drill.Position.X - 12;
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
			foreach (Drill drill in DrillSystem.Drills.Values.Where(drill => screen.Intersects(drill.HitboxPixels))) {
				Draw(batch, drill);
			}

			DrawPlacementPreview(batch);
			batch.End();
		}

		private static void Draw(SpriteBatch batch, Drill drill)
		{
			Asset<Texture2D> body = Load(Art + "DrillBody");
			Asset<Texture2D> thruster = Load(Art + "Thruster");
			Asset<Texture2D> bit = Load(drill.Head.BitTexture);
			if (!body.IsLoaded || !thruster.IsLoaded || !bit.IsLoaded) {
				return;
			}

			bool right = drill.Direction > 0;
			SpriteEffects flip = right ? SpriteEffects.None : SpriteEffects.FlipHorizontally;
			int time = (int)Main.GameUpdateCount;

			// A gentle hover while idle, a rattle while cutting.
			var motion = new Vector2(0f, drill.Active ? (float)Math.Round(Math.Sin(time / 18.0) * 1.5) : 0f);
			if (drill.Status == DrillStatus.Drilling) {
				motion.X += (time / 2 % 2 == 0 ? 1 : -1) * 0.8f;
			}

			Vector2 origin = drill.Position + motion - Main.screenPosition;
			Point lightAt = drill.Center.ToTileCoordinates();
			Color light = Color.Lerp(Lighting.GetColor(lightAt), Color.White, drill.Active ? 0.25f : 0f);

			if (drill.Active) {
				Rectangle flame = thruster.Value.Frame(1, Frames, 0, time / 4 % Frames);
				batch.Draw(thruster.Value, origin + new Vector2(0, Drill.BodyHeightTiles * 16 - 4), flame, Color.White * 0.9f, 0f, Vector2.Zero, 1f, flip, 0f);
			}

			// The bit is centred on the tunnel and sits against the body's front face.
			int bitFrame = drill.Status switch {
				DrillStatus.Drilling => time / 2 % Frames,
				DrillStatus.Moving => time / 6 % Frames,
				_ => 0,
			};
			Rectangle source = bit.Value.Frame(1, Frames, 0, bitFrame);
			float tunnelCenter = drill.Floor * 16 + 16 - drill.Head.TunnelHeight * 8 - Main.screenPosition.Y + motion.Y;
			float bitX = right ? origin.X + Drill.WidthTiles * 16 - 6 : origin.X - source.Width + 6;
			var bitAt = new Vector2(bitX, tunnelCenter - source.Height / 2f);

			batch.Draw(body.Value, origin, body.Value.Frame(1, Frames, 0, drill.Active ? time / 10 % Frames : 0), light, 0f, Vector2.Zero, 1f, flip, 0f);
			batch.Draw(bit.Value, bitAt, source, light, 0f, Vector2.Zero, 1f, flip, 0f);

			// Status lamp: green working, red stuck, grey off.
			Color lamp = !drill.Active ? Color.Gray : drill.Status == DrillStatus.Blocked ? (time / 20 % 2 == 0 ? Color.Red : Color.DarkRed) : Color.LimeGreen;
			Vector2 lampAt = origin + new Vector2(right ? 10 : Drill.WidthTiles * 16 - 14, 4);
			batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)lampAt.X - 1, (int)lampAt.Y - 1, 6, 6), new Color(20, 20, 30));
			batch.Draw(TextureAssets.MagicPixel.Value, new Rectangle((int)lampAt.X, (int)lampAt.Y, 4, 4), lamp);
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
