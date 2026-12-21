using System;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Audio;
using Terraria.GameContent.UI.Elements;
using Terraria.ID;
using Terraria.Localization;
using Terraria.UI;

namespace AutomatedDrill.Common.UI
{
	/// <summary>The drill's window: controls on top, the head slot, then a scrolling grid of cargo.</summary>
	public sealed class DrillUIState : UIState
	{
		private const float PanelWidth = 500f;
		private const float PanelHeight = 404f;

		public Guid DrillId { get; private set; }

		private DraggablePanel _panel;
		private UIText _status;
		private UIText _cargo;
		private UIText _head;
		private UITextPanel<string> _toggle;
		private UITextPanel<string> _sort;
		private CargoGrid _grid;

		private static string Text(string key, params object[] args) => Language.GetTextValue("Mods.AutomatedDrill.UI." + key, args);

		public override void OnInitialize()
		{
			_panel = new DraggablePanel();
			_panel.Width.Set(PanelWidth, 0f);
			_panel.Height.Set(PanelHeight, 0f);
			// Low on the screen, so the drill and its tunnel stay in view above the window.
			_panel.HAlign = 0.5f;
			_panel.VAlign = 0.97f;
			_panel.BackgroundColor = new Color(30, 41, 64) * 0.95f;
			Append(_panel);

			var title = new UIText(Text("Title"), 1.1f);
			title.Left.Set(2, 0f);
			_panel.Append(title);

			UITextPanel<string> close = Button("X", -30f, -4f, 30f, () => DrillUISystem.Close());
			close.Left.Set(-30f, 1f);

			_status = Label(30f, 0.85f);
			_cargo = Label(52f, 0.8f);

			var slot = new HeadSlot(this);
			slot.Top.Set(74f, 0f);
			_panel.Append(slot);

			_head = Label(84f, 0.8f);
			_head.Left.Set(52f, 0f);

			_toggle = Button(Text("Start"), 0f, 126f, 72f, () => {
				if (DrillSystem.Drills.TryGetValue(DrillId, out Drill drill)) {
					DrillClient.SetActive(DrillId, !drill.Active);
				}
			});
			Button(Text("Turn"), 77f, 126f, 118f, () => DrillClient.TurnAround(DrillId));
			_sort = Button("", 200f, 126f, 108f, () => _grid.CycleSort());
			Button(Text("TakeAll"), 313f, 126f, 82f, () => DrillClient.TakeAll(DrillId));
			Button(Text("PickUp"), 400f, 126f, 76f, () => {
				Guid id = DrillId;
				DrillUISystem.Close();
				DrillClient.PickUp(id);
			});

			var scrollbar = new UIScrollbar();
			scrollbar.Left.Set(-20f, 1f);
			scrollbar.Top.Set(172f, 0f);
			scrollbar.Height.Set(CargoGrid.VisibleRows * CargoGrid.SlotSize - 8f, 0f);
			_panel.Append(scrollbar);

			_grid = new CargoGrid(this, scrollbar);
			_grid.Top.Set(166f, 0f);
			_panel.Append(_grid);
		}

		private UIText Label(float top, float scale)
		{
			var label = new UIText("", scale);
			label.Top.Set(top, 0f);
			label.Left.Set(2, 0f);
			_panel.Append(label);
			return label;
		}

		private UITextPanel<string> Button(string text, float left, float top, float width, Action click)
		{
			var button = new UITextPanel<string>(text, 0.75f);
			button.SetPadding(8f);
			button.Left.Set(left, 0f);
			button.Top.Set(top, 0f);
			button.Width.Set(width, 0f);
			button.Height.Set(30f, 0f);
			button.OnLeftClick += (_, _) => {
				SoundEngine.PlaySound(SoundID.MenuTick);
				click();
			};
			button.OnMouseOver += (_, element) => ((UIPanel)element).BorderColor = new Color(255, 231, 120);
			button.OnMouseOut += (_, element) => ((UIPanel)element).BorderColor = Color.Black;
			_panel.Append(button);
			return button;
		}

		public void Bind(Guid id)
		{
			DrillId = id;
			_grid?.Reset();
		}

		public override void Update(GameTime gameTime)
		{
			base.Update(gameTime);
			if (!DrillSystem.Drills.TryGetValue(DrillId, out Drill drill)) {
				return;
			}

			_status.SetText(Describe(drill));
			_cargo.SetText(Text("Cargo", drill.CargoCount.ToString("N0"), _grid.EntryCount));
			_head.SetText(Text("HeadStats", drill.Head.DisplayName.Value, drill.Head.TunnelHeight, drill.Head.PickPower));
			_toggle.SetText(Text(drill.Active ? "Stop" : "Start"));
			_sort.SetText(Text("Sort" + _grid.Sort));
		}

		/// <summary>One line saying what the drill is doing, or why it is not.</summary>
		public static string Describe(Drill drill)
		{
			string side = Text(drill.Direction > 0 ? "Right" : "Left");
			return drill.Status switch {
				DrillStatus.Drilling => Text("Drilling", side),
				DrillStatus.Moving => Text("Moving", side),
				DrillStatus.Blocked => Text("Blocked" + drill.Reason),
				_ => Text(drill.Active ? "Starting" : "Off", side),
			};
		}

		/// <summary>A panel that can be moved by dragging any empty part of it.</summary>
		private sealed class DraggablePanel : UIPanel
		{
			private Vector2? _grab;

			public override void LeftMouseDown(UIMouseEvent evt)
			{
				base.LeftMouseDown(evt);
				if (evt.Target == this) {
					_grab = evt.MousePosition - new Vector2(Left.Pixels, Top.Pixels);
				}
			}

			public override void LeftMouseUp(UIMouseEvent evt)
			{
				base.LeftMouseUp(evt);
				_grab = null;
			}

			public override void Update(GameTime gameTime)
			{
				base.Update(gameTime);
				if (ContainsPoint(Main.MouseScreen)) {
					Main.LocalPlayer.mouseInterface = true;
				}

				if (_grab is Vector2 grab) {
					Left.Set(Main.mouseX - grab.X, 0f);
					Top.Set(Main.mouseY - grab.Y, 0f);
					Recalculate();
				}
			}

			protected override void DrawSelf(SpriteBatch spriteBatch)
			{
				base.DrawSelf(spriteBatch);
				if (ContainsPoint(Main.MouseScreen)) {
					Main.LocalPlayer.mouseInterface = true;
				}
			}
		}
	}
}
