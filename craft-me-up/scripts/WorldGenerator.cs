using Godot;
using System.Collections.Generic;

public partial class WorldGenerator : Node
{
	private const int TileSize = 16;
	private const int ChunkSize = 16;
	private const int ObstacleHealthPerChunk = 60;
	private const float MinimumObstacleDensityMultiplier = 0.25f;
	private const float MaximumObstacleDensityMultiplier = 2f;
	// Lakes: their radius in tiles, and how much their shore wobbles (share of the radius)
	private const float MinimumLakeRadius = 3f;
	private const float MaximumLakeRadius = 7f;
	private const float ShoreWobble = 0.35f;
	private const float ShoreNoiseFrequency = 0.15f;
	private const int MaximumLakes = 1000;

	[Export(PropertyHint.Range, "16,512,16")]
	public int MapSizeInTiles = 256;

	private readonly RandomNumberGenerator _random = new();

	// Set by PrepareNextBiome: the biome the next Generate() builds
	private Biome _nextBiome;


	public override void _Ready() => Generate();


	/// <summary>
	/// Picks the biome of the next Generate() right now, so the loading screen can show it.
	/// </summary>
	/// <returns>The biome, null if none could be chosen</returns>
	public Biome PrepareNextBiome()
	{
		_nextBiome = Biomes.PickRandom(_random);
		return _nextBiome;
	}


	/// <summary>(Re)generates the whole map and puts the player back in the middle of it</summary>
	public void Generate()
	{
		if (GetParent() is not Node2D world)
		{
			GD.PushError("WorldGenerator must be a child of the game world.");
			return;
		}

		_random.Randomize();

		Biome biome = _nextBiome ?? Biomes.PickRandom(_random);
		_nextBiome = null;

		if (biome == null)
			return;

		int mapSize = MapSizeInTiles;
		if (mapSize < 16 || mapSize > 512)
		{
			GD.PushError($"WorldGenerator map size must be between 16 and 512 tiles; received {mapSize}.");
			return;
		}

		TileMapLayer belowGround = world.GetNode<TileMapLayer>("BelowGround");
		TileMapLayer ground = world.GetNode<TileMapLayer>("Ground");
		TileMapLayer foliage = world.GetNode<TileMapLayer>("AboveGround");
		TileMapLayer obstacles = world.GetNode<TileMapLayer>("ObstacleLayer");
		PlayerCharacter player = world.GetNode<PlayerCharacter>("Player");

		belowGround.Clear();
		ground.Clear();
		foliage.Clear();
		obstacles.Clear();
		(obstacles as ObstacleLayer)?.ResetHealth();

		player.GlobalPosition = ground.ToGlobal(
			new Vector2(mapSize * TileSize / 2f, mapSize * TileSize / 2f));

		HashSet<Vector2I> occupied = ReserveCharacterCells(world, ground, player, mapSize);
		GenerateGround(ground, biome, mapSize);
		// Before the obstacles and the foliage, so none of them end up in a pool
		GenerateLiquid(ground, belowGround, biome, occupied, mapSize);
		GenerateObstacles(obstacles, biome, occupied, mapSize);
		GenerateFoliage(foliage, biome, occupied, mapSize);
		GenerateBorder(ground, mapSize);

		GD.Print($"Generated {mapSize}x{mapSize} map: {biome.Name} biome.");
	}


	private void GenerateGround(TileMapLayer ground, Biome biome, int mapSize)
	{
		for (int y = 0; y < mapSize; y++)
		{
			for (int x = 0; x < mapSize; x++)
			{
				ground.SetCell(
					new Vector2I(x, y),
					biome.GroundSource,
					Vector2I.Zero,
					TileAlternatives.Random(ground, biome.GroundSource, _random));
			}
		}
	}


	/// <summary>
	/// Digs lakes of the biome's liquid (round shapes with a wobbly shore) until they cover the
	/// wanted share of the map, with sand under them. The lake cells are added to occupied.
	/// </summary>
	private void GenerateLiquid(
		TileMapLayer ground,
		TileMapLayer belowGround,
		Biome biome,
		HashSet<Vector2I> occupied,
		int mapSize)
	{
		if (biome.LiquidSource < 0 || biome.LiquidCoveragePercent <= 0)
			return;

		FastNoiseLite shore = new()
		{
			Seed = (int)_random.Randi(),
			Frequency = ShoreNoiseFrequency
		};

		int remaining = mapSize * mapSize * Mathf.Clamp(biome.LiquidCoveragePercent, 0, 100) / 100;

		for (int lake = 0; lake < MaximumLakes && remaining > 0; lake++)
		{
			Vector2I center = new(_random.RandiRange(0, mapSize - 1), _random.RandiRange(0, mapSize - 1));
			float radius = _random.RandfRange(MinimumLakeRadius, MaximumLakeRadius);
			int reach = Mathf.CeilToInt(radius * (1f + ShoreWobble));

			for (int y = center.Y - reach; y <= center.Y + reach; y++)
			{
				for (int x = center.X - reach; x <= center.X + reach; x++)
				{
					Vector2I cell = new(x, y);

					// Inside the map only, and characters' spawn areas stay dry
					if (x < 0 || x >= mapSize || y < 0 || y >= mapSize || occupied.Contains(cell))
						continue;

					float shoreRadius = radius * (1f + ShoreWobble * shore.GetNoise2D(x, y));

					if (new Vector2(x - center.X, y - center.Y).Length() > shoreRadius)
						continue;

					ground.SetCell(cell, biome.LiquidSource, Vector2I.Zero);
					belowGround.SetCell(cell, Biomes.Ground.Sand, Vector2I.Zero);
					occupied.Add(cell);
					remaining--;
				}
			}
		}
	}


	private void GenerateBorder(TileMapLayer ground, int mapSize)
	{
		for (int i = -1; i <= mapSize; i++)
		{
			ground.SetCell(new Vector2I(i, -1), Biomes.Ground.Bedrock, Vector2I.Zero);
			ground.SetCell(new Vector2I(i, mapSize), Biomes.Ground.Bedrock, Vector2I.Zero);
			ground.SetCell(new Vector2I(-1, i), Biomes.Ground.Bedrock, Vector2I.Zero);
			ground.SetCell(new Vector2I(mapSize, i), Biomes.Ground.Bedrock, Vector2I.Zero);
		}
	}


	private void GenerateObstacles(
		TileMapLayer obstacles,
		Biome biome,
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
						TileAlternatives.Random(obstacles, obstacle.Source, _random));

					remainingHealth -= obstacle.Health;
				}
			}
		}
	}


	private void GenerateFoliage(
		TileMapLayer foliage,
		Biome biome,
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
					TileAlternatives.Random(foliage, biome.LeavesSource, _random));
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