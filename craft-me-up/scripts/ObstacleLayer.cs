using Godot;
using System.Collections.Generic;

/// <summary>
/// The obstacles TileMapLayer. Tracks each obstacle's current health,
/// the max health comes from the TileSet's custom data (see GenerateTileSet.gd).
/// </summary>
public partial class ObstacleLayer : TileMapLayer
{
	// Current HP per placed cell (filled lazily on first hit)
	private readonly Dictionary<Vector2I, int> _health = new();

	/// <summary>Forgets the damage of every obstacle (after the world is regenerated)</summary>
	public void ResetHealth()
	{
		_health.Clear();
		Version = 0;
		Generation++;
	}

	/// <summary>Goes up each time an obstacle is destroyed (back to 0 for a new world), so the PathField knows to recompute</summary>
	public int Version { get; private set; }

	/// <summary>Goes up each time the world is regenerated. Unlike Version it never goes back, so a reset can't look like "nothing changed"</summary>
	public int Generation { get; private set; }

	private TileData GetBaseData(Vector2I cell)
	{
		int source = GetCellSourceId(cell);
		if (source == -1) return null;

		var atlas = TileSet.GetSource(source) as TileSetAtlasSource;
		// Alternative 0 holds the data, whatever the flip/rotation
		return atlas?.GetTileData(GetCellAtlasCoords(cell), 0);
	}

	public int GetHealth(Vector2I cell)
	{
		if (_health.TryGetValue(cell, out int hp)) return hp;

		var data = GetBaseData(cell);
		if (data == null) return 0;

		hp = data.GetCustomData("max_health").AsInt32();
		_health[cell] = hp;
		return hp;
	}

	public bool IsInvincible(Vector2I cell)
	{
		var data = GetBaseData(cell);
		return data == null || data.GetCustomData("invincible").AsBool();
	}

	/// <returns>true if the obstacle got destroyed</returns>
	public bool Damage(Vector2I cell, int amount)
	{
		if (IsInvincible(cell)) return false;

		int hp = GetHealth(cell) - amount;

		if (hp <= 0)
		{
			_health.Remove(cell);
			EraseCell(cell);
			Version++;
			return true;
		}

		_health[cell] = hp;
		return false;
	}

	/// <summary>Damage the obstacle at a world position (e.g. a projectile impact)</summary>
	public bool DamageAtWorld(Vector2 worldPos, int amount)
		=> Damage(LocalToMap(ToLocal(worldPos)), amount);
}
