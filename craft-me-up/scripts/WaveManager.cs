using Godot;
using System.Collections.Generic;
using System.Threading.Tasks;

public partial class WaveManager : Node
{
	private const int BaseEnemyCount = 3;
	private const int TileSize = 16;
	private const int SpawnAttempts = 100;
	private const int MinimumSpawnDistanceInTiles = 8;
	private const int FallbackSpawnDistanceInTiles = 2;
	private const double InitialGracePeriodSeconds = 3.0;
	private const double BetweenWaveGracePeriodSeconds = 3.0;

	// A boss wave happens every N waves. When several apply, the biggest boss replaces the smaller, and the number of bosses is wave / N
	// Keep each interval a multiple of the smaller ones, or a boss wave can get skipped
	private const int SpiderJockeyWaveInterval = 10;
	private const int WitherSkeletonWaveInterval = 20;
	private const int WitherWaveInterval = 50;
	private const int DragonWaveInterval = 100;

	private static readonly EnemyTypeWeight[] NormalEnemyTypes =
	{
		new(PlayerCharacter.Type.Zombie, 1),
		new(PlayerCharacter.Type.Skeleton, 3),
		new(PlayerCharacter.Type.Baby_Zombie, 5),
		new(PlayerCharacter.Type.Zombie_Pigman, 10),
		new(PlayerCharacter.Type.Blaze, 20)
	};

	[Export]
	public PackedScene EnemyScene;

	[ExportGroup("Mob spawn cooldown")]
	/// <summary>Seconds between two spawns in wave 1 (a small random delay is added on top)</summary>
	[Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")]
	public float StartingMobSpawnCooldown = 1.0f;

	/// <summary>How much the cooldown shrinks with each wave</summary>
	[Export(PropertyHint.Range, "0,0.5,0.005,suffix:s")]
	public float MobSpawnCooldownReductionPerWave = 0.02f;

	/// <summary>The cooldown never goes below this (before the random delay)</summary>
	[Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")]
	public float MinimumMobSpawnCooldown = 0.25f;

	private readonly RandomNumberGenerator _random = new();
	private readonly List<PlayerCharacter.Type> _pendingEnemies = new();
	private readonly HashSet<Enemy> _activeEnemies = new();
	private readonly HashSet<Vector2I> _spawnedCells = new();

	private Node2D _world;
	private PlayerCharacter _player;
	private GameHud _hud;
	private LoadingScreen _loadingScreen;
	private WorldGenerator _worldGenerator;
	private TileMapLayer _ground;
	private TileMapLayer _obstacles;
	private int _nextEnemyIndex;
	private double _timer;
	private ulong _lastTimerTick;
	private WaveState _state = WaveState.Finished;

	// The current wave has bosses: the world is rebuilt once the wave is cleared
	private bool _waveHasBoss;

	public int CurrentWave { get; private set; } = 1;

	private enum WaveState
	{
		WaitingToStart,
		Spawning,
		WaitingForEnemies,
		RegeneratingWorld,
		Finished
	}

	private readonly record struct EnemyTypeWeight(PlayerCharacter.Type Type, int Weight);


	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		_world = GetParent() as Node2D;
		if (_world == null)
		{
			GD.PushError("WaveManager must be a child of the game world.");
			return;
		}

		_player = _world.GetNodeOrNull<PlayerCharacter>("Player");
		_hud = _world.GetNodeOrNull<GameHud>("GameHud");
		_loadingScreen = _world.GetNodeOrNull<LoadingScreen>("LoadingScreen");
		_worldGenerator = _world.GetNodeOrNull<WorldGenerator>("WorldGenerator");
		_ground = _world.GetNodeOrNull<TileMapLayer>("Ground");
		_obstacles = _world.GetNodeOrNull<TileMapLayer>("ObstacleLayer");

		if (_player == null || _hud == null || _worldGenerator == null || _ground == null || _obstacles == null)
		{
			GD.PushError("WaveManager requires Player, GameHud, WorldGenerator, Ground, and ObstacleLayer nodes.");
			return;
		}

		if (EnemyScene == null)
		{
			GD.PushError("WaveManager has no EnemyScene assigned.");
			return;
		}

		if (_worldGenerator.MapSizeInTiles < 16 || _worldGenerator.MapSizeInTiles > 512)
		{
			GD.PushError($"WaveManager received an invalid map size: {_worldGenerator.MapSizeInTiles}.");
			return;
		}

		_random.Randomize();
		_hud.SetWaveNumber(CurrentWave);
		UpdateEnemiesRemaining();

		if (_player.Lives <= 0)
		{
			_state = WaveState.Finished;
			return;
		}

		_state = WaveState.WaitingToStart;
		_timer = InitialGracePeriodSeconds;
		_lastTimerTick = Time.GetTicksMsec();
	}


	private double ConsumeRealDelta()
	{
		ulong now = Time.GetTicksMsec();
		double elapsed = (now - _lastTimerTick) / 1000.0;
		_lastTimerTick = now;
		return elapsed;
	}


	public override void _PhysicsProcess(double delta)
	{
		if (GetTree().Paused)
		{
			_lastTimerTick = Time.GetTicksMsec();
			return;
		}

		if (_state == WaveState.Finished)
			return;

		if (_player.Lives <= 0)
			return;

		if (_timer > 0)
		{
			_timer -= ConsumeRealDelta();
			if (_timer > 0)
				return;
		}

		switch (_state)
		{
			case WaveState.WaitingToStart:
				BuildWave();
				_state = WaveState.Spawning;
				break;

			case WaveState.Spawning:
				SpawnNextEnemy();
				break;

			case WaveState.WaitingForEnemies:
				if (_activeEnemies.Count > 0)
					return;

				_player.Heal(1);

				CurrentWave++;
				_hud.SetWaveNumber(CurrentWave);

				if (_waveHasBoss)
				{
					// Fire and forget: the state stays RegeneratingWorld until it's done
					_ = RegenerateWorldAsync();
					break;
				}

				_state = WaveState.WaitingToStart;
				_timer = BetweenWaveGracePeriodSeconds;
				_lastTimerTick = Time.GetTicksMsec();
				break;

			case WaveState.RegeneratingWorld:
				break;
		}
	}


	/// <summary>Back to wave 1 with no score and no enemies (after a respawn)</summary>
	public void Reset()
	{
		if (_player == null || _hud == null)
			return;

		_activeEnemies.Clear();
		_pendingEnemies.Clear();
		_spawnedCells.Clear();
		_nextEnemyIndex = 0;

		_waveHasBoss = false;
		CurrentWave = 1;
		_hud.SetWaveNumber(CurrentWave);
		UpdateEnemiesRemaining();

		_state = WaveState.WaitingToStart;
		_timer = InitialGracePeriodSeconds;
		_lastTimerTick = Time.GetTicksMsec();
	}


	/// <summary>
	/// Rebuilds the map behind the loading screen (waves, score and coins are untouched), then
	/// starts the usual pause before the next wave.
	/// </summary>
	private async Task RegenerateWorldAsync()
	{
		_state = WaveState.RegeneratingWorld;
		_waveHasBoss = false;

		if (_loadingScreen != null)
		{
			Biome biome = _worldGenerator.PrepareNextBiome();
			await _loadingScreen.RunAsync(biome, RegenerateWorld);
		}
		else
		{
			RegenerateWorld();
		}

		_state = WaveState.WaitingToStart;
		_timer = BetweenWaveGracePeriodSeconds;
		_lastTimerTick = Time.GetTicksMsec();
	}


	private void RegenerateWorld()
	{
		// Shots still flying would end up inside the new map
		foreach (Node shot in GetTree().GetNodesInGroup("projectiles"))
			shot.QueueFree();

		_spawnedCells.Clear();

		// Also puts the player back in the middle of the new map
		_worldGenerator.Generate();
	}


	/// <summary>Enemies still to kill this wave: the ones alive plus the ones not spawned yet</summary>
	private void UpdateEnemiesRemaining()
	{
		int notSpawnedYet = Mathf.Max(0, _pendingEnemies.Count - _nextEnemyIndex);
		_hud.SetEnemiesRemaining(_activeEnemies.Count + notSpawnedYet);
	}


	private void BuildWave()
	{
		_pendingEnemies.Clear();
		_spawnedCells.Clear();
		_nextEnemyIndex = 0;

		int additionalEnemies = _random.RandiRange(CurrentWave, CurrentWave * 3 - 1);
		int remainingEnemyBudget = BaseEnemyCount + additionalEnemies;

		while (remainingEnemyBudget > 0)
		{
			EnemyTypeWeight selected = SelectNormalEnemyType(CurrentWave);
			_pendingEnemies.Add(selected.Type);
			remainingEnemyBudget -= System.Math.Max(1, selected.Weight);
		}

		int enemiesBeforeBosses = _pendingEnemies.Count;
		AddBossesForWave(CurrentWave);
		_waveHasBoss = _pendingEnemies.Count > enemiesBeforeBosses;
		UpdateEnemiesRemaining();
	}


	private EnemyTypeWeight SelectNormalEnemyType(int waveNumber)
	{
		double totalWeight = 0;

		foreach (EnemyTypeWeight enemyType in NormalEnemyTypes)
			totalWeight += GetWaveWeight(enemyType, waveNumber);

		double roll = _random.Randf() * totalWeight;

		foreach (EnemyTypeWeight enemyType in NormalEnemyTypes)
		{
			double weight = GetWaveWeight(enemyType, waveNumber);
			if (roll <= weight)
				return enemyType;

			roll -= weight;
		}

		return NormalEnemyTypes[^1];
	}


	private static double GetWaveWeight(EnemyTypeWeight enemyType, int waveNumber)
	{
		double baseChance = 1.0 / enemyType.Weight;
		double waveEffect = 1.0 + waveNumber * 0.05 * enemyType.Weight;
		return baseChance * waveEffect;
	}


	private void AddBossesForWave(int waveNumber)
	{
		// The smallest interval: no boss on the other waves
		if (waveNumber % SpiderJockeyWaveInterval != 0)
			return;

		int bossCount;
		PlayerCharacter.Type bossType;

		if (waveNumber % DragonWaveInterval == 0)
		{
			bossCount = waveNumber / DragonWaveInterval;
			bossType = PlayerCharacter.Type.Dragon;
		}
		else if (waveNumber % WitherWaveInterval == 0)
		{
			bossCount = waveNumber / WitherWaveInterval;
			bossType = PlayerCharacter.Type.Wither;
		}
		else if (waveNumber % WitherSkeletonWaveInterval == 0)
		{
			bossCount = waveNumber / WitherSkeletonWaveInterval;
			bossType = PlayerCharacter.Type.WitherSkeleton;
		}
		else
		{
			bossCount = waveNumber / SpiderJockeyWaveInterval;
			bossType = PlayerCharacter.Type.SpiderJockey;
		}

		for (int i = 0; i < bossCount; i++)
			_pendingEnemies.Add(bossType);
	}


	private void SpawnNextEnemy()
	{
		if (_nextEnemyIndex >= _pendingEnemies.Count)
		{
			_state = WaveState.WaitingForEnemies;
			_timer = 0;
			return;
		}

		PlayerCharacter.Type enemyType = _pendingEnemies[_nextEnemyIndex++];

		if (TryFindSpawnPosition(out Vector2 spawnPosition))
		{
			Enemy enemy = EnemyScene.Instantiate<Enemy>();
			enemy.CharType = enemyType;
			enemy.Position = _world.ToLocal(spawnPosition);
			enemy.Died += (score, coins) => OnEnemyDied(enemy, score, coins);
			_activeEnemies.Add(enemy);
			_world.AddChild(enemy);
		}
		else
		{
			GD.PushWarning($"Wave {CurrentWave}: no clear spawn tile was found for {enemyType}; skipping it.");
		}

		UpdateEnemiesRemaining();

		if (_nextEnemyIndex >= _pendingEnemies.Count)
		{
			_state = WaveState.WaitingForEnemies;
			_timer = 0;
		}
		else
		{
			float cooldown = Mathf.Max(
				MinimumMobSpawnCooldown,
				StartingMobSpawnCooldown - (CurrentWave - 1) * MobSpawnCooldownReductionPerWave);

			_timer = cooldown + _random.RandfRange(0.1f, 0.5f);
		}
	}


	private bool TryFindSpawnPosition(out Vector2 spawnPosition)
	{
		for (int attempt = 0; attempt < SpawnAttempts; attempt++)
		{
			float angle = _random.Randf() * Mathf.Pi * 2f;
			float distance = _random.RandfRange(
				MinimumSpawnDistanceInTiles * TileSize,
				MinimumSpawnDistanceInTiles * 2f * TileSize + TileSize);
			Vector2 candidate = _player.GlobalPosition +
				new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
			Vector2I cell = _ground.LocalToMap(_ground.ToLocal(candidate));

			if (!IsSpawnCellValid(cell, MinimumSpawnDistanceInTiles * TileSize))
				continue;

			_spawnedCells.Add(cell);
			spawnPosition = _ground.ToGlobal(_ground.MapToLocal(cell));
			return true;
		}

		if (TryFindFallbackSpawnCell(MinimumSpawnDistanceInTiles * TileSize, out Vector2I fallbackCell) ||
			TryFindFallbackSpawnCell(FallbackSpawnDistanceInTiles * TileSize, out fallbackCell))
		{
			_spawnedCells.Add(fallbackCell);
			spawnPosition = _ground.ToGlobal(_ground.MapToLocal(fallbackCell));
			return true;
		}

		spawnPosition = Vector2.Zero;
		return false;
	}


	private bool TryFindFallbackSpawnCell(float minimumDistance, out Vector2I selectedCell)
	{
		List<Vector2I> availableCells = new();
		int mapSize = _worldGenerator.MapSizeInTiles;

		for (int y = 1; y < mapSize - 1; y++)
		{
			for (int x = 1; x < mapSize - 1; x++)
			{
				Vector2I cell = new(x, y);
				if (IsSpawnCellValid(cell, minimumDistance))
					availableCells.Add(cell);
			}
		}

		if (availableCells.Count == 0)
		{
			selectedCell = default;
			return false;
		}

		selectedCell = availableCells[_random.RandiRange(0, availableCells.Count - 1)];
		return true;
	}


	private bool IsSpawnCellValid(Vector2I cell, float minimumDistance)
	{
		int mapSize = _worldGenerator.MapSizeInTiles;
		if (cell.X < 1 || cell.X >= mapSize - 1 || cell.Y < 1 || cell.Y >= mapSize - 1)
			return false;

		if (_spawnedCells.Contains(cell) || _obstacles.GetCellSourceId(cell) != -1)
			return false;

		if (PathField.IsLiquid(_ground.GetCellSourceId(cell)))
			return false;

		Vector2 position = _ground.ToGlobal(_ground.MapToLocal(cell));
		if (position.DistanceSquaredTo(_player.GlobalPosition) < minimumDistance * minimumDistance)
			return false;

		float minimumEnemySpacingSquared = TileSize * TileSize;
		foreach (Enemy enemy in _activeEnemies)
		{
			if (position.DistanceSquaredTo(enemy.GlobalPosition) < minimumEnemySpacingSquared)
				return false;
		}

		return true;
	}


	private void OnEnemyDied(Enemy enemy, int score, int coins)
	{
		if (!_activeEnemies.Remove(enemy))
			return;

		if (enemy.IsBoss)
			_player.Heal(1);

		_player.AddScore(score);
		_player.AddCoins(coins);
		UpdateEnemiesRemaining();
	}
}