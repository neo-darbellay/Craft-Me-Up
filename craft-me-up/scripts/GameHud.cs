using Godot;
using System.Collections.Generic;

public partial class GameHud : CanvasLayer
{
	private const string FullHeartPath = "res://sprites/Misc_HardcoreHeart.png";
	private const string EmptyHeartPath = "res://sprites/Misc_EmptyHeart.png";
	private const int HeartSize = 24;

	private readonly List<TextureRect> _hearts = new();

	private HBoxContainer _healthRow;
	private Label _waveLabel;
	private Label _scoreLabel;
	private Label _enemiesLabel;
	private Label _coinsLabel;
	private PlayerCharacter _player;
	private Texture2D _fullHeart;
	private Texture2D _emptyHeart;


	public override void _Ready()
	{
		Layer = 10;

		_player = GetNodeOrNull<PlayerCharacter>("../Player");
		if (_player == null)
		{
			GD.PushError("GameHud could not find the PlayerCharacter at ../Player.");
			return;
		}

		_fullHeart = GD.Load<Texture2D>(FullHeartPath);
		_emptyHeart = GD.Load<Texture2D>(EmptyHeartPath);

		if (_fullHeart == null || _emptyHeart == null)
		{
			GD.PushError($"GameHud could not load health sprites: {FullHeartPath} and {EmptyHeartPath}.");
			return;
		}

		BuildUi();
		_player.HealthChanged += UpdateHealth;
		_player.CoinsChanged += coins => _coinsLabel.Text = $"COINS {coins}";
		_player.ScoreChanged += SetScore;
		SetScore(_player.Score);
		_coinsLabel.Text = $"COINS {_player.Coins}";
		UpdateHealth(_player.Lives, _player.MaxLives);
	}


	private void BuildUi()
	{
		Control root = new()
		{
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		AddChild(root);

		PanelContainer healthPanel = CreatePanel(visible: false);
		healthPanel.AnchorLeft = 0.5f;
		healthPanel.AnchorRight = 0.5f;
		healthPanel.AnchorTop = 1f;
		healthPanel.AnchorBottom = 1f;
		healthPanel.OffsetLeft = -182f;
		healthPanel.OffsetTop = -72f;
		healthPanel.OffsetRight = 182f;
		healthPanel.OffsetBottom = -20f;
		root.AddChild(healthPanel);

		CenterContainer heartCenter = new()
		{
			SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
			SizeFlagsVertical = Control.SizeFlags.ExpandFill,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		healthPanel.AddChild(heartCenter);

		_healthRow = new HBoxContainer
		{
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		_healthRow.AddThemeConstantOverride("separation", 4);
		heartCenter.AddChild(_healthRow);

		PanelContainer statusPanel = CreatePanel();
		statusPanel.AnchorLeft = 1f;
		statusPanel.AnchorRight = 1f;
		statusPanel.AnchorTop = 0f;
		statusPanel.AnchorBottom = 0f;
		statusPanel.OffsetLeft = -280f;
		statusPanel.OffsetTop = 20f;
		statusPanel.OffsetRight = -20f;
		statusPanel.OffsetBottom = 120f;
		root.AddChild(statusPanel);

		VBoxContainer status = new()
		{
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		status.AddThemeConstantOverride("separation", 4);
		statusPanel.AddChild(status);

		_waveLabel = CreateLabel("WAVE 1");
		status.AddChild(_waveLabel);
		_scoreLabel = CreateLabel("SCORE 0");
		status.AddChild(_scoreLabel);
		_coinsLabel = CreateLabel("COINS 0");
		status.AddChild(_coinsLabel);
		_enemiesLabel = CreateLabel("ENEMIES REMAINING 0");
		status.AddChild(_enemiesLabel);
	}


	public void SetWaveNumber(int waveNumber)
	{
		_waveLabel.Text = $"WAVE {waveNumber}";
	}


	public void SetScore(int score)
	{
		_scoreLabel.Text = $"SCORE {score}";
	}


	public void SetEnemiesRemaining(int count)
	{
		_enemiesLabel.Text = $"ENEMIES REMAINING {count}";
	}


	private static PanelContainer CreatePanel(bool visible = true)
	{
		StyleBoxFlat style = new()
		{
			BgColor = visible ? new Color(0.06f, 0.06f, 0.07f, 0.82f) : new Color(0, 0, 0, 0),
			BorderColor = visible ? new Color(0.47f, 0.43f, 0.36f, 1f) : new Color(0, 0, 0, 0),
			ContentMarginLeft = 8,
			ContentMarginRight = 8,
			ContentMarginTop = 4,
			ContentMarginBottom = 4
		};
		style.SetBorderWidthAll(2);

		PanelContainer panel = new()
		{
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		panel.AddThemeStyleboxOverride("panel", style);
		return panel;
	}


	private static Label CreateLabel(string text)
	{
		Label label = new()
		{
			Text = text,
			HorizontalAlignment = HorizontalAlignment.Right,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		label.AddThemeFontSizeOverride("font_size", 18);
		label.AddThemeColorOverride("font_color", Colors.White);
		label.AddThemeColorOverride("font_outline_color", Colors.Black);
		label.AddThemeConstantOverride("outline_size", 4);
		return label;
	}


	private void UpdateHealth(int lives, int maxLives)
	{
		int healthCapacity = Mathf.Max(0, maxLives);
		int currentLives = Mathf.Clamp(lives, 0, healthCapacity);

		while (_hearts.Count < healthCapacity)
		{
			TextureRect heart = new()
			{
				Texture = _fullHeart,
				CustomMinimumSize = new Vector2(HeartSize, HeartSize),
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
				TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
				SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
				SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
				MouseFilter = Control.MouseFilterEnum.Ignore
			};
			_healthRow.AddChild(heart);
			_hearts.Add(heart);
		}

		while (_hearts.Count > healthCapacity)
		{
			TextureRect heart = _hearts[_hearts.Count - 1];
			_healthRow.RemoveChild(heart);
			heart.QueueFree();
			_hearts.RemoveAt(_hearts.Count - 1);
		}

		for (int i = 0; i < _hearts.Count; i++)
			_hearts[i].Texture = i < currentLives ? _fullHeart : _emptyHeart;
	}
}