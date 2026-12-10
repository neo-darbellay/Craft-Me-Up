using Godot;
using System.Collections.Generic;

public partial class WorldGenerator : Node
{
	private const int TileSize = 16;
	private const int ChunkSize = 16;
	private const int ObstacleHealthPerChunk = 60;
	private const float MinimumObstacleDensityMultiplier = 0.25f;
	private const float MaximumObstacleDensityMultiplier = 2f;

	private const int BedrockSource = 0;
	private const int SandSource = 1;
	private const int StoneSource = 2;
	private const int JungleGrassSource = 3;
	private const int PlainsGrassSource = 4;

	private const int CobblestoneObstacleSource = 0;
	private const int DirtObstacleSource = 1;
	private const int WoodObstacleSource = 3;

	private const int JungleLeavesSource = 0;
	private const int PlainsLeavesSource = 1;

	[Export(PropertyHint.Range, "16,512,16")]
	public int MapSizeInTiles = 256;

	[ExportGroup("Biome weights")]
	[Export(PropertyHint.Range, "0,100,1")]
	public int PlainsWeight = 50;

	[Export(PropertyHint.Range, "0,100,1")]
	public int JungleWeight = 30;

	[Export(PropertyHint.Range, "0,100,1")]
	public int DesertWeight = 15;

	[Export(PropertyHint.Range, "0,100,1")]
	public int MountainWeight = 5;

	private readonly RandomNumberGenerator _random = new();

	private readonly record struct ObstacleDefinition(int Source, int Health);

	private readonly record struct BiomeDefinition(
		string Name,
		int Weight,
		int GroundSource,
		int LeavesSource,
		int FoliageChancePercent,
		ObstacleDefinition[] Obstacles);


	public override void _Ready() => Generate();


	/// <summary>(Re)generates the whole map and puts the player back in the middle of it</summary>
	public void Generate()
	{
		if (GetParent() is not Node2D world)
		{
			GD.PushError("WorldGenerator must be a child of the game world.");
			return;
		}

		_random.Randomize();

		BiomeDefinition[] biomes = CreateBiomes();
		if (!TryChooseBiome(biomes, out BiomeDefinition biome))
			return;

		int mapSize = MapSizeInTiles;
		if (mapSize < 16 || mapSize > 512)
		{
			GD.PushError($"WorldGenerator map size must be between 16 and 512 tiles; received {mapSize}.");
			return;
		}

		TileMapLayer ground = world.GetNode<TileMapLayer>("Ground");
		TileMapLayer foliage = world.GetNode<TileMapLayer>("AboveGround");
		TileMapLayer obstacles = world.GetNode<TileMapLayer>("ObstacleLayer");
		PlayerCharacter player = world.GetNode<PlayerCharacter>("Player");

		ground.Clear();
		foliage.Clear();
		obstacles.Clear();
		(obstacles as ObstacleLayer)?.ResetHealth();

		player.GlobalPosition = ground.ToGlobal(
			new Vector2(mapSize * TileSize / 2f, mapSize * TileSize / 2f));

		HashSet<Vector2I> occupied = ReserveCharacterCells(world, ground, player, mapSize);
		GenerateGround(ground, biome, mapSize);
		GenerateObstacles(obstacles, biome, occupied, mapSize);
		GenerateFoliage(foliage, biome, occupied, mapSize);
		GenerateBorder(ground, mapSize);

		GD.Print($"Generated {mapSize}x{mapSize} map: {biome.Name} biome.");
	}


	private BiomeDefinition[] CreateBiomes()
	{
		return new[]
		{
			new BiomeDefinition(
				"Plains", ClampWeight(PlainsWeight), PlainsGrassSource, PlainsLeavesSource, 4,
				new[] { new ObstacleDefinition(WoodObstacleSource, 10) }),
			new BiomeDefinition(
				"Jungle", ClampWeight(JungleWeight), JungleGrassSource, JungleLeavesSource, 12,
				new[]
				{
					new ObstacleDefinition(WoodObstacleSource, 10),
					new ObstacleDefinition(DirtObstacleSource, 5)
				}),
			new BiomeDefinition(
				"Desert", ClampWeight(DesertWeight), SandSource, -1, 0,
				new[] { new ObstacleDefinition(DirtObstacleSource, 5) }),
			new BiomeDefinition(
				"Mountain", ClampWeight(MountainWeight), StoneSource, -1, 0,
				new[] { new ObstacleDefinition(CobblestoneObstacleSource, 25) })
		};
	}

	private static int ClampWeight(int weight) => System.Math.Clamp(weight, 0, 100);


	private bool TryChooseBiome(BiomeDefinition[] biomes, out BiomeDefinition selected)
	{
		long totalWeight = 0;
		foreach (BiomeDefinition biome in biomes)
			totalWeight += System.Math.Max(0, biome.Weight);

		if (totalWeight == 0)
		{
			GD.PushError("WorldGenerator needs at least one biome with a positive weight.");
			selected = default;
			return false;
		}

		int roll = _random.RandiRange(0, (int)totalWeight - 1);

		foreach (BiomeDefinition biome in biomes)
		{
			if (roll < biome.Weight)
			{
				selected = biome;
				return true;
			}

			roll -= biome.Weight;
		}

		GD.PushError("WorldGenerator could not select a biome from the configured weights.");
		selected = default;
		return false;
	}


	private void GenerateGround(TileMapLayer ground, BiomeDefinition biome, int mapSize)
	{
		for (int y = 0; y < mapSize; y++)
		{
			for (int x = 0; x < mapSize; x++)
			{
				ground.SetCell(
					new Vector2I(x, y),
					biome.GroundSource,
					Vector2I.Zero,
					_random.RandiRange(0, 4));
			}
		}
	}


	private void GenerateBorder(TileMapLayer ground, int mapSize)
	{
		for (int i = -1; i <= mapSize; i++)
		{
			ground.SetCell(new Vector2I(i, -1), BedrockSource, Vector2I.Zero);
			ground.SetCell(new Vector2I(i, mapSize), BedrockSource, Vector2I.Zero);
			ground.SetCell(new Vector2I(-1, i), BedrockSource, Vector2I.Zero);
			ground.SetCell(new Vector2I(mapSize, i), BedrockSource, Vector2I.Zero);
		}
	}


	private void GenerateObstacles(
		TileMapLayer obstacles,
		BiomeDefinition biome,
		HashSet<Vector2I> occupied,
		int mapSize)
	{
		for (int chunkY = 0; chunkY < mapSize; chunkY += ChunkSize)
		{
			for (int chunkX = 0; chunkX < mapSize; chunkX += ChunkSize)
			{
				int chunkRight = System.Math.Min(chunkX + ChunkSize, mapSize);
				int chunkBottom = System.Math.Min(chunkY + ChunkSize, mapSize);
				List<Vector2I> availableCells = new();

				for (int y = chunkY; y < chunkBottom; y++)
				{
					for (int x = chunkX; x < chunkRight; x++)
					{
						Vector2I cell = new(x, y);
						if (!occupied.Contains(cell))
							availableCells.Add(cell);
					}
				}

				float chunkCenterX = (chunkX + chunkRight) / 2f;
				float chunkCenterY = (chunkY + chunkBottom) / 2f;
				float distanceToBorder = Mathf.Min(
					Mathf.Min(chunkCenterX, chunkCenterY),
					Mathf.Min(mapSize - chunkCenterX, mapSize - chunkCenterY));
				float borderProximity = 1f - Mathf.Clamp(distanceToBorder / (mapSize / 2f), 0f, 1f);
				float chunkAreaRatio =
					(chunkRight - chunkX) * (chunkBottom - chunkY) / (float)(ChunkSize * ChunkSize);
				float densityMultiplier = Mathf.Lerp(
					MinimumObstacleDensityMultiplier,
					MaximumObstacleDensityMultiplier,
					borderProximity);
				int remainingHealth = Mathf.RoundToInt(
					ObstacleHealthPerChunk * chunkAreaRatio * densityMultiplier);

				while (remainingHealth > 0 && availableCells.Count > 0)
				{
					List<ObstacleDefinition> validObstacles = new();

					foreach (ObstacleDefinition option in biome.Obstacles)
					{
						if (option.Health <= remainingHealth)
							validObstacles.Add(option);
					}

					if (validObstacles.Count == 0)
						break;

					ObstacleDefinition obstacle = validObstacles[_random.RandiRange(0, validObstacles.Count - 1)];
					int cellIndex = _random.RandiRange(0, availableCells.Count - 1);
					Vector2I cell = availableCells[cellIndex];

					availableCells.RemoveAt(cellIndex);
					occupied.Add(cell);

					obstacles.SetCell(
						cell,
						obstacle.Source,
						Vector2I.Zero,
						_random.RandiRange(0, 4));

					remainingHealth -= obstacle.Health;
				}
			}
		}
	}


	private void GenerateFoliage(
		TileMapLayer foliage,
		BiomeDefinition biome,
		HashSet<Vector2I> occupied,
		int mapSize)
	{
		if (biome.LeavesSource < 0 || biome.FoliageChancePercent <= 0)
			return;

		for (int y = 0; y < mapSize; y++)
		{
			for (int x = 0; x < mapSize; x++)
			{
				Vector2I cell = new(x, y);

				if (occupied.Contains(cell) ||
					_random.RandiRange(1, 100) > biome.FoliageChancePercent)
				{
					continue;
				}

				foliage.SetCell(
					cell,
					biome.LeavesSource,
					Vector2I.Zero,
					_random.RandiRange(0, 4));
			}
		}
	}


	private HashSet<Vector2I> ReserveCharacterCells(
		Node2D world,
		TileMapLayer ground,
		PlayerCharacter player,
		int mapSize)
	{
		HashSet<Vector2I> occupied = new();
		ReserveArea(occupied, ground.LocalToMap(ground.ToLocal(player.GlobalPosition)), mapSize);

		foreach (Node child in world.GetChildren())
		{
			if (child is not Enemy enemy || enemy.IsQueuedForDeletion())
				continue;

			Vector2I center = ground.LocalToMap(ground.ToLocal(enemy.GlobalPosition));

			if (!IsSpawnAreaFree(center, occupied, mapSize))
			{
				if (!TryFindFreeSpawnCell(occupied, mapSize, out center))
				{
					GD.PushError($"WorldGenerator could not find a spawn location for {enemy.Name}.");
					continue;
				}

				enemy.GlobalPosition = ground.ToGlobal(ground.MapToLocal(center));
			}

			ReserveArea(occupied, center, mapSize);
		}

		return occupied;
	}


	private bool TryFindFreeSpawnCell(HashSet<Vector2I> occupied, int mapSize, out Vector2I cell)
	{
		for (int attempt = 0; attempt < mapSize * mapSize; attempt++)
		{
			Vector2I candidate = new(
				_random.RandiRange(1, mapSize - 2),
				_random.RandiRange(1, mapSize - 2));

			if (IsSpawnAreaFree(candidate, occupied, mapSize))
			{
				cell = candidate;
				return true;
			}
		}

		for (int y = 1; y < mapSize - 1; y++)
		{
			for (int x = 1; x < mapSize - 1; x++)
			{
				Vector2I candidate = new(x, y);
				if (IsSpawnAreaFree(candidate, occupied, mapSize))
				{
					cell = candidate;
					return true;
				}
			}
		}

		cell = default;
		return false;
	}


	private static bool IsSpawnAreaFree(Vector2I center, HashSet<Vector2I> occupied, int mapSize)
	{
		if (center.X < 1 || center.X >= mapSize - 1 ||
			center.Y < 1 || center.Y >= mapSize - 1)
		{
			return false;
		}

		for (int y = center.Y - 1; y <= center.Y + 1; y++)
		{
			for (int x = center.X - 1; x <= center.X + 1; x++)
			{
				if (occupied.Contains(new Vector2I(x, y)))
					return false;
			}
		}

		return true;
	}


	private static void ReserveArea(HashSet<Vector2I> occupied, Vector2I center, int mapSize)
	{
		for (int y = center.Y - 1; y <= center.Y + 1; y++)
		{
			for (int x = center.X - 1; x <= center.X + 1; x++)
			{
				if (x >= 0 && x < mapSize && y >= 0 && y < mapSize)
					occupied.Add(new Vector2I(x, y));
			}
		}
	}
}
