using Godot;
using System.Collections.Generic;

/// <summary>One obstacle a biome can place: its tile in Obstacles_Tileset and the health it costs in the generator's budget</summary>
public readonly record struct ObstacleDefinition(int Source, int Health);

/// <summary>Everything that makes up a biome. Just data: create them in Biomes, not here.</summary>
/// <param name="Name">Shown in the log</param>
/// <param name="Weight">How likely the biome is to be picked (0-100, relative to the others)</param>
/// <param name="GroundSource">Ground tile (Ground_Tileset source)</param>
/// <param name="LeavesSource">Foliage tile (AboveGround_Tileset source), -1 for none</param>
/// <param name="FoliageChancePercent">Chance of foliage on each free tile</param>
/// <param name="Obstacles">The obstacles that can be placed</param>
/// <param name="LoadingBackground">Tiled behind the "Generating new terrain..." screen</param>
/// <param name="LiquidSource">Liquid of the pools (Ground_Tileset source), -1 for none</param>
/// <param name="LiquidCoveragePercent">Share of the map covered by the pools</param>
public sealed record Biome(string Name, int Weight, int GroundSource, int LeavesSource, int FoliageChancePercent, ObstacleDefinition[] Obstacles, string LoadingBackground, int LiquidSource = -1, int LiquidCoveragePercent = 0);

/// <summary>
/// The one place for biome data: the tile source ids, the biomes (look, obstacles, weights,
/// loading screen background) and which one the main menu uses. A plain static class, it
/// isn't attached to any node.
/// </summary>
public static class Biomes
{
    // ------------------------------------------------------------ tile source ids

    /// <summary>Sources of Ground_Tileset</summary>
    public static class Ground
    {
        public const int Bedrock = 0;   // the map's border, also a wall for the pathfinding
        public const int Sand = 1;
        public const int Stone = 2;
        public const int JungleGrass = 3;
        public const int PlainsGrass = 4;
        public const int JungleWater = 5;
        public const int PlainsWater = 6;
        public const int NetherPortal = 7;   // the shop's portal
        public const int Lava = 17;
    }

    /// <summary>Sources of Obstacles_Tileset</summary>
    public static class Obstacle
    {
        public const int Cobblestone = 0;
        public const int Dirt = 1;
        public const int Wood = 3;
    }

    /// <summary>Sources of AboveGround_Tileset</summary>
    public static class Leaves
    {
        public const int Jungle = 0;
        public const int Plains = 1;
    }

    // ------------------------------------------------------------ loading screen backgrounds

    // Change one of these (or the Biome's LoadingBackground below) to give a biome its own
    private const string DirtBackground = "res://sprites/Obstacle_Dirt.png";

    // ------------------------------------------------------------ the biomes

    public static readonly Biome Plains = new(
        Name: "Plains",
        Weight: 50,
        GroundSource: Ground.PlainsGrass,
        LeavesSource: Leaves.Plains,
        FoliageChancePercent: 4,
        Obstacles: new[] { new ObstacleDefinition(Obstacle.Wood, 10) },
        LoadingBackground: DirtBackground,
        LiquidSource: Ground.PlainsWater,
        LiquidCoveragePercent: 1);

    public static readonly Biome Jungle = new(
        Name: "Jungle",
        Weight: 30,
        GroundSource: Ground.JungleGrass,
        LeavesSource: Leaves.Jungle,
        FoliageChancePercent: 12,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Wood, 10),
            new ObstacleDefinition(Obstacle.Dirt, 5)
        },
        LoadingBackground: DirtBackground,
        LiquidSource: Ground.JungleWater,
        LiquidCoveragePercent: 2);

    public static readonly Biome Desert = new(
        Name: "Desert",
        Weight: 15,
        GroundSource: Ground.Sand,
        LeavesSource: -1,
        FoliageChancePercent: 0,
        Obstacles: new[] { new ObstacleDefinition(Obstacle.Dirt, 5) },
        LoadingBackground: DirtBackground);

    public static readonly Biome Mountain = new(
        Name: "Mountain",
        Weight: 5,
        GroundSource: Ground.Stone,
        LeavesSource: -1,
        FoliageChancePercent: 0,
        Obstacles: new[] { new ObstacleDefinition(Obstacle.Cobblestone, 25) },
        LoadingBackground: DirtBackground);

    /// <summary>Every biome the world generator can pick</summary>
    public static readonly IReadOnlyList<Biome> All = new[] { Plains, Jungle, Desert, Mountain };

    /// <summary>The biome of the main menu's background world</summary>
    public static Biome Menu => Jungle;

    // ------------------------------------------------------------ picking

    /// <summary>Picks a biome, each one as likely as its Weight. Null if every weight is 0.</summary>
    public static Biome PickRandom(RandomNumberGenerator random)
    {
        int total = 0;
        foreach (Biome biome in All)
            total += Mathf.Clamp(biome.Weight, 0, 100);

        if (total == 0)
        {
            GD.PushError("Biomes needs at least one biome with a positive weight.");
            return null;
        }

        int roll = random.RandiRange(0, total - 1);

        foreach (Biome biome in All)
        {
            int weight = Mathf.Clamp(biome.Weight, 0, 100);

            if (roll < weight)
                return biome;

            roll -= weight;
        }

        return null;
    }
}