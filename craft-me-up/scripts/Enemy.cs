using Godot;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// An enemy that chases the player (and shoots if its type allows it).
/// Drop enemy.tscn in a scene and set CharType, or instantiate it from code.
/// </summary>
public partial class Enemy : CharacterBody2D
{
	private const float TileSize = 16f;
	private const float CollisionSizeRatio = 0.75f;

	// Draw order (CanvasItem.ZIndex). The AboveGround layer (leaves) must sit
	// between the two: z_index = 2 on the AboveGround node in main.tscn.
	private const int GroundZIndex = 1;   // under the leaves
	private const int FlyingZIndex = 3;   // over the leaves

	[Signal]
	public delegate void DiedEventHandler(int score, int coins);

	[ExportGroup("Character")]
	[Export]
	public PlayerCharacter.Type CharType = PlayerCharacter.Type.Zombie;

	/// <summary>The enemy's target (found through the "player" group if left empty)</summary>
	[Export]
	public PlayerCharacter Target;

	[ExportGroup("Debug")]
	/// <summary>Draws this enemy's route to the target, and the PathField's grid (walls, breakable obstacles)</summary>
	[Export]
	public bool DebugPath = false;

	private Vector2[] _debugRoute = System.Array.Empty<Vector2>();
	private bool _debugDirect;

	[ExportGroup("Hurt")]
	/// <summary>How long the red flash after a hit lasts (seconds)</summary>
	[Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")]
	public float HurtDuration = 0.5f;

	[Export]
	public Color HurtTint = new(1f, 0.3f, 0.3f);

	/// <summary>Turns the invincibility frames after a hit on or off (off for enemies)</summary>
	[Export]
	public bool InvincibilityEnabled = false;

	/// <summary>How long hits are ignored after a hit (seconds), independent of the red flash</summary>
	[Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")]
	public float InvincibilityDuration = 0.5f;

	/// <summary>
	/// Set by the menu show: the enemy walks around ForbiddenArea (the menu card) and
	/// stays inside StayInside (the visible screen)
	/// </summary>
	public Rect2? ForbiddenArea;
	public Rect2? StayInside;

	public int Lives { get; private set; }
	public int MaxLives { get; private set; }

	/// <summary>One possible coin drop the amount of coins you get if the player gets lucky</summary>
	public readonly record struct CoinDrop(int Amount, int Chance);

	/// <summary>The possible coin drops</summary>
	public IReadOnlyList<CoinDrop> CoinDropChances { get; private set; } = [];

	/// <summary>The score given when the enemy dies</summary>
	public int ScoreValue { get; private set; }

	/// <summary>Distance (px) the enemy tries to keep from the target, null = rush it</summary>
	public float? MaxDistance { get; private set; }

	// Speed relative to the player's BaseSpeed
	private float _speedMultiplier = 1f;
	private bool _shoots;
	private Projectile.Type _projectileType;
	private int _damage = 1;

	// Seconds between two attacks
	private float _attackCooldown = 1f;
	private float _attackTimer;

	private Sprite2D _sprite;
	private Color _baseTint = Colors.White;
	private Timer _hurtTimer;
	private Timer _invincibilityTimer;
	private CollisionShape2D _collisionShape;

	// Ground enemies path around obstacles through the shared PathField
	private PathField _pathField;
	private bool _usesPathfinding;
	private float _breakTimer;

	// Texture name, size in tiles (1 = the player's size, whatever the texture's
	// resolution) and tint
	private static readonly Dictionary<PlayerCharacter.Type, (string Texture, float Size, Color Tint)> Visuals = new()
	{
		{ PlayerCharacter.Type.Zombie,         ("Zombie",        1f,   Colors.White) },
		{ PlayerCharacter.Type.Skeleton,       ("Skeleton",      1f,   Colors.White) },
		{ PlayerCharacter.Type.Baby_Zombie,    ("Zombie",        0.75f, Colors.White) },
		{ PlayerCharacter.Type.Blaze,          ("Blaze",         1f,   Colors.White) },
		{ PlayerCharacter.Type.Zombie_Pigman,  ("Zombie_Pigman", 1f,   Colors.White) },
		{ PlayerCharacter.Type.SpiderJockey,   ("SpiderJockey",  2f,   Colors.White) },
		{ PlayerCharacter.Type.WitherSkeleton, ("Skeleton",      1.5f, new Color(0.25f, 0.25f, 0.25f)) },
		{ PlayerCharacter.Type.Wither,         ("Wither",        6f,   Colors.White) },
		{ PlayerCharacter.Type.Dragon,         ("Dragon",        8f,   Colors.White) },
	};

	private static readonly List<(PlayerCharacter.Type Type, string Name, string BarColor)> BossTypes = new()
	{
		(PlayerCharacter.Type.SpiderJockey, "Spider Jockey", "green"),
		(PlayerCharacter.Type.WitherSkeleton, "Wither Skeleton", "white"),
		(PlayerCharacter.Type.Wither, "Wither", "red"),
		(PlayerCharacter.Type.Dragon, "Ender Dragon", "purple")
	};

	public bool IsBoss => BossTypes.Exists(boss => boss.Type == CharType);

	/// <summary>The color name of the boss bar ("green", "white", "red", "purple"), null if not a boss</summary>
	public string BossBarColor => IsBoss ? BossTypes.Find(boss => boss.Type == CharType).BarColor : null;

	/// <summary>What this enemy shoots, null if it only attacks in melee</summary>
	public Projectile.Type? ShotType => _shoots ? _projectileType : null;

	public override void _Ready()
	{
		// Lets the player find the closest enemy for the auto aim
		AddToGroup("enemies");

		_sprite = GetNode<Sprite2D>("Sprite2D");
		_collisionShape = GetNode<CollisionShape2D>("CollisionShape2D");

		Target ??= GetTree().GetFirstNodeInGroup("player") as PlayerCharacter;

		ApplyType();
		_baseTint = _sprite.Modulate;

		// Only enemies that actually collide with obstacles need to path around them
		_usesPathfinding = (CollisionMask & 8u) != 0;

		_hurtTimer = new Timer { OneShot = true };
		_hurtTimer.Timeout += () => _sprite.Modulate = _baseTint;
		AddChild(_hurtTimer);

		_invincibilityTimer = new Timer { OneShot = true };
		AddChild(_invincibilityTimer);

		if (IsBoss)
		{
			var boss = BossTypes.Find(b => b.Type == CharType);

			BossBarManager manager =
				GetTree().GetFirstNodeInGroup("boss_bar_manager") as BossBarManager;

			manager?.RegisterBoss(this, boss.Name, MaxLives, boss.BarColor);
		}
	}


	/// <summary>Sets the stats, look and collisions depending on CharType</summary>
	private void ApplyType()
	{
		bool canCollide = true;

		// Flying enemies are drawn over the AboveGround layer, the others go under it
		bool flying = false;

		switch (CharType)
		{
			case PlayerCharacter.Type.Zombie:
				Setup(lives: 10, speed: 0.4f, score: 1, cooldown: 1.0f, coins: [new(1, 40)]);
				break;
			case PlayerCharacter.Type.Skeleton:
				Setup(lives: 5, speed: 0.5f, score: 3, cooldown: 1.4f, projectile: Projectile.Type.Arrow_Small, maxDistanceInTiles: 6, coins: [new(1, 40), new(2, 15)]);
				break;
			case PlayerCharacter.Type.Baby_Zombie:
				Setup(lives: 3, speed: 1.5f, score: 4, cooldown: 0.6f, coins: [new(1, 30), new(2, 10)]);
				break;
			case PlayerCharacter.Type.Blaze:
				Setup(lives: 10, speed: 0.25f, score: 6, cooldown: 2.8f, projectile: Projectile.Type.Fireball_Small, maxDistanceInTiles: 9, coins: [new(2, 40), new(4, 15)]);
				break;
			case PlayerCharacter.Type.Zombie_Pigman:
				Setup(lives: 20, speed: 0.2f, score: 5, cooldown: 1.6f, coins: [new(1, 45), new(3, 20)]);
				break;
			case PlayerCharacter.Type.SpiderJockey:
				Setup(lives: 25, speed: 0.75f, score: 20, cooldown: 1.4f, projectile: Projectile.Type.Arrow_Jockey, coins: [new(10, 70), new(15, 30)]);
				canCollide = false;
				flying = true;
				break;
			case PlayerCharacter.Type.WitherSkeleton:
				Setup(lives: 35, speed: 0.5f, score: 50, cooldown: 1.0f, damage: 3, coins: [new(15, 70), new(25, 30)]);
				break;
			case PlayerCharacter.Type.Wither:
				Setup(lives: 50, speed: 0.2f, score: 100, cooldown: 0.9f, projectile: Projectile.Type.WitherSkull, coins: [new(40, 70), new(60, 30)]);
				canCollide = false;
				flying = true;
				break;
			case PlayerCharacter.Type.Dragon:
				Setup(lives: 100, speed: 0.5f, score: 250, cooldown: 2.3f, projectile: Projectile.Type.DragonFireball, coins: [new(100, 70), new(150, 30)]);
				canCollide = false;
				flying = true;
				break;
			default:
				GD.PushWarning($"Enemy: {CharType} is not an enemy type");
				break;
		}

		// Layer 2 = enemies (the player doesn't collide with them), mask 1 = world + player
		CollisionLayer = 2;
		CollisionMask = canCollide ? 1u | 8u | PlayerCharacter.LiquidCollisionLayer : 0u;

		ZIndex = flying ? FlyingZIndex : GroundZIndex;

		ApplyVisuals();
	}


	private void Setup(int lives, float speed, int score, float cooldown,
		Projectile.Type? projectile = null, float? maxDistanceInTiles = null, int damage = 1,
		CoinDrop[] coins = null)
	{
		Lives = lives;
		MaxLives = lives;
		_speedMultiplier = speed;
		ScoreValue = score;
		_attackCooldown = cooldown;
		_shoots = projectile.HasValue;
		_projectileType = projectile ?? default;
		_damage = damage;
		CoinDropChances = coins ?? [];
		MaxDistance = maxDistanceInTiles * TileSize;
	}


	private void ApplyVisuals()
	{
		if (!Visuals.TryGetValue(CharType, out var visual))
			return;

		var texture = GD.Load<Texture2D>($"res://sprites/Character_{visual.Texture}.png");
		float pixelSize = visual.Size * TileSize;

		_sprite.Texture = texture;

		// Fit the texture's longest side to the wanted size, so a 40px sprite and
		// an 8px sprite end up the same size when they have the same Size
		_sprite.Scale = Vector2.One * pixelSize / Mathf.Max(texture.GetWidth(), texture.GetHeight());
		_sprite.Modulate = visual.Tint;

		// New shape per enemy, so resizing one doesn't resize the others
		_collisionShape.Shape = new RectangleShape2D
		{
			Size = Vector2.One * pixelSize * CollisionSizeRatio
		};
	}


	public override void _PhysicsProcess(double delta)
	{
		if (Lives <= 0 || Target == null)
		{
			Velocity = Vector2.Zero;
			return;
		}

		_attackTimer += (float)delta;

		Vector2 toTarget = Target.GlobalPosition - GlobalPosition;
		float distance = toTarget.Length();

		// 1 = go towards the target, -1 = back off, scaled smoothly around MaxDistance
		float direction = 1f;

		if (MaxDistance.HasValue)
			direction = Mathf.Clamp((distance - MaxDistance.Value) / MaxDistance.Value, -1f, 1f);

		// Backing off goes straight away from the target; approaching follows the path
		Vector2 heading = toTarget / Mathf.Max(distance, 0.001f);

		if (direction > 0f)
			heading = GetApproachDirection(heading);

		Velocity = distance > 0f
			? heading * Target.BaseSpeed * _speedMultiplier * direction
			: Vector2.Zero;

		ConstrainVelocity();

		MoveAndSlide();

		if (_shoots)
		{
			TryShoot();
			TryBreakObstacle((float)delta);
		}
		else
			TryMeleeAttack();
	}


	/// <summary>
	/// The way to walk towards the target: around obstacles when the path says so,
	/// straight at it otherwise (clear line, no PathField, or too far from the target).
	/// </summary>
	private Vector2 GetApproachDirection(Vector2 straight)
	{
		if (!_usesPathfinding || ForbiddenArea.HasValue)
			return straight;

		if (!IsInstanceValid(_pathField))
			_pathField = PathField.For(Target);

		if (_pathField != null && DebugPath)
			_pathField.ShowField = true;

		if (_pathField != null && _pathField.TryGetDirection(GlobalPosition, out Vector2 pathDirection))
		{
			UpdateDebugRoute();
			return pathDirection;
		}

		UpdateDebugRoute(direct: true);
		return straight;
	}


	/// <summary>Stores the route to draw: the cell path, or a straight line when pathfinding isn't used</summary>
	private void UpdateDebugRoute(bool direct = false)
	{
		if (!DebugPath)
			return;

		_debugDirect = direct;
		_debugRoute = direct || _pathField == null
			? new[] { GlobalPosition, Target.GlobalPosition }
			: _pathField.GetRoute(GlobalPosition).ToArray();

		QueueRedraw();
	}


	public override void _Draw()
	{
		if (!DebugPath || _debugRoute.Length < 2)
			return;

		// Cyan: following the path. Yellow: straight at the target (clear line, or no path)
		Color color = _debugDirect ? new Color(1f, 1f, 0f) : new Color(0f, 1f, 1f);

		for (int i = 0; i < _debugRoute.Length - 1; i++)
			DrawLine(ToLocal(_debugRoute[i]), ToLocal(_debugRoute[i + 1]), color, 1f);
	}


	/// <summary>
	/// Shooters don't touch things, so one the path leads through (or that boxes them in)
	/// would block them forever: hit it on their attack cooldown.
	/// </summary>
	private void TryBreakObstacle(float delta)
	{
		_breakTimer += delta;

		if (_breakTimer < _attackCooldown)
			return;

		for (int i = 0; i < GetSlideCollisionCount(); i++)
		{
			KinematicCollision2D collision = GetSlideCollision(i);

			if (collision.GetCollider() is ObstacleLayer layer)
			{
				layer.DamageAtWorld(collision.GetPosition() - collision.GetNormal(), _damage);
				_breakTimer = 0f;
				return;
			}
		}
	}


	/// <summary>Keeps the enemy on screen and out of ForbiddenArea (both optional)</summary>
	private void ConstrainVelocity()
	{
		Vector2 position = GlobalPosition;
		Vector2 velocity = Velocity;
		float speed = velocity.Length();

		if (StayInside is Rect2 inside)
		{
			if ((position.X <= inside.Position.X && velocity.X < 0f) ||
				(position.X >= inside.End.X && velocity.X > 0f))
				velocity.X = 0f;

			if ((position.Y <= inside.Position.Y && velocity.Y < 0f) ||
				(position.Y >= inside.End.Y && velocity.Y > 0f))
				velocity.Y = 0f;
		}

		if (ForbiddenArea is Rect2 area && (area.HasPoint(position) || area.HasPoint(position + velocity * 0.3f)))
		{
			Vector2 fromCenter = position - area.GetCenter();
			Vector2 half = area.Size / 2f;
			bool leaveSideways = half.X - Mathf.Abs(fromCenter.X) < half.Y - Mathf.Abs(fromCenter.Y);

			// Normal of the closest side, and the direction along that side
			Vector2 normal = leaveSideways
				? new Vector2(fromCenter.X >= 0f ? 1f : -1f, 0f)
				: new Vector2(0f, fromCenter.Y >= 0f ? 1f : -1f);
			Vector2 along = leaveSideways ? Vector2.Down : Vector2.Right;

			if (area.HasPoint(position))
			{
				// Already behind the menu: get out
				velocity = normal * Mathf.Max(speed, 60f);
			}
			else
			{
				// Slide along the side instead of going through it
				float into = velocity.Dot(normal);
				if (into < 0f)
					velocity -= normal * into;

				// Nothing left to slide with: go around, on the side of the target
				if (velocity.Length() < speed * 0.3f)
				{
					float toTarget = (Target.GlobalPosition - position).Dot(along);
					float side = Mathf.Abs(toTarget) > 1f ? Mathf.Sign(toTarget) : (fromCenter.Dot(along) >= 0f ? 1f : -1f);
					velocity = along * side * Mathf.Max(speed, 60f);
				}
			}
		}

		Velocity = velocity;
	}


	private void TryShoot()
	{
		if (_attackTimer < _attackCooldown || Target.Lives <= 0)
			return;

		Projectile.Fire(_projectileType, this, Target.GlobalPosition - GlobalPosition);

		_attackTimer = 0f;
	}


	/// <summary>Damages the player (or the obstacle) the enemy is touching</summary>
	private void TryMeleeAttack()
	{
		if (_attackTimer < _attackCooldown)
			return;

		KinematicCollision2D obstacleHit = null;

		for (int i = 0; i < GetSlideCollisionCount(); i++)
		{
			KinematicCollision2D collision = GetSlideCollision(i);

			if (collision.GetCollider() is PlayerCharacter player)
			{
				// The player has priority over obstacles
				player.TakeDamage(_damage);
				_attackTimer = 0f;
				return;
			}

			if (collision.GetCollider() is ObstacleLayer)
				obstacleHit ??= collision;
		}

		if (obstacleHit != null)
		{
			var layer = (ObstacleLayer)obstacleHit.GetCollider();

			// Push the point slightly into the tile so it lands in the right cell
			layer.DamageAtWorld(obstacleHit.GetPosition() - obstacleHit.GetNormal(), _damage);
			_attackTimer = 0f;
		}
	}


	/// <summary>Picks one of the CoinDropChances (or nothing) for this kill</summary>
	private int RollCoins()
	{
		int roll = GD.RandRange(1, 100);
		int threshold = 0;

		foreach (CoinDrop drop in CoinDropChances)
		{
			threshold += drop.Chance;

			if (roll <= threshold)
				return drop.Amount;
		}

		return 0;
	}


	public void TakeDamage(int amount)
	{
		if (Lives <= 0)
			return;

		if (InvincibilityEnabled && !_invincibilityTimer.IsStopped())
			return;

		Lives -= amount;

		if (Lives > 0)
		{
			_hurtTimer.Start(HurtDuration);

			if (InvincibilityEnabled)
				_invincibilityTimer.Start(InvincibilityDuration);

			_sprite.Modulate = _baseTint * HurtTint;
		}

		if (IsBoss)
		{
			BossBarManager manager =
				GetTree().GetFirstNodeInGroup("boss_bar_manager") as BossBarManager;

			manager?.UpdateBossHealth(this, Lives);
		}

		if (Lives <= 0)
		{
			if (IsBoss)
			{
				BossBarManager manager =
					GetTree().GetFirstNodeInGroup("boss_bar_manager") as BossBarManager;

				manager?.RemoveBoss(this);
			}

			EmitSignal(SignalName.Died, ScoreValue, RollCoins());
			QueueFree();
		}
	}
}