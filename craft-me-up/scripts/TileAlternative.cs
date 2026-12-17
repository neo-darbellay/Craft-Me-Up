using Godot;

/// <summary>
/// Picks a random rotation for a tile. Only the tiles that rotate (see GenerateTileSet.gd:
/// dirt, grass, sand, stone, bedrock...) have alternatives, the others only have alternative 0,
/// so the TileSet is asked instead of assuming ids 0 to 4 exist.
/// </summary>
public static class TileAlternatives
{
    /// <returns>The id of a random alternative of the tile, 0 if it has none</returns>
    public static int Random(TileMapLayer layer, int source, RandomNumberGenerator random)
    {
        if (layer.TileSet?.GetSource(source) is not TileSetAtlasSource atlas)
            return 0;

        int count = atlas.GetAlternativeTilesCount(Vector2I.Zero);

        return count <= 1
            ? 0
            : atlas.GetAlternativeTileId(Vector2I.Zero, random.RandiRange(0, count - 1));
    }
}