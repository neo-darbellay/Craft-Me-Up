using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

/// <summary>
/// A full screen "Generating new terrain..." screen shown while the world is rebuilt.
/// RunAsync pauses the game, shows the screen, does the work, keeps the screen up for at least
/// MinimumDuration seconds, then hides it and unpauses.
/// The background is a tiled texture picked from the biome that is being generated.
/// </summary>
public partial class LoadingScreen : CanvasLayer
{
    // Used if a biome has no (or a missing) LoadingBackground
    private const string DefaultBackgroundPath = "res://sprites/Obstacle_Dirt.png";
    private const string DefaultText = "Generating new terrain";
    private const int FontSize = 28;

    /// <summary>
    /// The loading screen of the whole game. It moves to the root of the tree so it stays up while
    /// the scene changes (map to shop to map). A second one (another scene's) removes itself.
    /// </summary>
    public static LoadingScreen Instance => IsInstanceValid(_instance) ? _instance : null;

    private static LoadingScreen _instance;

    /// <summary>True while the screen is up (the pause menu must not open on top of it)</summary>
    public static bool IsActive { get; private set; }

    /// <summary>The screen stays up at least this long, even if the work is faster (seconds)</summary>
    [Export(PropertyHint.Range, "0,10,0.1,suffix:s")]
    public float MinimumDuration = 2f;

    /// <summary>Seconds between two steps of the dots (1, 2, 3 dots, then back to 1)</summary>
    [Export(PropertyHint.Range, "0.1,2,0.05,suffix:s")]
    public float DotInterval = 0.5f;

    /// <summary>Size of one background tile on screen, in times the texture's size</summary>
    [Export(PropertyHint.Range, "1,16,1")]
    public float BackgroundTileScale = 4f;

    private TextureRect _background;
    private Label _label;
    private readonly Dictionary<string, Texture2D> _backgrounds = new();
    private Texture2D _defaultBackground;
    private ulong _dotStartTicks;
    private string _baseText = DefaultText;


    public override void _Ready()
    {
        if (Instance != null && Instance != this)
        {
            QueueFree();
            return;
        }

        _instance = this;

        // Not now: the scene's nodes are still being set up
        CallDeferred(MethodName.MoveToRoot);

        // Must keep running while the game is paused, and sit over everything (even the pause menu)
        ProcessMode = ProcessModeEnum.Always;
        Layer = 200;
        Visible = false;

        _defaultBackground = GD.Load<Texture2D>(DefaultBackgroundPath);

        Control root = new() { MouseFilter = Control.MouseFilterEnum.Stop };
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _background = new TextureRect
        {
            StretchMode = TextureRect.StretchModeEnum.Tile,
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        root.AddChild(_background);

        // Darkens the background a bit so the text stays readable on any texture
        ColorRect dim = new() { Color = new Color(0f, 0f, 0f, 0.35f), MouseFilter = Control.MouseFilterEnum.Ignore };
        dim.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(dim);

        CenterContainer center = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.AddChild(center);

        StyleBoxFlat style = new()
        {
            BgColor = new Color(0.06f, 0.06f, 0.07f, 0.9f),
            BorderColor = new Color(0.47f, 0.43f, 0.36f, 1f),
            ContentMarginLeft = 28,
            ContentMarginRight = 28,
            ContentMarginTop = 16,
            ContentMarginBottom = 16
        };
        style.SetBorderWidthAll(2);

        PanelContainer panel = new() { MouseFilter = Control.MouseFilterEnum.Ignore };
        panel.AddThemeStyleboxOverride("panel", style);
        center.AddChild(panel);

        _label = new Label
        {
            Text = DefaultText,
            HorizontalAlignment = HorizontalAlignment.Left,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        _label.AddThemeFontSizeOverride("font_size", FontSize);
        _label.AddThemeColorOverride("font_color", Colors.White);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        _label.AddThemeConstantOverride("outline_size", 4);
        panel.AddChild(_label);

        SetBaseText(DefaultText);

        _dotStartTicks = Time.GetTicksMsec();
    }


    private void MoveToRoot()
    {
        if (GetParent() != GetTree().Root)
            Reparent(GetTree().Root, false);
    }


    /// <summary>Sets the text (without the dots) and reserves the width of the longest version (3 dots), so the label doesn't shift as the dots change</summary>
    private void SetBaseText(string text)
    {
        _baseText = text;

        float width = _label.GetThemeFont("font").GetStringSize(text + "...", HorizontalAlignment.Left, -1, FontSize).X;
        _label.CustomMinimumSize = new Vector2(width + 4f, 0f);
    }


    public override void _Input(InputEvent @event)
    {
        // Escape must not open the pause menu on top of the loading screen
        if (IsActive && @event.IsActionPressed("ui_cancel"))
            GetViewport().SetInputAsHandled();
    }


    public override void _Process(double delta)
    {
        if (!Visible)
            return;

        double elapsed = (Time.GetTicksMsec() - _dotStartTicks) / 1000.0;

        int dots = (int)(elapsed / DotInterval) % 3 + 1;
        _label.Text = _baseText + new string('.', dots);

        _background.Size = GetViewport().GetVisibleRect().Size / BackgroundTileScale;
        _background.Scale = Vector2.One * BackgroundTileScale;
    }


    /// <summary>
    /// Shows the screen, runs the work and hides the screen again once MinimumDuration has passed.
    /// The game is paused in the meantime.
    /// </summary>
    /// <param name="biome">The biome being generated: its LoadingBackground (see Biomes) is tiled behind the text</param>
    /// <param name="work">What to do behind the screen (e.g. changing the scene)</param>
    /// <param name="text">The text shown, without the dots</param>
    public async Task RunAsync(Biome biome, Action work, string text = DefaultText)
    {
        IsActive = true;

        SetBaseText(text);

        _background.Texture = GetBackground(biome);
        _dotStartTicks = Time.GetTicksMsec();
        _label.Text = _baseText + ".";
        Visible = true;

        SceneTree tree = GetTree();
        tree.Paused = true;

        ulong start = Time.GetTicksMsec();

        // Let one frame be drawn first: the work blocks the game while it runs
        await ToSignal(tree, SceneTree.SignalName.ProcessFrame);

        work?.Invoke();

        double remaining = MinimumDuration - (Time.GetTicksMsec() - start) / 1000.0;

        if (remaining > 0)
            await Task.Delay(Mathf.CeilToInt(remaining * 1000f));

        Visible = false;
        tree.Paused = false;
        IsActive = false;
    }


    private Texture2D GetBackground(Biome biome)
    {
        string path = biome?.LoadingBackground;

        if (string.IsNullOrEmpty(path))
            return _defaultBackground;

        if (!_backgrounds.TryGetValue(path, out Texture2D texture))
        {
            texture = GD.Load<Texture2D>(path);
            _backgrounds[path] = texture;
        }

        return texture ?? _defaultBackground;
    }
}