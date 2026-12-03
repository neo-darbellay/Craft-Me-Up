using Godot;

/// <summary>
/// The main menu. Everything works with the mouse, or with the arrow keys + Enter/Space
/// (Godot's focus navigation: ui_up/down/left/right and ui_accept), Escape goes back.
/// </summary>
public partial class MainMenu : Control
{
	private static readonly Vector2I MinimumWindowSize = new(960, 540);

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


	private void OnPlayPressed()
	{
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
