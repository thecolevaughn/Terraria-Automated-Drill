using System;
using System.Collections.Generic;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Net;
using Microsoft.Xna.Framework;
using Terraria;
using Terraria.Audio;
using Terraria.ID;
using Terraria.Localization;
using Terraria.ModLoader;
using Terraria.UI;

namespace AutomatedDrill.Common.UI
{
	/// <summary>Opens the drill window on right click and closes it when it no longer makes sense.</summary>
	[Autoload(Side = ModSide.Client)]
	public sealed class DrillUISystem : ModSystem
	{
		private static UserInterface _interface;
		private static DrillUIState _state;
		private static GameTime _lastUpdate;

		/// <summary>The drill under the cursor, if any.</summary>
		public static Guid? Hovered { get; private set; }

		public static bool IsOpen => _interface?.CurrentState is not null;

		public override void Load()
		{
			_interface = new UserInterface();
			_state = new DrillUIState();
		}

		public override void Unload()
		{
			_interface = null;
			_state = null;
		}

		public override void OnWorldUnload()
		{
			_interface?.SetState(null);
			Hovered = null;
		}

		public static void Open(Guid id)
		{
			if (IsOpen) {
				Close(false);
			}

			_state.Activate();
			_state.Bind(id);
			_interface.SetState(_state);
			Main.playerInventory = true;
			Main.LocalPlayer.chest = -1;
			Main.npcChatText = "";
			Main.LocalPlayer.SetTalkNPC(-1);
			Recipe.FindRecipes();
			DrillClient.OpenStorage(id);
			SoundEngine.PlaySound(SoundID.MenuOpen);
		}

		public static void Close(bool sound = true)
		{
			if (!IsOpen) {
				return;
			}

			DrillClient.CloseStorage(_state.DrillId);
			_interface.SetState(null);
			if (sound) {
				SoundEngine.PlaySound(SoundID.MenuClose);
			}
		}

		/// <summary>Called once per tick for the local player, before items are used.</summary>
		public static void HandleWorldMouse(Player player)
		{
			Hovered = null;
			if (player.dead || player.mouseInterface) {
				return;
			}

			Drill drill = DrillSystem.DrillAt(Main.MouseWorld);
			if (drill is null) {
				return;
			}

			Hovered = drill.Id;
			if (Main.mouseRight && Main.mouseRightRelease && DrillActions.InReach(player, drill.Center)) {
				Main.mouseRightRelease = false;
				if (IsOpen && _state.DrillId == drill.Id) {
					Close();
				}
				else {
					Open(drill.Id);
				}
			}
		}

		public override void UpdateUI(GameTime gameTime)
		{
			_lastUpdate = gameTime;
			if (!IsOpen) {
				return;
			}

			Player player = Main.LocalPlayer;
			if (!Main.playerInventory || player.chest != -1 || player.talkNPC != -1
				|| !DrillSystem.Drills.TryGetValue(_state.DrillId, out Drill drill)
				|| !DrillActions.InReach(player, drill.Center, DrillActions.ControlRange)) {
				Close();
				return;
			}

			_interface.Update(gameTime);
		}

		public override void ModifyInterfaceLayers(List<GameInterfaceLayer> layers)
		{
			int index = layers.FindIndex(layer => layer.Name.Equals("Vanilla: Mouse Text"));
			if (index < 0) {
				return;
			}

			layers.Insert(index, new LegacyGameInterfaceLayer("AutomatedDrill: Drill", () => {
				if (IsOpen && _lastUpdate is not null) {
					_interface.Draw(Main.spriteBatch, _lastUpdate);
				}

				if (Hovered is Guid id && DrillSystem.Drills.TryGetValue(id, out Drill drill) && !Main.LocalPlayer.mouseInterface) {
					Main.instance.MouseText(Language.GetTextValue("Mods.AutomatedDrill.UI.Hover",
						DrillUIState.Describe(drill), drill.CargoCount.ToString("N0")));
				}

				return true;
			}, InterfaceScaleType.UI));
		}
	}
}
