using Godot;

/// <summary>
/// The main menu. Everything works with the mouse, or with the arrow keys + Enter/Space
/// (Godot's focus navigation: ui_up/down/left/right and ui_accept), Escape goes back.
/// </summary>
public partial class MainMenu : Control
{
	private static readonly Vector2I MinimumWindowSize = new(960, 540);

	// Background world (tile sources, see Ground_Tileset / AboveGround_Tileset)
	private const int TileSize = 16;
	private const int BedrockSource = 0;
	private const int JungleGrassSource = 3;
	private const int JungleLeavesSource = 0;
	private const int BushChancePercent = 12;

	/// <summary>The scene loaded when pressing "Play the game"</summary>
	[Export(PropertyHint.File, "*.tscn")]
	public string GameScenePath = "res://maps/main.tscn";

	private Control _mainPanel;
	private Control _settingsPanel;

	private Button _playButton;
	private Button _settingsButton;
	private CheckButton _autoAimToggle;
	private HSlider _gameSpeedSlider;
	private Label _gameSpeedValue;

	private TileMapLayer _ground;
	private TileMapLayer _foliage;
	private readonly RandomNumberGenerator _random = new();
	private int _worldCols;
	private int _worldRows;


	public override void _Ready()
	{
		DisplayServer.WindowSetMinSize(MinimumWindowSize);

		_mainPanel = GetNode<Control>("MainPanel");
		_settingsPanel = GetNode<Control>("SettingsPanel");

		_playButton = GetNode<Button>("%PlayButton");
		_settingsButton = GetNode<Button>("%SettingsButton");
		_autoAimToggle = GetNode<CheckButton>("%AutoAimToggle");
		_gameSpeedSlider = GetNode<HSlider>("%GameSpeedSlider");
		_gameSpeedValue = GetNode<Label>("%GameSpeedValue");

		_playButton.Pressed += OnPlayPressed;
		_settingsButton.Pressed += () => ShowSettings(true);
		GetNode<Button>("%DoneButton").Pressed += () => ShowSettings(false);

		// Auto aim
		_autoAimToggle.ButtonPressed = GameSettings.AutoAim;
		_autoAimToggle.Toggled += on =>
		{
			GameSettings.AutoAim = on;
			GameSettings.Save();
		};

		_gameSpeedSlider.Value = GameSettings.GameSpeed;
		UpdateGameSpeedValue();
		_gameSpeedSlider.ValueChanged += OnGameSpeedChanged;

		ShowSettings(false);

		_ground = GetNode<TileMapLayer>("Ground");
		_foliage = GetNode<TileMapLayer>("AboveGround");
		_random.Randomize();
		_ground.Clear();
		_foliage.Clear();
		UpdateWorld();
		Resized += UpdateWorld;

		// Enemies vs a bot that dodges everything, as the menu's background show
		AddChild(new MenuDemo());

		// Starting the game is the default choice when the menu opens
		_playButton.GrabFocus();
	}


	public override void _UnhandledInput(InputEvent @event)
	{
		if (_settingsPanel.Visible && @event.IsActionPressed("ui_cancel"))
		{
			ShowSettings(false);
			GetViewport().SetInputAsHandled();
		}
	}


	private void ShowSettings(bool show)
	{
		_mainPanel.Visible = !show;
		_settingsPanel.Visible = show;

		// Give the focus to a button so the keyboard works right away
		if (show)
			_autoAimToggle.GrabFocus();
		else
			_settingsButton.GrabFocus();
	}


	/// <summary>
	/// Makes sure grass + bushes cover the whole visible area (plus a margin) and that the
	/// bedrock border sits just outside of it. Only ever grows, so shrinking the window
	/// keeps the world and the border stays out of view.
	/// </summary>
	private void UpdateWorld()
	{
		Vector2 visible = GetViewportRect().Size;
		int cols = Mathf.CeilToInt(visible.X / TileSize) + 1;
		int rows = Mathf.CeilToInt(visible.Y / TileSize) + 1;

		if (cols <= _worldCols && rows <= _worldRows)
			return;

		cols = Mathf.Max(cols, _worldCols);
		rows = Mathf.Max(rows, _worldRows);

		// Remove the old bottom/right border, it gets moved outwards
		for (int i = -1; i <= _worldRows; i++)
			_ground.EraseCell(new Vector2I(_worldCols, i));
		for (int i = -1; i <= _worldCols; i++)
			_ground.EraseCell(new Vector2I(i, _worldRows));

		// Fill only the new cells
		for (int y = 0; y < rows; y++)
		{
			for (int x = 0; x < cols; x++)
			{
				if (x < _worldCols && y < _worldRows)
					continue;

				Vector2I cell = new(x, y);
				_ground.SetCell(cell, JungleGrassSource, Vector2I.Zero, TileAlternatives.Random(_ground, JungleGrassSource, _random));

				if (_random.RandiRange(1, 100) <= BushChancePercent)
					_foliage.SetCell(cell, JungleLeavesSource, Vector2I.Zero, TileAlternatives.Random(_foliage, JungleLeavesSource, _random));
			}
		}

		_worldCols = cols;
		_worldRows = rows;

		// Bedrock border, one tile outside of the generated area (never on screen)
		for (int i = -1; i <= rows; i++)
		{
			_ground.SetCell(new Vector2I(-1, i), BedrockSource, Vector2I.Zero);
			_ground.SetCell(new Vector2I(cols, i), BedrockSource, Vector2I.Zero);
		}
		for (int i = -1; i <= cols; i++)
		{
			_ground.SetCell(new Vector2I(i, -1), BedrockSource, Vector2I.Zero);
			_ground.SetCell(new Vector2I(i, rows), BedrockSource, Vector2I.Zero);
		}
	}


	private void OnPlayPressed()
	{
		// A new run starts with no score
		PlayerCharacter.ResetRun();
		GetTree().ChangeSceneToFile(GameScenePath);
	}


	private void OnGameSpeedChanged(double value)
	{
		GameSettings.GameSpeed = (float)value;
		Engine.TimeScale = GameSettings.GameSpeed;
		UpdateGameSpeedValue();
		GameSettings.Save();
	}


	private void UpdateGameSpeedValue()
	{
		_gameSpeedValue.Text = $"{Mathf.RoundToInt(GameSettings.GameSpeed * 100f)}%";
	}
}