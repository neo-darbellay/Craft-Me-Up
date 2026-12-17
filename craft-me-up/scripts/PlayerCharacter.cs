using Godot;

public partial class PlayerCharacter : CharacterBody2D
{
	/// <summary>Collision layer of the liquids (see GenerateTileSet.gd): blocks characters, not shots</summary>
	public const uint LiquidCollisionLayer = 16u;

	[Signal]
	public delegate void DiedEventHandler();

	[Signal]
	public delegate void HealthChangedEventHandler(int lives, int maxLives);

	[Signal]
	public delegate void CoinsChangedEventHandler(int coins);

	[Signal]
	public delegate void ScoreChangedEventHandler(int score);

	[ExportGroup("Movement")]
	[Export(PropertyHint.Range, "0,1000")]
	public float BaseSpeed = 200f;

	[ExportGroup("Character")]
	[Export]
	public int Lives = 10;

	[Export]
	public Type CharType = Type.Player;

	/// <summary>
	/// Replaces the player's texture (leave empty for the default one). Any size works: it is
	/// scaled so its longest side is one tile (16 px), like the enemies' textures.
	/// </summary>
	[Export]
	public Texture2D CustomTexture;

	public int MaxLives { get; private set; }

	/// <summary>The coins collected during this run (back to 0 on respawn)</summary>
	public int Coins { get; private set; }

	/// <summary>
	/// The score of the current run. It is kept between scenes (map, shop, next map) and goes
	/// back to 0 on respawn or when a new run starts (see ResetRun).
	/// </summary>
	public int Score { get; private set; }

	// What the player's score was when the last scene closed (the bot never uses it)
	private static int _carriedScore;

	/// <summary>Forgets the carried score, call it when a brand new run starts</summary>
	public static void ResetRun()
	{
		_carriedScore = 0;
		RunState.Reset();
	}

	/// <summary>Remembers what the next scene needs (the lives; the score and the coins are kept as they change)</summary>
	public void SaveForNextScene()
	{
		if (IsBot)
			return;

		RunState.Lives = Lives;
		RunState.Coins = Coins;
	}

	public void AddScore(int amount)
	{
		if (amount <= 0)
			return;

		Score += amount;

		if (!IsBot)
			_carriedScore = Score;

		EmitSignal(SignalName.ScoreChanged, Score);
	}

	public void AddCoins(int amount)
	{
		if (amount <= 0)
			return;

		Coins += amount;

		if (!IsBot)
			RunState.Coins = Coins;

		EmitSignal(SignalName.CoinsChanged, Coins);
	}

	/// <summary>Takes the coins if there are enough, for shops and upgrades later on</summary>
	/// <returns>false (and nothing is taken) if the player can't afford it</returns>
	public bool TrySpend(int cost)
	{
		if (cost < 0 || Coins < cost)
			return false;

		Coins -= cost;

		if (!IsBot)
			RunState.Coins = Coins;

		EmitSignal(SignalName.CoinsChanged, Coins);
		return true;
	}

	[ExportGroup("Bot")]
	/// <summary>
	/// True for a character driven by code (the menu's demo bot): it ignores the keyboard and
	/// the mouse, uses the bot inputs and always aims at the closest enemy.
	/// </summary>
	[Export]
	public bool IsBot;

	/// <summary>Whether this bot is allowed to move using BotMove.</summary>
	[Export]
	public bool BotCanMove = true;

	public Vector2 BotMove;
	public bool BotShootArrow;
	public bool BotShootFireball;

	[ExportGroup("Projectiles")]
	/// <summary>Minimum time between arrow shots, in seconds.</summary>
	[Export(PropertyHint.Range, "0,30,0.05,suffix:s")]
	public float ArrowCooldown = 1.5f / 256f * 60f;
	/// <summary>Whether this character can shoot arrows.</summary>
	[Export]
	public bool ArrowEnabled = true;

	/// <summary>Minimum time between fireball shots, in seconds.</summary>
	[Export(PropertyHint.Range, "0,30,0.05,suffix:s")]
	public float FireballCooldown = 4.5f / 256f * 60f;
	/// <summary>Whether this character can shoot fireballs.</summary>
	[Export]
	public bool FireballEnabled = true;

	[ExportGroup("Hurt")]
	/// <summary>How long the red flash after a hit lasts (seconds)</summary>
	[Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")]
	public float HurtDuration = 0.5f;

	[Export]
	public Color HurtTint = new(1f, 0.3f, 0.3f);

	/// <summary>Turns the invincibility frames after a hit on or off (on for the player)</summary>
	[Export]
	public bool InvincibilityEnabled = true;

	/// <summary>How long hits are ignored after a hit (seconds), independent of the red flash</summary>
	[Export(PropertyHint.Range, "0.05,5,0.05,suffix:s")]
	public float InvincibilityDuration = 0.5f;

	[ExportGroup("Footsteps")]
	[Export]
	public PackedScene FootstepScene;

	[Export(PropertyHint.Range, "1,100")]
	public float StepDistance = 12.0f;

	[Export(PropertyHint.Range, "0,20")]
	public float FootOffset = 4.0f;

	[Export(PropertyHint.Range, "0,20")]
	public float StepBehind = 6.0f;

	[ExportGroup("Footstep Appearance")]
	[Export]
	public Texture2D FootstepTexture;

	[Export(PropertyHint.Range, "0.01,10")]
	public float FootstepLifetime = 2.0f;

	[Export(PropertyHint.Range, "0.01,5")]
	public float FootstepScale = 1.0f;

	[Export]
	public Color FootstepColor = Colors.White;

	[Export]
	public bool FootstepFadeOut = true;

	[ExportGroup("Aim Indicator")]
	/// <summary>Show or hide the aiming arc and arrow.</summary>
	[Export]
	public bool AimIndicatorEnabled = true;

	[Export(PropertyHint.Range, "0.1,10,0.1")]
	public float AimRadiusMultiplier = 2.0f;

	[Export(PropertyHint.Range, "0.1,5,0.1")]
	public float AimArcWidthMultiplier = 2.0f;

	[Export(PropertyHint.Range, "2,100,1")]
	public int AimSegments = 24;

	[Export(PropertyHint.Range, "0.1,10,0.1")]
	public float AimLineWidth = 2.0f;

	[Export]
	public Color AimColor = Colors.White;


	[ExportGroup("Aim Indicator Arrow")]

	[Export(PropertyHint.Range, "1,30,0.5")]
	public float AimArrowSideLength = 6.0f;

	[Export]
	public Color AimArrowColor = Colors.White;

	private Sprite2D _sprite;
	private Color _baseModulate = Colors.White;
	private Timer _hurtTimer;
	private Timer _invincibilityTimer;

	private float _distanceSinceStep = 0.0f;
	private bool _leftFoot = true;

	private float _arrowCooldownTimer = 0.0f;
	private float _fireballCooldownTimer = 0.0f;

	public enum ProjectileKind
	{
		Arrow,
		Fireball
	}


	public enum Type
	{
		Player,
		Zombie,
		Skeleton,
		Baby_Zombie,
		Blaze,
		Zombie_Pigman,
		SpiderJockey,
		WitherSkeleton,
		Dragon,
		Wither
	}


	private Line2D _aimIndicator;

	private Polygon2D _aimArrow;

	public override void _Ready()
	{
		Lives = Mathf.Max(0, Lives);
		MaxLives = Lives;

		// Layer 1 = player
		// Mask 1 = world, mask 4 = obstacles, mask 5 = liquids
		CollisionLayer = 1u;
		CollisionMask = 1u | 8u | LiquidCollisionLayer;

		// Lets enemies find their target
		AddToGroup("player");

		// Coming from another scene: the score follows the player
		if (!IsBot)
		{
			Score = _carriedScore;
			Coins = RunState.Coins;

			// Never come back dead or with more lives than the maximum
			if (RunState.Lives > 0)
				Lives = Mathf.Clamp(RunState.Lives, 1, MaxLives);
		}

		_sprite = GetNodeOrNull<Sprite2D>("Sprite2D");
		if (_sprite != null)
		{
			if (CustomTexture != null)
			{
				_sprite.Texture = CustomTexture;
				_sprite.Scale = Vector2.One * 16f / Mathf.Max(CustomTexture.GetWidth(), CustomTexture.GetHeight());
			}

			_baseModulate = _sprite.Modulate;
		}

		_hurtTimer = CreateTimer(ClearHurt);
		_invincibilityTimer = CreateTimer(null);

		_aimIndicator = GetNodeOrNull<Line2D>("AimIndicator");
		_aimArrow = GetNodeOrNull<Polygon2D>("AimArrow");

		// Configure the indicator appearance
		if (_aimIndicator != null)
		{
			_aimIndicator.Width = AimLineWidth;
			_aimIndicator.DefaultColor = AimColor;
		}

		if (_aimArrow != null)
		{
			_aimArrow.Color = AimArrowColor;

			float height = Mathf.Sqrt(3f) / 2f * AimArrowSideLength;

			// Create an equilateral triangle
			_aimArrow.Polygon = new Vector2[]
			{
			new Vector2(height * 2f / 3f, 0),
			new Vector2(-height / 3f, -AimArrowSideLength / 2f),
			new Vector2(-height / 3f, AimArrowSideLength / 2f)
			};
		}

		ResetInputs();
	}


	/// <summary>
	/// Forgets any movement / shooting input that is still held (called on start and respawn),
	/// so the character stands still until the keys are pressed again
	/// </summary>
	public void ResetInputs()
	{
		Velocity = Vector2.Zero;
		_distanceSinceStep = 0f;
		BotMove = Vector2.Zero;
		BotShootArrow = false;
		BotShootFireball = false;

		// Bots don't read the keyboard, and the menu's bot must not release the player's keys
		if (IsBot)
			return;

		foreach (string action in new[] { "ui_left", "ui_right", "ui_up", "ui_down", "shoot_arrow", "shoot_fireball" })
			Input.ActionRelease(action);

		Input.FlushBufferedEvents();
	}


	// Shows where the next shot will go
	public override void _Process(double delta)
	{
		if (_aimIndicator == null || _aimArrow == null)
			return;

		bool visible = AimIndicatorEnabled && Lives > 0;

		_aimIndicator.Visible = visible;
		_aimArrow.Visible = visible;

		if (!visible)
			return;

		CollisionShape2D collision =
			GetNode<CollisionShape2D>("CollisionShape2D");

		if (collision.Shape is not RectangleShape2D rectangle)
			return;

		// Calculate the circle dimensions
		float playerWidth = rectangle.Size.X;
		float radius = playerWidth * AimRadiusMultiplier;

		// Calculate the distance between the arc endpoints
		float chordWidth = playerWidth * AimArcWidthMultiplier;

		// Prevent invalid arcs
		chordWidth = Mathf.Min(chordWidth, radius * 2f);

		// Calculate the angle covered by the arc
		float halfAngle = Mathf.Asin(chordWidth / (2f * radius));

		// Get the aiming direction
		Vector2 direction = (
			ToLocal(GlobalPosition + GetAimDirection())
			- ToLocal(GlobalPosition)
		).Normalized();

		float angle = direction.Angle();

		// Generate the arc
		Vector2[] points = new Vector2[AimSegments + 1];

		for (int i = 0; i <= AimSegments; i++)
		{
			float currentAngle =
				angle - halfAngle
				+ (2f * halfAngle * i / AimSegments);

			points[i] = new Vector2(
				Mathf.Cos(currentAngle),
				Mathf.Sin(currentAngle)
			) * radius;
		}

		_aimIndicator.Points = points;

		// Position the triangle's base at the arc's midpoint
		float arrowHeight = Mathf.Sqrt(3f) / 2f * AimArrowSideLength;

		_aimArrow.Position = direction * (radius + arrowHeight / 3f);
		_aimArrow.Rotation = angle;
	}


	public override void _PhysicsProcess(double delta)
	{
		if (Lives <= 0)
		{
			Velocity = Vector2.Zero;
			return;
		}

		UpdateTimers((float)delta);
		GetPlayerInput();
		HandleShootInput();

		Vector2 previousPosition = GlobalPosition;

		MoveAndSlide();

		//ResolveCollisions();

		// Calculate the actual distance travelled
		float distanceMoved = previousPosition.DistanceTo(GlobalPosition);

		if (distanceMoved > 0.0f)
		{
			_distanceSinceStep += distanceMoved;

			while (_distanceSinceStep >= StepDistance)
			{
				MakeStep(Velocity);

				_distanceSinceStep -= StepDistance;
			}
		}
		else
		{
			_distanceSinceStep = 0.0f;
		}
	}


	// Q = fireball, E = arrow (hold to keep shooting, the cooldowns limit the rate)
	private void HandleShootInput()
	{
		bool fireball = IsBot ? BotShootFireball : Input.IsActionPressed("shoot_fireball");
		bool arrow = IsBot ? BotShootArrow : Input.IsActionPressed("shoot_arrow");

		if (fireball && TryShoot(ProjectileKind.Fireball))
			Projectile.Fire(Projectile.Type.Fireball_Big, this, GetAimDirection());

		if (arrow && TryShoot(ProjectileKind.Arrow))
			Projectile.Fire(Projectile.Type.Arrow_Big, this, GetAimDirection());
	}


	public void TakeDamage(int amount)
	{
		if (Lives <= 0 || amount <= 0)
			return;

		// Invincibility frames: no new damage until the timer runs out
		if (InvincibilityEnabled && !_invincibilityTimer.IsStopped())
			return;

		Lives = Mathf.Max(0, Lives - amount);
		EmitSignal(SignalName.HealthChanged, Lives, MaxLives);

		if (Lives <= 0)
			EmitSignal(SignalName.Died);
		else
			StartHurt();
	}


	private Timer CreateTimer(System.Action onTimeout)
	{
		Timer timer = new() { OneShot = true };

		if (onTimeout != null)
			timer.Timeout += onTimeout;

		AddChild(timer);
		return timer;
	}


	private void StartHurt()
	{
		_hurtTimer.Start(HurtDuration);

		if (InvincibilityEnabled)
			_invincibilityTimer.Start(InvincibilityDuration);

		if (_sprite != null)
			_sprite.Modulate = _baseModulate * HurtTint;
	}


	/// <summary>Ends the red flash (when its timer runs out, or on respawn)</summary>
	private void ClearHurt()
	{
		if (_sprite != null)
			_sprite.Modulate = _baseModulate;
	}


	public void Heal(int amount)
	{
		if (Lives <= 0 || amount <= 0 || Lives >= MaxLives)
			return;

		Lives = Mathf.Min(MaxLives, Lives + amount);
		EmitSignal(SignalName.HealthChanged, Lives, MaxLives);
	}


	public void RespawnAt(Vector2 spawnPosition)
	{
		if (Lives > 0)
			return;

		GlobalPosition = spawnPosition;
		Velocity = Vector2.Zero;
		_distanceSinceStep = 0f;
		_arrowCooldownTimer = 0f;
		_fireballCooldownTimer = 0f;
		_hurtTimer.Stop();
		_invincibilityTimer.Stop();
		ClearHurt();
		ResetInputs();
		Lives = MaxLives;
		EmitSignal(SignalName.HealthChanged, Lives, MaxLives);

		Coins = 0;
		EmitSignal(SignalName.CoinsChanged, Coins);

		Score = 0;
		if (!IsBot)
		{
			_carriedScore = 0;
			RunState.Reset();
		}
		EmitSignal(SignalName.ScoreChanged, Score);
	}


	/// <summary>
	/// The direction of the next shot: the closest enemy if auto aim is on, the cursor otherwise
	/// </summary>
	public Vector2 GetAimDirection()
	{
		// No cursor for a bot: with no enemy around it looks where it walks
		Vector2 target = IsBot
			? GlobalPosition + (BotMove.LengthSquared() > 0.01f ? BotMove : Vector2.Right)
			: GetGlobalMousePosition();

		if (IsBot || GameSettings.AutoAim)
		{
			float best = float.MaxValue;

			foreach (Node node in GetTree().GetNodesInGroup("enemies"))
			{
				if (node is not Node2D enemy) continue;

				float distance = GlobalPosition.DistanceSquaredTo(enemy.GlobalPosition);
				if (distance < best)
				{
					best = distance;
					target = enemy.GlobalPosition;   // no enemy = falls back to the cursor
				}
			}
		}

		return (target - GlobalPosition).Normalized();
	}


	private void GetPlayerInput()
	{
		Vector2 input = IsBot
			? (BotCanMove ? BotMove.LimitLength(1f) : Vector2.Zero)
			: Input.GetVector(
				"ui_left",
				"ui_right",
				"ui_up",
				"ui_down"
			);

		Velocity = input * BaseSpeed;
	}


	//private void ResolveCollisions()
	//{
	//    for (int i = 0; i < GetSlideCollisionCount(); i++)
	//    {
	//        KinematicCollision2D collision = GetSlideCollision(i);

	//        if (collision.GetCollider() is MovableObject body)
	//        {
	//            body.ApplyImpact(Velocity);
	//        }
	//    }
	//}


	private void MakeStep(Vector2 movement)
	{
		if (FootstepScene == null)
			return;

		Vector2 direction = movement.Normalized();

		// Calculate the perpendicular direction
		Vector2 perpendicular = new(-direction.Y, direction.X);

		Vector2 sideOffset;

		if (_leftFoot)
			sideOffset = perpendicular * FootOffset;
		else
			sideOffset = -perpendicular * FootOffset;

		// Position the footprint behind the player
		Vector2 stepPosition =
			GlobalPosition
			- direction * StepBehind
			+ sideOffset;

		// Create the footprint
		Footstep footstep = FootstepScene.Instantiate<Footstep>();

		footstep.Setup(
			FootstepTexture,
			FootstepLifetime,
			FootstepScale,
			FootstepColor,
			FootstepFadeOut
		);

		// Add the footprint to the player's parent
		GetParent().AddChild(footstep);

		footstep.GlobalPosition = stepPosition;

		// Alternate between left and right feet
		_leftFoot = !_leftFoot;
	}


	private void UpdateTimers(float delta)
	{
		_arrowCooldownTimer += delta;
		_fireballCooldownTimer += delta;
	}


	/// <summary>
	/// Checks the projectile's cooldown and, if it's ready, restarts it.
	/// </summary>
	/// <returns>true if the player can shoot this projectile right now</returns>
	public bool TryShoot(ProjectileKind projectile)
	{
		bool isArrow = projectile == ProjectileKind.Arrow;
		if (isArrow ? !ArrowEnabled : !FireballEnabled)
			return false;

		float timer = isArrow ? _arrowCooldownTimer : _fireballCooldownTimer;
		float cooldown = isArrow ? ArrowCooldown : FireballCooldown;

		if (timer < cooldown)
			return false;

		if (isArrow)
			_arrowCooldownTimer = 0.0f;
		else
			_fireballCooldownTimer = 0.0f;

		return true;
	}
}