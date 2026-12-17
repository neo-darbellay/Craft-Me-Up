/// <summary>
/// What has to survive the scene changes of a run (map, shop, next map). Plain static data, no node.
/// The score is carried by PlayerCharacter (see ResetRun), the rest of the run lives here.
/// </summary>
public static class RunState
{
    /// <summary>The wave the next map starts with, 0 = a new run (starts at wave 1)</summary>
    public static int Wave { get; set; }

    /// <summary>The player's coins</summary>
    public static int Coins { get; set; }

    /// <summary>The player's lives, 0 = a new run (full lives)</summary>
    public static int Lives { get; set; }

    /// <summary>
    /// The biome of the next map. The shop picks it (for the loading screen's background) and the
    /// WorldGenerator builds it. Null = the generator picks one.
    /// </summary>
    public static Biome NextBiome { get; set; }

    /// <summary>Forgets everything: a brand new run (or a respawn) starts</summary>
    public static void Reset()
    {
        Wave = 0;
        Coins = 0;
        Lives = 0;
        NextBiome = null;
    }
}