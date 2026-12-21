using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AutomatedDrill.Common.Drills;
using AutomatedDrill.Common.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Terraria;
using Terraria.Chat;
using Terraria.GameContent.UI.Elements;
using Terraria.GameInput;
using Terraria.ID;
using Terraria.IO;
using Terraria.ModLoader;
using Terraria.UI;
using Terraria.UI.Chat;
using Terraria.Utilities;

namespace AutomatedDrillTests
{
	/// <summary>
	/// Plays the game for us. DRILL_DEMO picks a script; the script moves a virtual mouse and presses real
	/// buttons, so clicks travel the same code a person's would. Screenshots come from the game's own frame.
	/// </summary>
	[Autoload(Side = ModSide.Client)]
	public sealed partial class Driver : ModSystem
	{
		private static string _script;
		private static IEnumerator _steps;
		private static int _wait = 120;
		private static readonly List<string> Lines = new();
		private static int _failures;

		// Virtual input, applied every tick.
		private static bool _controlling;
		private static Vector2 _mouse;
		private static bool _left, _right, _walkRight, _walkLeft;

		private static readonly FieldInfo OriginalMouseX = typeof(PlayerInput).GetField("_originalMouseX", BindingFlags.NonPublic | BindingFlags.Static);
		private static readonly FieldInfo OriginalMouseY = typeof(PlayerInput).GetField("_originalMouseY", BindingFlags.NonPublic | BindingFlags.Static);

		public static string Script => _script;

		private static Player Me => Main.LocalPlayer;

		private static string OutputDir => Environment.GetEnvironmentVariable("DRILL_SHOTS") ?? Path.Combine(Main.SavePath, "shots");

		public override void Load()
		{
			_script = Environment.GetEnvironmentVariable("DRILL_DEMO");
			if (!string.IsNullOrEmpty(_script)) {
				Main.OnPostDraw += AfterDraw;
			}
		}

		public override void Unload()
		{
			Main.OnPostDraw -= AfterDraw;
			_steps = null;
		}

		public override void PostSetupContent()
		{
			if (string.IsNullOrEmpty(_script)) {
				return;
			}

			// A throwaway character in the sandbox save folder.
			string name = Environment.GetEnvironmentVariable("DRILL_PLAYER") ?? "Driller";
			Directory.CreateDirectory(Main.PlayerPath);
			string path = Path.Combine(Main.PlayerPath, name + ".plr");
			if (!File.Exists(path)) {
				var player = new Player { name = name };
				var file = new PlayerFileData(path, cloudSave: false) {
					Metadata = FileMetadata.FromCurrentSettings(FileType.Player),
					Player = player,
				};
				Player.SavePlayer(file);
			}
		}

		public override void OnWorldLoad()
		{
			if (!string.IsNullOrEmpty(_script)) {
				_steps = null;
				_wait = 120;
				Log($"world loaded, script '{_script}'");
			}
		}

		public override void PostUpdateInput()
		{
			if (!_controlling || Main.gameMenu) {
				return;
			}

			// Two clients cannot both be the focused window, and controls are ignored without focus.
			Main.hasFocus = true;
			int x = (int)_mouse.X;
			int y = (int)_mouse.Y;

			// Some mod sets read the hardware mouse again later in the tick. For those runs, move the real cursor
			// along with the virtual one. Opt in only: it takes over the pointer while the test is running.
			if (Environment.GetEnvironmentVariable("DRILL_REAL_MOUSE") == "1") {
				Microsoft.Xna.Framework.Input.Mouse.SetPosition(x, y);
			}
			Main.mouseX = x;
			Main.mouseY = y;
			PlayerInput.MouseX = x;
			PlayerInput.MouseY = y;
			OriginalMouseX.SetValue(null, x);
			OriginalMouseY.SetValue(null, y);
			Main.mouseLeft = PlayerInput.Triggers.Current.MouseLeft = _left;
			Main.mouseRight = PlayerInput.Triggers.Current.MouseRight = _right;
			PlayerInput.Triggers.Current.Right = _walkRight;
			PlayerInput.Triggers.Current.Left = _walkLeft;
		}

		public override void PostUpdateEverything()
		{
			if (string.IsNullOrEmpty(_script) || Main.gameMenu) {
				return;
			}

			_controlling = true;
			Protect();
			if (_wait > 0) {
				_wait--;
				return;
			}

			try {
				_steps ??= Choose();
				if (!_steps.MoveNext()) {
					Finish();
				}
				else if (_steps.Current is int ticks) {
					_wait = ticks;
				}
			}
			catch (Exception e) {
				Check("script ran without errors", false, e.ToString());
				Finish();
			}
		}

		private static IEnumerator Choose() => _script switch {
			"ui" => UiScript(),
			"gif" => GifScript(),
			"mp-a" => MultiplayerFirst(),
			"mp-b" => MultiplayerSecond(),
			_ => throw new ArgumentException("unknown script " + _script),
		};

		/// <summary>Keep the actor alive and the stage free of monsters.</summary>
		private static void Protect()
		{
			Me.statLife = Me.statLifeMax2;
			Me.immune = true;
			Me.immuneTime = 2;
			Me.immuneNoBlink = true;
			Me.breath = Me.breathMax;
			Me.lavaTime = 600;
		}

		private static void Finish()
		{
			Log(_failures == 0 ? "ALL PASSED" : $"{_failures} FAILED");
			WriteLog();
			// A graceful exit can hang inside the game loop. Nothing here needs saving.
			System.Diagnostics.Process.GetCurrentProcess().Kill();
		}

		// ------------------------------------------------------------------ reporting

		private static void Log(string line)
		{
			Lines.Add(line);
			WriteLog();
		}

		private static void WriteLog()
		{
			string path = Environment.GetEnvironmentVariable("DRILL_TEST_OUT");
			if (path is not null) {
				File.WriteAllLines(path, Lines);
			}
		}

		private static void Check(string name, bool passed, string detail = "")
		{
			if (!passed) {
				_failures++;
			}

			Log($"{(passed ? "pass" : "FAIL")}  {name}{(detail.Length > 0 ? "  [" + detail + "]" : "")}");
		}

		// ------------------------------------------------------------------ input

		private static void MoveTo(Vector2 screen) => _mouse = screen;

		private static Vector2 OnScreen(Vector2 world) => world - Main.screenPosition;

		private static Vector2 TileOnScreen(int x, int y) => OnScreen(new Vector2(x * 16 + 8, y * 16 + 8));

		private static IEnumerator ClickAt(Vector2 screen, bool right = false, int hold = 3)
		{
			MoveTo(screen);
			yield return 4;
			if (right) {
				_right = true;
			}
			else {
				_left = true;
			}

			yield return hold;
			_left = _right = false;
			yield return 8;
		}

		// ------------------------------------------------------------------ finding UI

		private static UIElement Window => (UIElement)typeof(DrillUISystem).GetField("_state", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null);

		private static IEnumerable<UIElement> Walk(UIElement root)
		{
			yield return root;
			var children = (List<UIElement>)typeof(UIElement).GetField("Elements", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(root);
			foreach (UIElement child in children) {
				foreach (UIElement descendant in Walk(child)) {
					yield return descendant;
				}
			}
		}

		private static Vector2 Center(UIElement element) => element.GetDimensions().Center();

		private static Vector2 Button(string label)
		{
			UIElement button = Walk(Window).OfType<UITextPanel<string>>().FirstOrDefault(panel => panel.Text == label)
				?? throw new InvalidOperationException("no button " + label);
			return Center(button);
		}

		private static Vector2 CargoSlot(int index)
		{
			UIElement grid = Walk(Window).First(element => element is CargoGrid);
			CalculatedStyle area = grid.GetDimensions();
			return new Vector2(area.X + (index % CargoGrid.Columns + 0.4f) * CargoGrid.SlotSize, area.Y + (index / CargoGrid.Columns + 0.4f) * CargoGrid.SlotSize);
		}

		private static Vector2 HeadSlotPosition() => Center(Walk(Window).First(element => element is HeadSlot));

		/// <summary>What pressing Enter in the chat box does (both types involved are internal to tModLoader).</summary>
		private static void Chat(string text)
		{
			Assembly game = typeof(ModLoader).Assembly;
			object caller = Activator.CreateInstance(game.GetType("Terraria.ModLoader.ChatCommandCaller"), nonPublic: true);
			MethodInfo handle = game.GetType("Terraria.ModLoader.CommandLoader").GetMethod("HandleCommand", BindingFlags.NonPublic | BindingFlags.Static);
			if ((bool)handle.Invoke(null, new[] { text, caller })) {
				return;
			}

			ChatMessage message = ChatManager.Commands.CreateOutgoingMessage(text);
			if (Main.netMode == NetmodeID.MultiplayerClient) {
				ChatHelper.SendChatMessageFromClient(message);
			}
			else {
				ChatManager.Commands.ProcessIncomingMessage(message, Main.myPlayer);
			}
		}

		// ------------------------------------------------------------------ screenshots and recording

		private static string _pendingShot;
		// Recording crops _recordArea out of the frame and enlarges it _recordScale times without smoothing,
		// so a close up of the world and a full size view of the window can share one frame size.
		private static bool _recording;
		private static Rectangle _recordArea;
		private static int _recordScale = 1;
		private static int _recordEvery = 3;
		private static int _lastRecordedTick = -1000;
		private static Point _frameSize;
		private static Vector2? _camera;
		private static readonly List<Color[]> Frames = new();

		private static void Shot(string name) => _pendingShot = name;

		/// <summary>Holds the view still (or lets it follow the player again when null).</summary>
		public override void ModifyScreenPosition()
		{
			if (_camera is Vector2 camera) {
				Main.screenPosition = camera;
			}
		}

		private static Color[] Enlarge(Color[] source, int width, int height, int scale)
		{
			if (scale == 1) {
				return source;
			}

			var result = new Color[width * scale * height * scale];
			for (int y = 0; y < height * scale; y++) {
				for (int x = 0; x < width * scale; x++) {
					result[y * width * scale + x] = source[y / scale * width + x / scale];
				}
			}

			return result;
		}

		private static void AfterDraw(GameTime time)
		{
			if (Main.gameMenu || Main.dedServ) {
				return;
			}

			GraphicsDevice device = Main.instance.GraphicsDevice;
			int width = device.PresentationParameters.BackBufferWidth;
			int height = device.PresentationParameters.BackBufferHeight;

			if (_recording && (int)Main.GameUpdateCount - _lastRecordedTick >= _recordEvery) {
				_lastRecordedTick = (int)Main.GameUpdateCount;
				var frame = new Color[_recordArea.Width * _recordArea.Height];
				device.GetBackBufferData(_recordArea, frame, 0, frame.Length);
				Frames.Add(Enlarge(frame, _recordArea.Width, _recordArea.Height, _recordScale));
				_frameSize = new Point(_recordArea.Width * _recordScale, _recordArea.Height * _recordScale);
			}

			if (_pendingShot is not null) {
				var data = new Color[width * height];
				device.GetBackBufferData(data);
				SavePng(Path.Combine(OutputDir, _pendingShot + ".png"), data, width, height);
				_pendingShot = null;
			}
		}

		private static void SavePng(string path, Color[] data, int width, int height)
		{
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			for (int i = 0; i < data.Length; i++) {
				data[i].A = 255;
			}

			using var texture = new Texture2D(Main.instance.GraphicsDevice, width, height);
			texture.SetData(data);
			using FileStream stream = File.Create(path);
			texture.SaveAsPng(stream, width, height);
		}

		private static void WriteFrames(string folder)
		{
			for (int i = 0; i < Frames.Count; i++) {
				SavePng(Path.Combine(OutputDir, folder, $"frame{i:D4}.png"), Frames[i], _frameSize.X, _frameSize.Y);
			}

			Log($"wrote {Frames.Count} frames");
			Frames.Clear();
		}
	}

	/// <summary>No monsters while the driver is at work.</summary>
	public sealed class QuietStage : GlobalNPC
	{
		public override void EditSpawnRate(Player player, ref int spawnRate, ref int maxSpawns)
		{
			if (Environment.GetEnvironmentVariable("DRILL_DEMO") is not null || Environment.GetEnvironmentVariable("DRILL_TEST") is not null) {
				maxSpawns = 0;
			}
		}
	}
}
