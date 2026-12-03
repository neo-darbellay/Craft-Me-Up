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
	private Button _resumeButton;
	private Button _quitButton;


	public override void _Ready()
	{
		// Must keep processing while the rest of the game is paused
		ProcessMode = ProcessModeEnum.Always;
		Layer = 100;

		BuildUI();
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

		// Like the C# version, the pause menu only works while the game is running
		// (not once the player is dead)
		if (!GetTree().Paused && IsPlayerDead())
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