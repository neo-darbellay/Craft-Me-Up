using Godot;
using System.Collections.Generic;

/// <summary>
/// Draws an arrow on the edge of the screen for each enemy that is out of view, pointing
/// towards it. Add it as a child of the game world (it sits under the HUD and pause menu).
///
/// - Arrows fade and shrink with the distance to the player.
/// - Only the closest MaxRegularArrows regular enemies get one, bosses always do.
/// - Bosses use the color of their boss bar and a bigger arrow.
/// - Enemies that shoot show their projectile's icon next to the arrow.
/// - Arrows slide along the edge to stay clear of the HUD panels and the boss bars.
/// </summary>
public partial class OffscreenIndicators : CanvasLayer
{
    [Export]
    public bool Enabled = true;

    [ExportGroup("Arrows")]
    /// <summary>How many regular (non boss) enemies get an arrow, the closest ones first</summary>
    [Export(PropertyHint.Range, "1,32,1")]
    public int MaxRegularArrows = 8;

    /// <summary>Distance (px) between the arrow and the screen's edge</summary>
    [Export]
    public float EdgeMargin = 36f;

    [Export]
    public float ArrowSize = 12f;

    [Export]
    public float BossArrowSize = 18f;

    [Export]
    public float IconSize = 16f;

    [Export]
    public Color EnemyColor = new(1f, 0.35f, 0.35f);

    [ExportGroup("Fade")]
    /// <summary>Up to this distance (world px, from the player) an arrow is fully visible</summary>
    [Export]
    public float NearDistance = 500f;

    /// <summary>From this distance an arrow is as faint and small as it gets</summary>
    [Export]
    public float FarDistance = 1600f;

    [Export(PropertyHint.Range, "0,1,0.05")]
    public float FarAlpha = 0.35f;

    [Export(PropertyHint.Range, "0.2,1,0.05")]
    public float FarScale = 0.7f;

    // Space taken by the HUD (GameHud.cs / BossBarManager.cs), in screen pixels
    private static readonly Vector2 StatusPanelSize = new(290f, 130f);
    private static readonly Vector2 HealthPanelSize = new(234f, 70f);
    private static readonly Vector2 BossBarSize = new(420f, 70f);
    private const float KeepOutPadding = 8f;

    private readonly record struct Indicator(
        Vector2 Position, Vector2 Direction, float Size, Color Color, Texture2D Icon, float IconSize, float Alpha);

    private readonly record struct Candidate(Enemy Enemy, float Distance);

    private readonly List<Indicator> _indicators = new();
    private readonly List<Candidate> _regulars = new();
    private readonly List<Candidate> _bosses = new();
    private readonly List<Rect2> _keepOut = new();
    private readonly Dictionary<Projectile.Type, Texture2D> _icons = new();

    private Control _canvas;


    public override void _Ready()
    {
        _canvas = new Control
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            TextureFilter = CanvasItem.TextureFilterEnum.Nearest
        };
        _canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        _canvas.Draw += OnDraw;
        AddChild(_canvas);
    }


    public override void _Process(double delta)
    {
        _indicators.Clear();

        if (Enabled)
            BuildIndicators();

        _canvas.QueueRedraw();
    }


    private void BuildIndicators()
    {
        Viewport viewport = GetViewport();
        Rect2 view = viewport.GetVisibleRect();
        Transform2D toScreen = viewport.GetCanvasTransform();
        float zoom = toScreen.X.Length();

        Node2D player = GetTree().GetFirstNodeInGroup("player") as Node2D;
        Vector2 reference = player?.GlobalPosition ?? toScreen.AffineInverse() * view.GetCenter();

        _regulars.Clear();
        _bosses.Clear();

        foreach (Node node in GetTree().GetNodesInGroup("enemies"))
        {
            if (node is not Enemy enemy || enemy.Lives <= 0 || enemy.IsQueuedForDeletion())
                continue;

            var candidate = new Candidate(enemy, enemy.GlobalPosition.DistanceTo(reference));

            if (enemy.IsBoss)
                _bosses.Add(candidate);
            else
                _regulars.Add(candidate);
        }

        _regulars.Sort((a, b) => a.Distance.CompareTo(b.Distance));

        _keepOut.Clear();
        _keepOut.Add(new Rect2(new Vector2(view.End.X - StatusPanelSize.X, view.Position.Y), StatusPanelSize));
        _keepOut.Add(new Rect2(new Vector2(view.Position.X, view.End.Y - HealthPanelSize.Y), HealthPanelSize));

        // Boss bars are stacked at the top of the screen, centered
        if (_bosses.Count > 0)
            _keepOut.Add(new Rect2(new Vector2(view.GetCenter().X - BossBarSize.X / 2f, view.Position.Y), BossBarSize));

        Rect2 inner = view.Grow(-EdgeMargin);

        // Far ones first, so the closest arrows end up drawn on top
        for (int i = Mathf.Min(_regulars.Count, MaxRegularArrows) - 1; i >= 0; i--)
            AddIndicator(_regulars[i], toScreen, zoom, view, inner);

        foreach (Candidate boss in _bosses)
            AddIndicator(boss, toScreen, zoom, view, inner);
    }


    private void AddIndicator(Candidate candidate, Transform2D toScreen, float zoom, Rect2 view, Rect2 inner)
    {
        Enemy enemy = candidate.Enemy;
        Vector2 screenPosition = toScreen * enemy.GlobalPosition;

        // Big enemies only count as off screen once all of them is out of view
        if (!TryPlace(screenPosition, BodyRadius(enemy) * zoom, view, inner, out Vector2 position, out Vector2 direction))
            return;

        bool boss = enemy.IsBoss;
        float fade = Mathf.Clamp((candidate.Distance - NearDistance) / Mathf.Max(FarDistance - NearDistance, 1f), 0f, 1f);
        float alpha = Mathf.Lerp(1f, FarAlpha, fade);
        float scale = Mathf.Lerp(1f, FarScale, fade);

        if (boss)
        {
            // A boss never fades into the background
            alpha = Mathf.Max(alpha, 0.8f);
            scale = 1f;
        }

        Projectile.Type? shot = enemy.ShotType;

        _indicators.Add(new Indicator(
            position,
            direction,
            (boss ? BossArrowSize : ArrowSize) * scale,
            boss ? BossColor(enemy.BossBarColor) : EnemyColor,
            shot.HasValue ? GetIcon(shot.Value) : null,
            (boss ? IconSize * 1.25f : IconSize) * scale,
            alpha));
    }


    /// <summary>
    /// Finds where the arrow goes: where the line from the screen's center to the enemy crosses the
    /// inner rectangle. False if the enemy is (at least partly) on screen.
    /// </summary>
    private bool TryPlace(Vector2 screenPosition, float bodyRadius, Rect2 view, Rect2 inner,
        out Vector2 position, out Vector2 direction)
    {
        position = Vector2.Zero;
        direction = Vector2.Zero;

        if (view.Grow(bodyRadius).HasPoint(screenPosition))
            return false;

        Vector2 center = view.GetCenter();
        Vector2 offset = screenPosition - center;

        if (offset.LengthSquared() < 1f)
            return false;

        direction = offset.Normalized();

        Vector2 half = inner.Size / 2f;
        float timeToSide = Mathf.Abs(offset.X) > 0.001f ? half.X / Mathf.Abs(offset.X) : float.MaxValue;
        float timeToTop = Mathf.Abs(offset.Y) > 0.001f ? half.Y / Mathf.Abs(offset.Y) : float.MaxValue;
        bool onSideEdge = timeToSide < timeToTop;

        position = center + offset * Mathf.Min(timeToSide, timeToTop);

        // Slide along the edge (not into the screen) to get out of the HUD
        foreach (Rect2 area in _keepOut)
        {
            if (!area.HasPoint(position))
                continue;

            if (onSideEdge)
            {
                float above = area.Position.Y - KeepOutPadding;
                float below = area.End.Y + KeepOutPadding;
                position.Y = Mathf.Abs(position.Y - above) < Mathf.Abs(position.Y - below) ? above : below;
            }
            else
            {
                float left = area.Position.X - KeepOutPadding;
                float right = area.End.X + KeepOutPadding;
                position.X = Mathf.Abs(position.X - left) < Mathf.Abs(position.X - right) ? left : right;
            }
        }

        position = position.Clamp(inner.Position, inner.End);
        return true;
    }


    private void OnDraw()
    {
        foreach (Indicator indicator in _indicators)
        {
            Vector2 side = indicator.Direction.Orthogonal();
            Vector2 position = indicator.Position;
            float size = indicator.Size;

            Vector2 tip = position + indicator.Direction * size;
            Vector2 baseLeft = position - indicator.Direction * size * 0.6f + side * size * 0.75f;
            Vector2 baseRight = position - indicator.Direction * size * 0.6f - side * size * 0.75f;

            // Dark outline first, so the arrow reads on any ground color
            float outline = 1.35f;
            _canvas.DrawColoredPolygon(
                new[]
                {
                    position + (tip - position) * outline,
                    position + (baseLeft - position) * outline,
                    position + (baseRight - position) * outline
                },
                new Color(0f, 0f, 0f, 0.7f * indicator.Alpha));

            _canvas.DrawColoredPolygon(
                new[] { tip, baseLeft, baseRight },
                new Color(indicator.Color, indicator.Alpha));

            if (indicator.Icon == null)
                continue;

            // The projectile's icon sits just inside the arrow
            Vector2 iconCenter = position - indicator.Direction * (size * 0.6f + indicator.IconSize * 0.5f + 6f);
            Vector2 textureSize = indicator.Icon.GetSize();
            Vector2 iconSize = textureSize * indicator.IconSize / Mathf.Max(textureSize.X, textureSize.Y);

            _canvas.DrawTextureRect(
                indicator.Icon,
                new Rect2(iconCenter - iconSize / 2f, iconSize),
                false,
                new Color(1f, 1f, 1f, indicator.Alpha));
        }
    }


    private Texture2D GetIcon(Projectile.Type type)
    {
        if (!_icons.TryGetValue(type, out Texture2D icon))
        {
            icon = Projectile.LoadIcon(type);
            _icons[type] = icon;
        }

        return icon;
    }


    /// <summary>Half the enemy's collision box (world px)</summary>
    private static float BodyRadius(Enemy enemy)
    {
        CollisionShape2D shape = enemy.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");

        return shape?.Shape is RectangleShape2D rectangle ? rectangle.Size.X / 2f : 8f;
    }


    private static Color BossColor(string barColor) => barColor switch
    {
        "green" => new Color(0.35f, 0.9f, 0.35f),
        "white" => new Color(1f, 1f, 1f),
        "red" => new Color(1f, 0.25f, 0.25f),
        "purple" => new Color(0.75f, 0.4f, 1f),
        _ => Colors.White
    };
}