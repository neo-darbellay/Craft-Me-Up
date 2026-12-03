using Godot;
using System.Collections.Generic;

public partial class BossBarManager : CanvasLayer
{
    private const string TextureFolder = "res://sprites/";
    private const float BarWidth = 364f;
    private const float BarHeight = 10f;

    private VBoxContainer _stack;

    private readonly Dictionary<Enemy, TextureProgressBar> _bars = new();
    private readonly Dictionary<Enemy, Control> _entries = new();
    private readonly Dictionary<Enemy, int> _maxHealth = new();

    public override void _EnterTree()
    {
        AddToGroup("boss_bar_manager");
    }


    public override void _Ready()
    {
        CreateUI();
    }


    private void CreateUI()
    {
        if (_stack != null)
            return;

        Control root = new Control();

        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        root.MouseFilter = Control.MouseFilterEnum.Ignore;

        AddChild(root);

        _stack = new VBoxContainer
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,

            OffsetLeft = 0f,
            OffsetRight = 0f,
            OffsetTop = 20f,
            OffsetBottom = -20f,

            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        root.AddChild(_stack);
    }


    public void RegisterBoss(Enemy enemy, string bossName, int maxHealth, string color)
    {
        CreateUI();

        if (_bars.ContainsKey(enemy))
            return;

        int segments = GetSegmentCount(maxHealth);

        Texture2D background = LoadTexture($"BossBar_{color}_background.png");
        Texture2D progress = LoadTexture($"BossBar_{color}_progress.png");
        Texture2D notches = LoadTexture($"BossBar_notched_{segments}.png");

        if (background == null || progress == null || notches == null)
            return;

        // Centre chaque barre avec deux espaces extensibles
        HBoxContainer row = new HBoxContainer
        {
            CustomMinimumSize = new Vector2(0, 32),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        Control leftSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        Control rightSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        VBoxContainer entry = new VBoxContainer
        {
            CustomMinimumSize = new Vector2(BarWidth, 32),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        Label nameLabel = new Label
        {
            Text = bossName,
            HorizontalAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new Vector2(BarWidth, 18),
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        nameLabel.AddThemeFontSizeOverride("font_size", 16);
        nameLabel.AddThemeColorOverride("font_color", Colors.White);
        nameLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
        nameLabel.AddThemeConstantOverride("outline_size", 4);

        TextureProgressBar bar = new TextureProgressBar
        {
            CustomMinimumSize = new Vector2(BarWidth, BarHeight),
            MinValue = 0,
            MaxValue = maxHealth,
            Value = maxHealth,
            FillMode = (int)TextureProgressBar.FillModeEnum.LeftToRight,
            TextureUnder = background,
            TextureProgress = progress,
            TextureOver = notches,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };

        HBoxContainer barContainer = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };

        Control barSpacer = new Control
        {
            CustomMinimumSize = new Vector2(BarWidth / 2f, 0)
        };

        barContainer.AddChild(barSpacer);
        barContainer.AddChild(bar);
        entry.AddChild(nameLabel);
        entry.AddChild(barContainer);

        row.AddChild(leftSpacer);
        row.AddChild(entry);
        row.AddChild(rightSpacer);

        _stack.AddChild(row);

        _bars.Add(enemy, bar);
        _entries.Add(enemy, row);
        _maxHealth.Add(enemy, maxHealth);

        SortBossBars();
    }


    private void SortBossBars()
    {
        List<Enemy> sortedBosses = new(_maxHealth.Keys);

        sortedBosses.Sort((a, b) =>
            _maxHealth[b].CompareTo(_maxHealth[a]));

        for (int i = 0; i < sortedBosses.Count; i++)
        {
            _stack.MoveChild(_entries[sortedBosses[i]], i);
        }
    }


    public void UpdateBossHealth(Enemy enemy, int currentHealth)
    {
        if (!_bars.TryGetValue(enemy, out TextureProgressBar bar))
            return;

        bar.Value = Mathf.Max(0, currentHealth);
    }


    public void RemoveBoss(Enemy enemy)
    {
        _bars.Remove(enemy);
        _maxHealth.Remove(enemy);

        if (!_entries.TryGetValue(enemy, out Control entry))
            return;

        _entries.Remove(enemy);
        entry.QueueFree();

        SortBossBars();
    }


    private int GetSegmentCount(int maxHealth)
    {
        if (maxHealth >= 100)
            return 20;

        if (maxHealth >= 80)
            return 12;

        if (maxHealth >= 50)
            return 10;

        return 6;
    }


    private Texture2D LoadTexture(string fileName)
    {
        Texture2D texture = GD.Load<Texture2D>(TextureFolder + fileName);

        if (texture == null)
            GD.PushError($"BossBarManager: Could not load {TextureFolder + fileName}");

        return texture;
    }
}
