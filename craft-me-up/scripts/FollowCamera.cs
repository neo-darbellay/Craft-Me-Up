using Godot;

/// <summary>
/// The game's camera. Follows the player and is clamped to the map, and the mouse wheel zooms in and out.
/// Same behaviour as the C# version (UpdateCamera / ClampCamera / OnMouseWheel):
///  - the camera is centered on the player
///  - it never shows anything outside the map, and if the view is bigger than the map, the map is centered
///  - mouse wheel up zooms in, wheel down zooms out, by 0.1 per notch, between 0.5 and 2 (starts at 1)
/// It keeps working while the game is paused, like the C# version.
/// </summary>
public partial class FollowCamera : Camera2D
{
	[ExportGroup("Zoom")]
	[Export]
	public float StartZoom = 1f;

	[Export]
	public float MinZoom = 0.5f;

	[Export]
	public float MaxZoom = 2f;

	[Export]
	public float ZoomStep = 0.1f;

	/// <summary>
	/// The C# version's tiles are 32px and the Godot ones are 16px, so the zoom values are multiplied by this
	/// to show the same part of the world (zoom 1 = 40x22 tiles on a 1280x720 screen, like the C# version)
	/// </summary>
	[Export]
	public float WorldScale = 2f;

	[ExportGroup("Map")]
	[Export]
	public NodePath GroundPath = "../Ground";

	[Export]
	public NodePath ObstaclesPath = "../ObstacleLayer";

	private float _zoom;
	private Rect2 _mapBounds;
	private Node2D _player;


	public override void _Ready()
	{
		// Keep following and zooming while the game is paused
		ProcessMode = ProcessModeEnum.Always;

		_zoom = Mathf.Clamp(StartZoom, MinZoom, MaxZoom);
		ApplyZoom();

		ComputeMapBounds();

		// Start right on the player, no travelling from the origin
		UpdateCamera();
	}


	public override void _Process(double delta)
	{
		UpdateCamera();
	}


	// _Input and not _UnhandledInput: the pause menu's overlay would swallow the wheel events
	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventMouseButton { Pressed: true } mouse)
			return;

		// Small zoom value = zoom out, big zoom value = zoom in
		if (mouse.ButtonIndex == MouseButton.WheelUp)
			SetZoom(_zoom + ZoomStep);
		else if (mouse.ButtonIndex == MouseButton.WheelDown)
			SetZoom(_zoom - ZoomStep);
	}


	private void SetZoom(float zoom)
	{
		// Snapping avoids float drift after many notches (0.1 + 0.1 + ... != 1.0)
		_zoom = Mathf.Clamp(Mathf.Snapped(zoom, ZoomStep), MinZoom, MaxZoom);
		ApplyZoom();
	}


	private void ApplyZoom()
	{
		Zoom = Vector2.One * _zoom * WorldScale;
	}


	/// <summary>The map is whatever the ground and obstacle layers cover</summary>
	private void ComputeMapBounds()
	{
		bool found = false;

		foreach (NodePath path in new[] { GroundPath, ObstaclesPath })
		{
			if (GetNodeOrNull<TileMapLayer>(path) is not TileMapLayer layer || layer.TileSet == null)
				continue;

			Rect2I cells = layer.GetUsedRect();

			if (cells.Size == Vector2I.Zero)
				continue;

			Vector2 tile = layer.TileSet.TileSize;

			Vector2 topLeft = layer.ToGlobal(new Vector2(cells.Position.X, cells.Position.Y) * tile);
			Vector2 size = new Vector2(cells.Size.X, cells.Size.Y) * tile;

			Rect2 rect = new Rect2(topLeft, size);

			_mapBounds = found ? _mapBounds.Merge(rect) : rect;
			found = true;
		}

		// No map found: no clamping
		if (!found)
			_mapBounds = new Rect2(new Vector2(-1e9f, -1e9f), new Vector2(2e9f, 2e9f));
	}


	private void UpdateCamera()
	{
		if (!IsInstanceValid(_player))
			_player = GetTree().GetFirstNodeInGroup("player") as Node2D;

		if (_player == null)
			return;

		// What the screen shows, in world pixels
		Vector2 view = GetViewportRect().Size / Zoom;

		GlobalPosition = new Vector2(
			ClampAxis(_player.GlobalPosition.X, view.X, _mapBounds.Position.X, _mapBounds.End.X),
			ClampAxis(_player.GlobalPosition.Y, view.Y, _mapBounds.Position.Y, _mapBounds.End.Y));
	}


	/// <summary>Clamps the camera's center on one axis, or centers the map if the view is bigger than it</summary>
	private static float ClampAxis(float center, float viewSize, float min, float max)
	{
		if (viewSize >= max - min)
			return (min + max) / 2f;

		return Mathf.Clamp(center, min + viewSize / 2f, max - viewSize / 2f);
	}
}
