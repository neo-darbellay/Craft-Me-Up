using Godot;
using System.Collections.Generic;

/// <summary>
/// The main menu's background show: a bot (aim assist on) that dodges everything fights
/// scenarios of random enemies. When it dies it disappears, the enemies freeze, then the
/// enemies leave, the bot respawns and a new scenario starts.
/// Added as a child of the MainMenu (see MainMenu._Ready).
/// </summary>
public partial class MenuDemo : Node
{
	private enum State { Playing, Dead, Respawning }

	private enum Scenario { Calm, Stroll, Archers, Rush, Siege, Overrun }

	// Seconds
	private const float DeathPause = 2.5f;      // everything frozen, the bot is gone
	private const float RespawnDelay = 1.0f;    // empty map before the bot comes back
	private const float HealInterval = 4f;      // 1 HP back after this long without damage

	// Regular scenarios the bot survives before an Overrun is thrown at it
	private const int ScenariosBeforeOverrun = 3;

	// Dodging: candidate directions, and how far ahead they are simulated
	private const int Directions = 24;
	private const int Steps = 6;
	private const float StepTime = 0.1f;
	private const float BotRadius = 7.5f;
	private const float WallMargin = 28f;

	// Keeps the actors in sight: out of the menu card (plus this margin) and on screen
	private const float CardMargin = 14f;
	private const float StayInsideMargin = 10f;

	// Enemies appear on the edge of the screen, never too close to the bot
	private const float SpawnInset = 20f;
	private const float MinSpawnDistance = 160f;

	// Fleeing: when too much is going on around the bot, it runs to the most open part of the screen
	private const float FleeRadius = 300f;          // threats closer than this add to the pressure
	private const float FleeStartPressure = 2.0f;   // pressure that makes the bot flee...
	private const float FleeStopPressure = 1.0f;    // ...and the one below which it calms down
	private const float FleeRethinkTime = 0.6f;     // seconds between two looks for the most open spot
	private const float FleeGridStep = 60f;         // spacing of the spots that are compared
	private const float FleeEdgeMargin = 70f;       // never flee closer than this to the screen's edge
	private const float FleeTargetWeight = 0.06f;   // how much the dodging cost cares about the open spot (wandering: 0.015)

	// The Overrun scenario is made to kill the bot (it's how the show loops): set to true to let it flee there too
	private const bool FleeInOverrun = false;

	private readonly record struct Threat(Vector2 Position, Vector2 Velocity, float Radius, float Reach, float HitCost);

	private static readonly PlayerCharacter.Type[] SiegeTypes =
	{
		PlayerCharacter.Type.Zombie,
		PlayerCharacter.Type.Skeleton,
		PlayerCharacter.Type.Blaze,
		PlayerCharacter.Type.Zombie_Pigman,
		PlayerCharacter.Type.Baby_Zombie
	};

	private static readonly Scenario[] RegularScenarios =
		{ Scenario.Stroll, Scenario.Archers, Scenario.Rush, Scenario.Siege };

	private readonly RandomNumberGenerator _rng = new();
	private readonly List<Threat> _threats = new();

	private Control _menu;
	private Rect2? _cardArea;
	private PackedScene _enemyScene;
	private PlayerCharacter _bot;

	private State _state = State.Playing;
	private float _stateTimer;

	private Scenario _scenario = Scenario.Calm;
	private Scenario _lastRegular = Scenario.Calm;
	private float _scenarioTime;
	private float _scenarioDuration;
	private float _spawnTimer;
	private int _survived;

	private Vector2 _lastDirection;
	private Vector2 _wanderTarget;
	private float _wanderTimer;
	private bool _fleeing;
	private float _fleeTimer;
	private int _lastLives;
	private float _healTimer;


	public override void _Ready()
	{
		_menu = GetParent<Control>();
		_rng.Randomize();

		_enemyScene = GD.Load<PackedScene>("res://assets/Enemy.tscn");

		// Projectiles are drawn over the menu's dim layer by default, keep them under it
		_menu.ChildEnteredTree += node =>
		{
			if (node is Projectile projectile)
				projectile.ZIndex = 2;
		};

		_bot = GD.Load<PackedScene>("res://assets/player_character.tscn").Instantiate<PlayerCharacter>();
		_bot.IsBot = true;
		_bot.CustomTexture = GD.Load<Texture2D>("res://sprites/Character_Alex.png");
		_bot.Died += OnBotDied;
		_bot.HealthChanged += OnBotHealthChanged;
		_menu.AddChild(_bot);
		_bot.GlobalPosition = PickRespawnPosition();
		_lastLives = _bot.Lives;

		StartScenario(Scenario.Calm);
	}


	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;

		switch (_state)
		{
			case State.Playing:
				UpdateBot(dt);
				UpdateScenario(dt);
				break;

			case State.Dead:
				_stateTimer -= dt;
				if (_stateTimer <= 0f)
				{
					ClearActors(includeProjectiles: false);
					_state = State.Respawning;
					_stateTimer = RespawnDelay;
				}
				break;

			case State.Respawning:
				_stateTimer -= dt;
				if (_stateTimer <= 0f)
					RespawnBot();
				break;
		}
	}


	// ---------------------------------------------------------------- death / respawn

	private void OnBotDied()
	{
		_state = State.Dead;
		_stateTimer = DeathPause;

		// Died is emitted in the middle of a physics step, change the bodies afterwards
		Callable.From(FreezeEverything).CallDeferred();
	}


	private void FreezeEverything()
	{
		_bot.BotMove = Vector2.Zero;
		_bot.BotShootArrow = false;
		_bot.BotShootFireball = false;
		_bot.Visible = false;
		_bot.CollisionLayer = 0;
		_bot.ProcessMode = ProcessModeEnum.Disabled;

		// Enemies without a target stand still
		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (node is Enemy enemy)
				enemy.Target = null;
		}

		// Projectiles keep flying, only the enemies stop
	}


	private void RespawnBot()
	{
		// Shots still in the air when the bot comes back are removed
		ClearActors();

		_fleeing = false;
		_bot.ProcessMode = ProcessModeEnum.Inherit;
		_bot.CollisionLayer = 1u;
		_bot.Visible = true;
		_bot.RespawnAt(PickRespawnPosition());

		_lastLives = _bot.Lives;
		_lastDirection = Vector2.Zero;
		_healTimer = 0f;
		_survived = 0;
		_state = State.Playing;

		StartScenario(Scenario.Calm);
	}


	private Vector2 PickRespawnPosition()
	{
		Rect2 area = _menu.GetViewportRect().Grow(-80f);
		Vector2 position = area.GetCenter();

		for (int attempt = 0; attempt < 20; attempt++)
		{
			position = new Vector2(
				_rng.RandfRange(area.Position.X, area.End.X),
				_rng.RandfRange(area.Position.Y, area.End.Y));

			if (!IsBehindCard(position))
				break;
		}

		return position;
	}


	/// <summary>The visible menu card(s) in screen coordinates, with a margin</summary>
	private Rect2? GetCardArea()
	{
		Rect2? area = null;

		foreach (string path in new[] { "MainPanel/MainCard", "SettingsPanel/SettingsCard" })
		{
			Control card = _menu.GetNodeOrNull<Control>(path);
			if (card == null || !card.IsVisibleInTree())
				continue;

			Rect2 rect = card.GetGlobalRect().Grow(CardMargin);
			area = area.HasValue ? area.Value.Merge(rect) : rect;
		}

		return area;
	}


	private bool IsBehindCard(Vector2 position)
	{
		Rect2? area = GetCardArea();
		return area.HasValue && area.Value.HasPoint(position);
	}


	private void OnBotHealthChanged(int lives, int maxLives)
	{
		if (lives < _lastLives)
			_healTimer = 0f;

		_lastLives = lives;
	}


	private void ClearActors(bool includeProjectiles = true)
	{
		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
			node.QueueFree();

		if (!includeProjectiles)
			return;

		foreach (Node node in GetTree().GetNodesInGroup("projectiles"))
			node.QueueFree();
	}


	// ---------------------------------------------------------------- scenarios

	private void StartScenario(Scenario scenario)
	{
		_scenario = scenario;
		_scenarioTime = 0f;
		_spawnTimer = 0f;

		switch (scenario)
		{
			case Scenario.Calm:
				_scenarioDuration = _rng.RandfRange(3f, 5f);
				break;

			case Scenario.Stroll:
				_scenarioDuration = _rng.RandfRange(16f, 22f);
				break;

			case Scenario.Archers:
				_scenarioDuration = _rng.RandfRange(16f, 22f);
				SpawnMany(PlayerCharacter.Type.Skeleton, 3);
				break;

			case Scenario.Rush:
				_scenarioDuration = _rng.RandfRange(14f, 18f);
				SpawnMany(PlayerCharacter.Type.Baby_Zombie, 4);
				break;

			case Scenario.Siege:
				_scenarioDuration = _rng.RandfRange(18f, 25f);
				break;

			case Scenario.Overrun:
				// Too many for the bot to dodge
				_scenarioDuration = 25f;
				SpawnMany(PlayerCharacter.Type.Baby_Zombie, 8);
				SpawnMany(PlayerCharacter.Type.Skeleton, 3);
				SpawnMany(PlayerCharacter.Type.Blaze, 2);
				break;
		}
	}


	private void UpdateScenario(float dt)
	{
		_scenarioTime += dt;

		if (_scenarioTime >= _scenarioDuration)
		{
			EndScenario();
			return;
		}

		_spawnTimer -= dt;
		if (_spawnTimer > 0f)
			return;

		int alive = CountEnemies();

		switch (_scenario)
		{
			case Scenario.Stroll:
				if (alive < 5)
					SpawnEnemy(_rng.Randf() < 0.7f ? PlayerCharacter.Type.Zombie : PlayerCharacter.Type.Zombie_Pigman);
				_spawnTimer = _rng.RandfRange(1.8f, 3.2f);
				break;

			case Scenario.Archers:
				if (alive < 4)
					SpawnEnemy(_rng.Randf() < 0.7f ? PlayerCharacter.Type.Skeleton : PlayerCharacter.Type.Blaze);
				_spawnTimer = _rng.RandfRange(2f, 3.5f);
				break;

			case Scenario.Rush:
				if (alive < 8)
					SpawnEnemy(PlayerCharacter.Type.Baby_Zombie);
				_spawnTimer = _rng.RandfRange(1.5f, 3f);
				break;

			case Scenario.Siege:
				if (alive < 9)
					SpawnEnemy(SiegeTypes[_rng.RandiRange(0, SiegeTypes.Length - 1)]);
				_spawnTimer = _rng.RandfRange(1f, 2.2f);
				break;

			case Scenario.Overrun:
				if (alive < 24)
					SpawnEnemy(_rng.Randf() < 0.5f ? PlayerCharacter.Type.Baby_Zombie : SiegeTypes[_rng.RandiRange(0, 2)]);
				_spawnTimer = 0.6f;
				break;
		}
	}


	private void EndScenario()
	{
		// The enemies leave when a scenario is over
		ClearActors();

		if (_scenario != Scenario.Calm)
		{
			_survived = _scenario == Scenario.Overrun ? 0 : _survived + 1;
			StartScenario(Scenario.Calm);
			return;
		}

		if (_survived >= ScenariosBeforeOverrun)
		{
			StartScenario(Scenario.Overrun);
			return;
		}

		Scenario next;
		do
		{
			next = RegularScenarios[_rng.RandiRange(0, RegularScenarios.Length - 1)];
		}
		while (next == _lastRegular);

		_lastRegular = next;
		StartScenario(next);
	}


	private int CountEnemies()
	{
		int count = 0;

		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (!node.IsQueuedForDeletion())
				count++;
		}

		return count;
	}


	private void SpawnMany(PlayerCharacter.Type type, int count)
	{
		for (int i = 0; i < count; i++)
			SpawnEnemy(type);
	}


	private void SpawnEnemy(PlayerCharacter.Type type)
	{
		Enemy enemy = _enemyScene.Instantiate<Enemy>();
		enemy.CharType = type;
		enemy.Target = _bot;
		enemy.ForbiddenArea = GetCardArea();
		enemy.StayInside = _menu.GetViewportRect().Grow(-StayInsideMargin);

		_menu.AddChild(enemy);
		enemy.GlobalPosition = PickEdgeSpawn();
	}


	private Vector2 PickEdgeSpawn()
	{
		Rect2 area = _menu.GetViewportRect().Grow(-SpawnInset);
		Vector2 candidate = area.GetCenter();

		for (int attempt = 0; attempt < 12; attempt++)
		{
			float along = _rng.Randf();

			candidate = _rng.RandiRange(0, 3) switch
			{
				0 => new Vector2(area.Position.X + area.Size.X * along, area.Position.Y),
				1 => new Vector2(area.Position.X + area.Size.X * along, area.End.Y),
				2 => new Vector2(area.Position.X, area.Position.Y + area.Size.Y * along),
				_ => new Vector2(area.End.X, area.Position.Y + area.Size.Y * along)
			};

			if (candidate.DistanceTo(_bot.GlobalPosition) >= MinSpawnDistance && !IsBehindCard(candidate))
				break;
		}

		return candidate;
	}


	// ---------------------------------------------------------------- bot

	private void UpdateBot(float dt)
	{
		_threats.Clear();
		float nearest = float.MaxValue;
		float pressure = 0f;
		Vector2 botPosition = _bot.GlobalPosition;

		_cardArea = GetCardArea();

		foreach (Node node in GetTree().GetNodesInGroup("enemies"))
		{
			if (node is not Enemy enemy || enemy.Lives <= 0 || enemy.IsQueuedForDeletion())
				continue;

			enemy.ForbiddenArea = _cardArea;
			enemy.StayInside = _menu.GetViewportRect().Grow(-StayInsideMargin);

			float distance = botPosition.DistanceTo(enemy.GlobalPosition);
			nearest = Mathf.Min(nearest, distance);

			if (distance < FleeRadius)
				pressure += 1f - distance / FleeRadius;

			if (distance < 500f)
				_threats.Add(new Threat(enemy.GlobalPosition, enemy.Velocity, RadiusOf(enemy), 4f, 50f));
		}

		foreach (Node node in GetTree().GetNodesInGroup("projectiles"))
		{
			if (node is not Projectile shot || shot.FromPlayer || shot.IsQueuedForDeletion())
				continue;

			float shotDistance = botPosition.DistanceTo(shot.GlobalPosition);

			// Shots weigh half as much as enemies
			if (shotDistance < FleeRadius)
				pressure += 0.5f * (1f - shotDistance / FleeRadius);

			if (shotDistance < 500f)
				_threats.Add(new Threat(shot.GlobalPosition, shot.TravelVelocity, RadiusOf(shot), 2.5f, 80f));
		}

		UpdateFleeing(pressure);

		_bot.BotMove = Steer(dt);

		// Aim assist picks the target, the bot only decides when to shoot
		_bot.BotShootArrow = nearest < 450f;
		_bot.BotShootFireball = nearest < 320f;

		_healTimer += dt;
		if (_healTimer >= HealInterval)
		{
			_healTimer = 0f;
			_bot.Heal(1);
		}
	}


	/// <summary>Starts or stops fleeing, with a gap between the two thresholds so it doesn't flicker</summary>
	private void UpdateFleeing(float pressure)
	{
		bool canFlee = FleeInOverrun || _scenario != Scenario.Overrun;

		if (!canFlee)
		{
			_fleeing = false;
		}
		else if (!_fleeing && pressure >= FleeStartPressure)
		{
			_fleeing = true;
			_fleeTimer = 0f;   // pick the spot right away
		}
		else if (_fleeing && pressure <= FleeStopPressure)
		{
			_fleeing = false;
			_wanderTimer = 0f;   // back to roaming
		}
	}


	/// <summary>
	/// The most open spot on screen: compares a grid of spots, preferring few threats nearby,
	/// a way there that doesn't go through them, a short trip and some distance from the edges.
	/// </summary>
	private Vector2 FindOpenArea()
	{
		Rect2 view = _menu.GetViewportRect();
		Rect2 area = view.Grow(-FleeEdgeMargin);
		Vector2 from = _bot.GlobalPosition;

		Vector2 best = from;
		float bestScore = float.MaxValue;

		for (float y = area.Position.Y; y <= area.End.Y; y += FleeGridStep)
		{
			for (float x = area.Position.X; x <= area.End.X; x += FleeGridStep)
			{
				Vector2 spot = new(x, y);

				if (_cardArea.HasValue && _cardArea.Value.HasPoint(spot))
					continue;

				float score = 0f;

				foreach (Threat threat in _threats)
				{
					float distance = spot.DistanceTo(threat.Position);
					score += 1f / (1f + distance * distance / 10000f);

					// Running through a threat to get there is worse than going around it
					Vector2 closest = Geometry2D.GetClosestPointToSegment(threat.Position, from, spot);
					if (closest.DistanceTo(threat.Position) < threat.Radius + BotRadius + 30f)
						score += 0.6f;
				}

				float edge = Mathf.Min(
					Mathf.Min(spot.X - view.Position.X, view.End.X - spot.X),
					Mathf.Min(spot.Y - view.Position.Y, view.End.Y - spot.Y));

				score += Mathf.Max(0f, 1f - edge / 150f);   // corners and edges feel trapped
				score += from.DistanceTo(spot) * 0.004f;    // closer is better, all else equal

				if (score < bestScore)
				{
					bestScore = score;
					best = spot;
				}
			}
		}

		return best;
	}


	/// <summary>
	/// Tries a direction every 15 degrees (and standing still), simulates the next 0.6 s of each
	/// against where the enemies and projectiles will be, and takes the cheapest one.
	/// </summary>
	private Vector2 Steer(float dt)
	{
		Rect2 view = _menu.GetViewportRect();
		Rect2 bounds = view.Grow(-WallMargin);
		Vector2 position = _bot.GlobalPosition;
		float speed = _bot.BaseSpeed;

		if (_fleeing)
		{
			// Same target slot as the wandering, but picked for being the most open spot
			_fleeTimer -= dt;
			if (_fleeTimer <= 0f || position.DistanceTo(_wanderTarget) < 20f)
			{
				_wanderTarget = FindOpenArea();
				_fleeTimer = FleeRethinkTime;
			}
		}
		else
		{
			_wanderTimer -= dt;
			if (_wanderTimer <= 0f || position.DistanceTo(_wanderTarget) < 20f)
			{
				Rect2 wanderArea = view.Grow(-80f);
				for (int attempt = 0; attempt < 12; attempt++)
				{
					_wanderTarget = new Vector2(
						_rng.RandfRange(wanderArea.Position.X, wanderArea.End.X),
						_rng.RandfRange(wanderArea.Position.Y, wanderArea.End.Y));

					if (!_cardArea.HasValue || !_cardArea.Value.HasPoint(_wanderTarget))
						break;
				}

				_wanderTimer = _rng.RandfRange(2f, 4f);
			}
		}

		float bestCost = float.MaxValue;
		Vector2 best = Vector2.Zero;

		// i = -1 is "stand still"
		for (int i = -1; i < Directions; i++)
		{
			Vector2 direction = i < 0 ? Vector2.Zero : Vector2.FromAngle(Mathf.Tau * i / Directions);
			float cost = 0f;

			for (int step = 1; step <= Steps; step++)
			{
				float time = step * StepTime;
				float urgency = 1.4f - time;   // what hits sooner is worse
				Vector2 future = position + direction * speed * time;

				foreach (Threat threat in _threats)
				{
					float hit = threat.Radius + BotRadius + 3f;
					float distance = future.DistanceTo(threat.Position + threat.Velocity * time);

					if (distance < hit)
						cost += threat.HitCost * urgency;
					else if (distance < hit * threat.Reach)
						cost += (hit * threat.Reach - distance) / (hit * (threat.Reach - 1f)) * 6f * urgency;
				}

				float outsideX = Mathf.Max(Mathf.Max(bounds.Position.X - future.X, future.X - bounds.End.X), 0f);
				float outsideY = Mathf.Max(Mathf.Max(bounds.Position.Y - future.Y, future.Y - bounds.End.Y), 0f);

				if (outsideX + outsideY > 0f)
					cost += 20f + (outsideX + outsideY) * 0.5f;

				// Never go behind the menu card
				if (_cardArea.HasValue && _cardArea.Value.HasPoint(future))
					cost += 40f;
			}

			Vector2 end = position + direction * speed * Steps * StepTime;

			cost += end.DistanceTo(_wanderTarget) * (_fleeing ? FleeTargetWeight : 0.015f);   // roam (or flee) instead of standing in the middle
			cost += (direction - _lastDirection).Length() * 0.3f;   // no jittering

			if (cost < bestCost)
			{
				bestCost = cost;
				best = direction;
			}
		}

		_lastDirection = best;
		return best;
	}


	private static float RadiusOf(Node2D body)
	{
		CollisionShape2D shape = body.GetNodeOrNull<CollisionShape2D>("CollisionShape2D");

		return shape?.Shape switch
		{
			RectangleShape2D rectangle => rectangle.Size.X / 2f,
			CircleShape2D circle => circle.Radius,
			_ => 8f
		};
	}
}
