using Godot;

/// <summary>
/// The pause menu. Escape pauses the game and shows a dimmed overlay with a "Resume Game" button
/// and a "Quit" button (which goes back to the main menu); pressing Escape again resumes.
/// Same behaviour as the C# version. The menu is built in code and keeps running while the tree is paused.
/// </summary>
public partial class PauseMenu : CanvasLayer
{
	/// <summary>The scene loaded when pressing "Quit"</summary>
	[Export(PropertyHint.File, "*.tscn")]
	public string MainMenuScenePath = "res://main_menu.tscn";

	private Control _root;
	private Control _deathRoot;
	private Button _resumeButton;
	private Button _quitButton;
	private Button _respawnButton;
	private Button _titleScreenButton;
	private Label _deathScoreLabel;
	private PlayerCharacter _player;
	private WaveManager _waveManager;
	private WorldGenerator _worldGenerator;
	private Vector2 _spawnPosition;
	private bool _deathScreenVisible;


	public override void _Ready()
	{
		// Must keep processing while the rest of the game is paused
		ProcessMode = ProcessModeEnum.Always;
		Layer = 100;

		_player = GetNodeOrNull<PlayerCharacter>("../Player");
		_waveManager = GetNodeOrNull<WaveManager>("../WaveManager");
		_worldGenerator = GetNodeOrNull<WorldGenerator>("../WorldGenerator");
		if (_player == null || _waveManager == null)
		{
			GD.PushError("PauseMenu requires Player and WaveManager nodes.");
			return;
		}

		_spawnPosition = _player.GlobalPosition;
		_player.Died += ShowDeathScreen;

		BuildUI();
		BuildDeathScreen();
		SetPaused(false);
	}


	public override void _ExitTree()
	{
		// Never leave the tree paused behind us (e.g. when changing scene)
		if (GetTree() != null)
			GetTree().Paused = false;
	}


	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("ui_cancel") || @event.IsEcho())
			return;

		if (_deathScreenVisible)
		{
			GetViewport().SetInputAsHandled();
			return;
		}

		// Like the C# version, the pause menu only works while the game is running
		// (not once the player is dead)
		if (IsPlayerDead())
			return;

		SetPaused(!GetTree().Paused);
		GetViewport().SetInputAsHandled();
	}


	private bool IsPlayerDead()
	{
		return GetTree().GetFirstNodeInGroup("player") is PlayerCharacter player && player.Lives <= 0;
	}


	private void SetPaused(bool paused)
	{
		GetTree().Paused = paused;
		_root.Visible = paused;

		// Give the focus to "Resume" so the keyboard works right away
		if (paused)
			_resumeButton.GrabFocus();
	}


	private void OnQuitPressed()
	{
		// Unpause first, otherwise the main menu would load frozen
		GetTree().Paused = false;
		GetTree().ChangeSceneToFile(MainMenuScenePath);
	}


	private void ShowDeathScreen()
	{
		_deathScoreLabel.Text = $"Score: {_waveManager.Score}";
		_root.Visible = false;
		_deathRoot.Visible = true;
		_deathScreenVisible = true;
		GetTree().Paused = true;
		_respawnButton.GrabFocus();
	}


	private void OnRespawnPressed()
	{
		ClearActors();

		// A brand new map (this also puts the player back in the middle of it), then wave 1 again
		_worldGenerator?.Generate();
		_player.RespawnAt(_worldGenerator != null ? _player.GlobalPosition : _spawnPosition);
		_waveManager.Reset();

		_deathRoot.Visible = false;
		_deathScreenVisible = false;
		GetTree().Paused = false;
	}


	/// <summary>Removes every enemy (and their boss bars) and projectile</summary>
	private void ClearActors()
	{
		BossBarManager bossBars = GetTree().GetFirstNodeInGroup("boss_bar_manager") as BossBarManager;

		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (node is Enemy { IsBoss: true } boss)
				bossBars?.RemoveBoss(boss);

			node.QueueFree();
		}

		foreach (Node projectile in GetTree().GetNodesInGroup("projectiles"))
			projectile.QueueFree();
	}


	private void BuildUI()
	{
		_root = new Control();
		_root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_root.MouseFilter = Control.MouseFilterEnum.Stop; // blocks clicks to the game below
		AddChild(_root);

		// Translucent grey modal (same colour as the C# version: ARGB 75, 100, 100, 100)
		ColorRect dim = new ColorRect
		{
			Color = new Color(100f / 255f, 100f / 255f, 100f / 255f, 75f / 255f),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_root.AddChild(dim);

		CenterContainer center = new CenterContainer();
		center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_root.AddChild(center);

		VBoxContainer column = new VBoxContainer();
		column.AddThemeConstantOverride("separation", 32);
		column.Alignment = BoxContainer.AlignmentMode.Center;
		center.AddChild(column);

		_resumeButton = CreateButton("Resume Game", new Vector2(256, 64), 24);
		_resumeButton.Pressed += () => SetPaused(false);
		column.AddChild(_resumeButton);

		_quitButton = CreateButton("Quit", new Vector2(64, 32), 12);
		_quitButton.SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter;
		_quitButton.Pressed += OnQuitPressed;
		column.AddChild(_quitButton);

		// Keyboard navigation between the two buttons
		_resumeButton.FocusNeighborBottom = _quitButton.GetPath();
		_quitButton.FocusNeighborTop = _resumeButton.GetPath();
	}


	private void BuildDeathScreen()
	{
		_deathRoot = new Control
		{
			MouseFilter = Control.MouseFilterEnum.Stop,
			Visible = false
		};
		_deathRoot.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		AddChild(_deathRoot);

		ColorRect dim = new()
		{
			Color = new Color(0f, 0f, 0f, 0.65f),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_deathRoot.AddChild(dim);

		CenterContainer center = new();
		center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		_deathRoot.AddChild(center);

		VBoxContainer column = new()
		{
			Alignment = BoxContainer.AlignmentMode.Center,
			SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter
		};
		column.AddThemeConstantOverride("separation", 16);
		center.AddChild(column);

		Label title = CreateDeathLabel("You Died!", 40, new Color(0.85f, 0.2f, 0.2f));
		column.AddChild(title);

		_deathScoreLabel = CreateDeathLabel("Score: 0", 22, new Color(1f, 0.85f, 0.35f));
		column.AddChild(_deathScoreLabel);

		_respawnButton = CreateButton("Respawn", new Vector2(320, 56), 22);
		_respawnButton.Pressed += OnRespawnPressed;
		column.AddChild(_respawnButton);

		_titleScreenButton = CreateButton("Title screen", new Vector2(320, 56), 22);
		_titleScreenButton.Pressed += OnQuitPressed;
		column.AddChild(_titleScreenButton);

		_respawnButton.FocusNeighborBottom = _titleScreenButton.GetPath();
		_titleScreenButton.FocusNeighborTop = _respawnButton.GetPath();
	}


	private static Label CreateDeathLabel(string text, int fontSize, Color color)
	{
		Label label = new()
		{
			Text = text,
			HorizontalAlignment = HorizontalAlignment.Center,
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		label.AddThemeFontSizeOverride("font_size", fontSize);
		label.AddThemeColorOverride("font_color", color);
		label.AddThemeColorOverride("font_outline_color", Colors.Black);
		label.AddThemeConstantOverride("outline_size", 5);
		return label;
	}


	/// <summary>A button styled like the ones of the main menu</summary>
	private static Button CreateButton(string text, Vector2 minimumSize, int fontSize)
	{
		Button button = new Button
		{
			Text = text,
			CustomMinimumSize = minimumSize
		};

		button.AddThemeFontSizeOverride("font_size", fontSize);

		foreach (string color in new[] { "font_color", "font_focus_color", "font_hover_color", "font_pressed_color", "font_hover_pressed_color" })
			button.AddThemeColorOverride(color, Colors.White);

		button.AddThemeStyleboxOverride("normal", CreateStyle(new Color(0.3f, 0.3f, 0.34f), new Color(0.42f, 0.42f, 0.48f)));
		button.AddThemeStyleboxOverride("hover", CreateStyle(new Color(0.4f, 0.4f, 0.46f), new Color(0.6f, 0.6f, 0.68f)));
		button.AddThemeStyleboxOverride("pressed", CreateStyle(new Color(0.3f, 0.62f, 0.32f), new Color(0.62f, 0.9f, 0.62f)));
		button.AddThemeStyleboxOverride("hover_pressed", CreateStyle(new Color(0.3f, 0.62f, 0.32f), new Color(0.62f, 0.9f, 0.62f)));

		StyleBoxFlat focus = CreateStyle(Colors.Transparent, new Color(1f, 0.84f, 0.3f), 3);
		focus.DrawCenter = false;
		button.AddThemeStyleboxOverride("focus", focus);

		return button;
	}


	private static StyleBoxFlat CreateStyle(Color background, Color border, int borderWidth = 2)
	{
		StyleBoxFlat style = new StyleBoxFlat
		{
			BgColor = background,
			BorderColor = border,
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 4,
			ContentMarginBottom = 4
		};

		style.SetBorderWidthAll(borderWidth);
		style.SetCornerRadiusAll(8);

		return style;
	}
}