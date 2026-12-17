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
/// <param name="LiquidBedSource">What shows through the liquid (BelowGround layer, Ground_Tileset source)</param>
/// <param name="MinimumWaveToAppear">First wave at which this biome can be selected</param>
public sealed record Biome(string Name, int Weight, int GroundSource, int LeavesSource, int FoliageChancePercent, ObstacleDefinition[] Obstacles, string LoadingBackground, int LiquidSource = -1, int LiquidCoveragePercent = 0, int LiquidBedSource = Biomes.Ground.Sand, int MinimumWaveToAppear = 1);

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
        public const int Cushion = 8;        // the shop's stalls
        public const int Snow = 9;
        public const int Gravel = 10;
        public const int RedSand = 11;
        public const int Podzol = 12;
        public const int Mycelium = 13;
        public const int Netherrack = 14;
        public const int SoulSand = 15;
        public const int DirtPath = 16;
        public const int Lava = 17;
    }

    /// <summary>Sources of Obstacles_Tileset (their health is in the tileset's max_health, keep the two the same)</summary>
    public static class Obstacle
    {
        public const int Cobblestone = 0;   // 25
        public const int Dirt = 1;          // 5
        public const int Spawner = 2;       // invincible
        public const int Wood = 3;          // 10
        public const int Obsidian = 4;      // 100
        public const int Ice = 5;           // 5
        public const int Cactus = 6;        // 5
        public const int Glowstone = 7;     // 5
        public const int NetherBricks = 8;  // 25
        public const int Bookshelf = 9;     // 10
        public const int CraftingTable = 10; // 10
        public const int HayBale = 11;      // 10
    }

    /// <summary>Sources of AboveGround_Tileset</summary>
    public static class Leaves
    {
        public const int Jungle = 0;
        public const int Plains = 1;
        public const int Cherry = 2;
        public const int DeadBush = 3;
        public const int Spruce = 4;
    }

    // ------------------------------------------------------------ loading screen backgrounds

    // Representative textures tiled behind the loading screen for each biome.
    private const string PlainsBackground = "res://sprites/Ground_Plains_Grass.png";
    private const string JungleBackground = "res://sprites/Ground_Jungle_Grass.png";
    private const string TaigaBackground = "res://sprites/Ground_Podzol.png";
    private const string SnowBackground = "res://sprites/Ground_Snow.png";
    private const string DesertBackground = "res://sprites/Ground_Sand.png";
    private const string CherryGroveBackground = "res://sprites/AboveGround_Cherry_Leaves.png";
    private const string BadlandsBackground = "res://sprites/Ground_RedSand.png";
    private const string MountainBackground = "res://sprites/Ground_Stone.png";
    private const string MushroomFieldsBackground = "res://sprites/Ground_Mycelium.png";
    private const string NetherWastesBackground = "res://sprites/Ground_Netherrack.png";
    private const string SoulSandValleyBackground = "res://sprites/Ground_SoulSand.png";

    // ------------------------------------------------------------ the biomes

    public static readonly Biome Plains = new(
        Name: "Plains",
        Weight: 28,
        GroundSource: Ground.PlainsGrass,
        LeavesSource: Leaves.Plains,
        FoliageChancePercent: 4,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Wood, 10),
            new ObstacleDefinition(Obstacle.HayBale, 10)
        },
        LoadingBackground: PlainsBackground,
        LiquidSource: Ground.PlainsWater,
        LiquidCoveragePercent: 1);

    public static readonly Biome Jungle = new(
        Name: "Jungle",
        Weight: 15,
        GroundSource: Ground.JungleGrass,
        LeavesSource: Leaves.Jungle,
        FoliageChancePercent: 12,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Wood, 10),
            new ObstacleDefinition(Obstacle.Dirt, 5)
        },
        LoadingBackground: JungleBackground,
        LiquidSource: Ground.JungleWater,
        LiquidCoveragePercent: 2);

    public static readonly Biome Taiga = new(
        Name: "Taiga",
        Weight: 10,
        GroundSource: Ground.Podzol,
        LeavesSource: Leaves.Spruce,
        FoliageChancePercent: 8,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Wood, 10),
            new ObstacleDefinition(Obstacle.Dirt, 5),
            new ObstacleDefinition(Obstacle.Cobblestone, 25)
        },
        LoadingBackground: TaigaBackground,
        LiquidSource: Ground.PlainsWater,
        LiquidCoveragePercent: 1);

    public static readonly Biome Snow = new(
        Name: "Snow",
        Weight: 10,
        GroundSource: Ground.Snow,
        LeavesSource: Leaves.Spruce,
        FoliageChancePercent: 5,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Ice, 5),
            new ObstacleDefinition(Obstacle.Wood, 10)
        },
        LoadingBackground: SnowBackground);

    public static readonly Biome Desert = new(
        Name: "Desert",
        Weight: 10,
        GroundSource: Ground.Sand,
        LeavesSource: Leaves.DeadBush,
        FoliageChancePercent: 2,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Cactus, 5),
            new ObstacleDefinition(Obstacle.Dirt, 5)
        },
        LoadingBackground: DesertBackground);

    public static readonly Biome CherryGrove = new(
        Name: "Cherry Grove",
        Weight: 8,
        GroundSource: Ground.PlainsGrass,
        LeavesSource: Leaves.Cherry,
        FoliageChancePercent: 14,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Wood, 10),
            new ObstacleDefinition(Obstacle.Dirt, 5)
        },
        LoadingBackground: CherryGroveBackground,
        LiquidSource: Ground.PlainsWater,
        LiquidCoveragePercent: 2);

    public static readonly Biome Badlands = new(
        Name: "Badlands",
        Weight: 6,
        GroundSource: Ground.RedSand,
        LeavesSource: Leaves.DeadBush,
        FoliageChancePercent: 3,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Cactus, 5),
            new ObstacleDefinition(Obstacle.Cobblestone, 25)
        },
        LoadingBackground: BadlandsBackground,
        MinimumWaveToAppear: 10);

    public static readonly Biome Mountain = new(
        Name: "Mountain",
        Weight: 5,
        GroundSource: Ground.Stone,
        LeavesSource: -1,
        FoliageChancePercent: 0,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Cobblestone, 25),
            new ObstacleDefinition(Obstacle.Dirt, 5)
        },
        LoadingBackground: MountainBackground);

    public static readonly Biome MushroomFields = new(
        Name: "Mushroom Fields",
        Weight: 4,
        GroundSource: Ground.Mycelium,
        LeavesSource: -1,
        FoliageChancePercent: 0,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.Dirt, 5),
            new ObstacleDefinition(Obstacle.Wood, 10)
        },
        LoadingBackground: MushroomFieldsBackground,
        LiquidSource: Ground.PlainsWater,
        LiquidCoveragePercent: 3,
        MinimumWaveToAppear: 15);

    public static readonly Biome NetherWastes = new(
        Name: "Nether Wastes",
        Weight: 2,
        GroundSource: Ground.Netherrack,
        LeavesSource: -1,
        FoliageChancePercent: 0,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.NetherBricks, 25),
            new ObstacleDefinition(Obstacle.Glowstone, 5)
        },
        LoadingBackground: NetherWastesBackground,
        LiquidSource: Ground.Lava,
        LiquidCoveragePercent: 2,
        LiquidBedSource: Ground.Netherrack,
        MinimumWaveToAppear: 20);

    public static readonly Biome SoulSandValley = new(
        Name: "Soul Sand Valley",
        Weight: 2,
        GroundSource: Ground.SoulSand,
        LeavesSource: -1,
        FoliageChancePercent: 0,
        Obstacles: new[]
        {
            new ObstacleDefinition(Obstacle.NetherBricks, 25),
            new ObstacleDefinition(Obstacle.Glowstone, 5)
        },
        LoadingBackground: SoulSandValleyBackground,
        MinimumWaveToAppear: 30);

    /// <summary>Every biome the world generator can pick</summary>
    public static readonly IReadOnlyList<Biome> All = new[]
    {
        Plains, Jungle, Taiga, Snow, Desert, CherryGrove, Badlands, Mountain, MushroomFields, NetherWastes, SoulSandValley
    };

    /// <summary>The biome of the main menu's background world</summary>
    public static Biome Menu => Jungle;

    // ------------------------------------------------------------ picking

    /// <summary>Picks a currently available biome, weighted by Weight. Null if none have positive weight.</summary>
    public static Biome PickRandom(RandomNumberGenerator random, int currentWave = 1)
    {
        int total = 0;
        foreach (Biome biome in All)
        {
            if (currentWave >= biome.MinimumWaveToAppear)
                total += Mathf.Clamp(biome.Weight, 0, 100);
        }

        if (total == 0)
        {
            GD.PushError($"No biome with a positive weight is available at wave {currentWave}.");
            return null;
        }

        int roll = random.RandiRange(0, total - 1);

        foreach (Biome biome in All)
        {
            if (currentWave < biome.MinimumWaveToAppear)
                continue;

            int weight = Mathf.Clamp(biome.Weight, 0, 100);

            if (roll < weight)
                return biome;

            roll -= weight;
        }

        return null;
    }
}