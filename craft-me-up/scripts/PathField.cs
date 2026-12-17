using Godot;
using System.Collections.Generic;

/// <summary>
/// Shared pathfinding for ground enemies: one Dijkstra "flow field" computed outward from the
/// target, so any number of enemies can ask "which way do I go?" for the price of one search.
///
/// - Bedrock / liquid / off-map cells and invincible obstacles are walls.
/// - Destructible obstacles are passable but expensive (cost grows with their health), so an
///   enemy walks around a short wall but chews through a thin one instead of a huge detour.
/// - Diagonal moves can't cut corners, and cells next to obstacles cost a bit more so
///   wider enemies don't brush walls.
/// The field only covers a window around the target; outside it callers fall back to
/// moving straight at the target.
/// </summary>
public partial class PathField : Node2D
{
    private const float DiagonalCost = 1.4142f;
    private const float NearWallCost = 0.5f;
    private const float ObstacleBaseCost = 4f;
    private const float ObstacleCostPerHealth = 1.5f;
    private const float MaxObstacleCost = 40f;

    /// <summary>Half size of the searched window, in tiles</summary>
    [Export] public int Radius = 40;

    /// <summary>Debug: draws the searched area (walls, breakable obstacles, distance to the target)</summary>
    [Export] public bool ShowField = false;

    /// <summary>Minimum seconds between two recomputations</summary>
    [Export] public float RefreshInterval = 0.2f;

    private static readonly Vector2I[] Neighbors =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1),
        new(1, 1), new(1, -1), new(-1, 1), new(-1, -1)
    };

    private TileMapLayer _ground;
    private ObstacleLayer _obstacles;
    private Node2D _target;

    private float[] _cost;        // cost of entering each cell (infinity = wall)
    private float[] _distance;    // cost to reach the target from each cell
    private int _size;
    private Vector2I _origin;     // map cell of window index (0, 0)
    private Vector2I _targetCell;
    private int _lastVersion = -1;
    private int _lastGeneration = -1;
    private float _sinceRefresh;
    private bool _dirty = true;

    /// <summary>Finds (or creates) the PathField of the world the target lives in</summary>
    public static PathField For(Node2D target)
    {
        if (target == null || !target.IsInsideTree())
            return null;

        var existing = target.GetTree().GetFirstNodeInGroup("path_field") as PathField;
        if (existing != null)
            return existing;

        Node world = target.GetParent();
        var ground = world?.GetNodeOrNull<TileMapLayer>("Ground");
        var obstacles = world?.GetNodeOrNull<ObstacleLayer>("ObstacleLayer");

        // Scenes without a map (the menu demo) simply have no pathfinding
        if (ground == null || obstacles == null)
            return null;

        var field = new PathField { Name = "PathField" };
        field._ground = ground;
        field._obstacles = obstacles;
        field._target = target;
        world.AddChild(field);
        field.Recompute(field.WorldToCell(target.GlobalPosition));
        return field;
    }

    public override void _Ready()
    {
        AddToGroup("path_field");
        ZIndex = 100;   // over the leaves, for the debug drawing
        _size = Radius * 2 + 1;
        _cost = new float[_size * _size];
        _distance = new float[_size * _size];
    }

    public override void _PhysicsProcess(double delta)
    {
        _sinceRefresh += (float)delta;

        if (_target == null || !IsInstanceValid(_target) || _sinceRefresh < RefreshInterval)
            return;

        Vector2I cell = WorldToCell(_target.GlobalPosition);

        if (cell != _targetCell || _obstacles.Version != _lastVersion || _obstacles.Generation != _lastGeneration || _dirty || _sinceRefresh > 1f)
            Recompute(cell);
    }

    private Vector2I WorldToCell(Vector2 world) => _ground.LocalToMap(_ground.ToLocal(world));

    private Vector2 CellToWorld(Vector2I cell) => _ground.ToGlobal(_ground.MapToLocal(cell));

    private bool InWindow(Vector2I cell)
    {
        Vector2I i = cell - _origin;
        return i.X >= 0 && i.Y >= 0 && i.X < _size && i.Y < _size;
    }

    private int Index(Vector2I cell)
    {
        Vector2I i = cell - _origin;
        return i.Y * _size + i.X;
    }

    private float CellCost(Vector2I cell)
    {
        int ground = _ground.GetCellSourceId(cell);

        if (ground == -1 || ground == Biomes.Ground.Bedrock || IsLiquid(ground))
            return float.PositiveInfinity;

        if (_obstacles.GetCellSourceId(cell) == -1)
            return 1f;

        if (_obstacles.IsInvincible(cell))
            return float.PositiveInfinity;

        return 1f + Mathf.Min(ObstacleBaseCost + _obstacles.GetHealth(cell) * ObstacleCostPerHealth, MaxObstacleCost);
    }

    /// <summary>True for the Ground_Tileset sources enemies go around</summary>
    public static bool IsLiquid(int source)
        => source is Biomes.Ground.JungleWater or Biomes.Ground.PlainsWater or Biomes.Ground.Lava;

    private bool HasObstacle(Vector2I cell) => !InWindow(cell) || _cost[Index(cell)] > 1f;

    private void Recompute(Vector2I targetCell)
    {
        _sinceRefresh = 0f;
        _dirty = false;
        _lastVersion = _obstacles.Version;
        _lastGeneration = _obstacles.Generation;
        _targetCell = targetCell;
        _origin = targetCell - new Vector2I(Radius, Radius);

        for (int y = 0; y < _size; y++)
        {
            for (int x = 0; x < _size; x++)
            {
                int i = y * _size + x;
                _cost[i] = CellCost(_origin + new Vector2I(x, y));
                _distance[i] = float.PositiveInfinity;
            }
        }

        if (ShowField)
            QueueRedraw();

        var open = new PriorityQueue<Vector2I, float>();
        _distance[Index(targetCell)] = 0f;
        open.Enqueue(targetCell, 0f);

        while (open.TryDequeue(out Vector2I current, out float priority))
        {
            if (priority > _distance[Index(current)])
                continue;

            foreach (Vector2I step in Neighbors)
            {
                Vector2I next = current + step;
                if (!InWindow(next))
                    continue;

                float enter = _cost[Index(next)];
                if (float.IsPositiveInfinity(enter))
                    continue;

                bool diagonal = step.X != 0 && step.Y != 0;

                // No cutting corners: both side cells must be free of obstacles and walls
                if (diagonal && (HasObstacle(current + new Vector2I(step.X, 0)) || HasObstacle(current + new Vector2I(0, step.Y))))
                    continue;

                float cost = (diagonal ? DiagonalCost : 1f) * enter;

                // Stay a little away from walls
                if (enter <= 1f && TouchesWall(next))
                    cost += NearWallCost;

                float total = _distance[Index(current)] + cost;
                if (total < _distance[Index(next)])
                {
                    _distance[Index(next)] = total;
                    open.Enqueue(next, total);
                }
            }
        }
    }

    private bool TouchesWall(Vector2I cell)
    {
        for (int i = 0; i < 4; i++)
            if (HasObstacle(cell + Neighbors[i]))
                return true;

        return false;
    }

    /// <summary>
    /// Direction to walk from a world position to reach the target, going around (or through)
    /// obstacles. Returns false when there's no field there; walk straight at the target then.
    /// </summary>
    public bool TryGetDirection(Vector2 from, out Vector2 direction)
    {
        direction = Vector2.Zero;

        // Not computed yet
        if (_target == null || _distance == null || _lastVersion == -1)
            return false;

        Vector2I cell = WorldToCell(from);

        if (!InWindow(cell) || float.IsPositiveInfinity(_distance[Index(cell)]))
            return false;

        if (cell == _targetCell)
        {
            direction = (_target.GlobalPosition - from).Normalized();
            return true;
        }

        // Clear view of the target: no need for waypoints
        if (HasClearLine(from, _target.GlobalPosition))
        {
            direction = (_target.GlobalPosition - from).Normalized();
            return true;
        }

        Vector2I best = BestNeighbor(cell);

        if (best == cell)
            return false;

        direction = (CellToWorld(best) - from).Normalized();
        return true;
    }

    /// <summary>The neighbouring cell closest to the target (the cell itself if none is better)</summary>
    private Vector2I BestNeighbor(Vector2I cell)
    {
        Vector2I best = cell;
        float bestDistance = _distance[Index(cell)];

        foreach (Vector2I step in Neighbors)
        {
            Vector2I next = cell + step;
            if (!InWindow(next))
                continue;

            bool diagonal = step.X != 0 && step.Y != 0;
            if (diagonal && (HasObstacle(cell + new Vector2I(step.X, 0)) || HasObstacle(cell + new Vector2I(0, step.Y))))
                continue;

            float d = _distance[Index(next)];
            if (d < bestDistance)
            {
                bestDistance = d;
                best = next;
            }
        }

        return best;
    }

    /// <summary>
    /// Debug: the cell-by-cell route from a world position to the target, as world points.
    /// Empty when there's no field there.
    /// </summary>
    public List<Vector2> GetRoute(Vector2 from, int maxSteps = 120)
    {
        var route = new List<Vector2>();

        if (_target == null || _distance == null || _lastVersion == -1)
            return route;

        Vector2I cell = WorldToCell(from);

        if (!InWindow(cell) || float.IsPositiveInfinity(_distance[Index(cell)]))
            return route;

        route.Add(from);

        for (int i = 0; i < maxSteps && cell != _targetCell; i++)
        {
            Vector2I next = BestNeighbor(cell);
            if (next == cell)
                break;

            cell = next;
            route.Add(CellToWorld(cell));
        }

        return route;
    }

    public override void _Draw()
    {
        if (!ShowField || _distance == null || _lastVersion == -1)
            return;

        float tile = _ground.TileSet.TileSize.X;
        Vector2 half = new(tile / 2f, tile / 2f);
        float maxShown = 60f;

        for (int y = 0; y < _size; y++)
        {
            for (int x = 0; x < _size; x++)
            {
                int i = y * _size + x;
                Vector2I cell = _origin + new Vector2I(x, y);
                float distance = _distance[i];
                Color color;

                if (float.IsPositiveInfinity(_cost[i]))
                    color = new Color(1f, 0f, 0f, 0.35f);                   // wall
                else if (_cost[i] > 1f)
                    color = new Color(1f, 0.6f, 0f, 0.4f);                  // breakable obstacle
                else if (float.IsPositiveInfinity(distance) || distance > maxShown)
                    continue;
                else
                    color = new Color(0f, 1f, 0.3f, 0.25f * (1f - distance / maxShown));

                DrawRect(new Rect2(ToLocal(CellToWorld(cell)) - half, new Vector2(tile, tile)), color);
            }
        }

        DrawRect(new Rect2(ToLocal(CellToWorld(_targetCell)) - half, new Vector2(tile, tile)), new Color(0f, 0.6f, 1f, 0.6f));
    }

    /// <summary>
    /// True if no obstacle or wall sits between the two points. Checked along three parallel
    /// lines so a body (not just a point) can make the trip without catching a corner.
    /// </summary>
    private bool HasClearLine(Vector2 a, Vector2 b)
    {
        Vector2 side = (b - a).Orthogonal().Normalized() * 6f;

        return LineIsFree(a, b) && LineIsFree(a + side, b + side) && LineIsFree(a - side, b - side);
    }

    private bool LineIsFree(Vector2 a, Vector2 b)
    {
        int samples = Mathf.CeilToInt(a.DistanceTo(b) / 8f);

        for (int i = 0; i <= samples; i++)
        {
            Vector2I cell = WorldToCell(a.Lerp(b, samples == 0 ? 0f : i / (float)samples));

            if (!InWindow(cell) || _cost[Index(cell)] > 1f)
                return false;
        }

        return true;
    }
}