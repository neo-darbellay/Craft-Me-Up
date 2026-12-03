using Godot;

public partial class PlayerCharacter : CharacterBody2D
{
	[Signal]
	public delegate void DiedEventHandler();

	[ExportGroup("Movement")]
	[Export(PropertyHint.Range, "0,1000")]
	public float BaseSpeed = 200f;

	[ExportGroup("Character")]
	[Export]
	public int Lives = 10;

	[Export]
	public Type CharType = Type.Player;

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


	private float _distanceSinceStep = 0.0f;
	private bool _leftFoot = true;

	private float _arrowCooldownTimer = 0.0f;
	private float _fireballCooldownTimer = 0.0f;

	// Same cooldowns (in seconds) as the C# version: 1.5 and 4.5 divided by the
	// normal game speed (256), times 60
	private float _arrowCooldown = 1.5f / 256f * 60f;
	private float _fireballCooldown = 4.5f / 256f * 60f;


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


	public override void _Ready()
	{
		// Lets enemies find their target
		AddToGroup("player");

		_aimIndicator = GetNodeOrNull<Line2D>("AimIndicator");
	}


	// Shows where the next shot will go
	public override void _Process(double delta)
	{
		if (_aimIndicator == null)
			return;

		_aimIndicator.Visible = Lives > 0;
		_aimIndicator.Points = new[] { Vector2.Zero, GetAimDirection() * 48f };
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
		if (Input.IsActionPressed("shoot_fireball") && TryShoot(ProjectileKind.Fireball))
			Projectile.Fire(Projectile.Type.Fireball_Big, this, GetAimDirection());

		if (Input.IsActionPressed("shoot_arrow") && TryShoot(ProjectileKind.Arrow))
			Projectile.Fire(Projectile.Type.Arrow_Big, this, GetAimDirection());
	}


	public void TakeDamage(int amount)
	{
		if (Lives <= 0)
			return;

		Lives -= amount;

		if (Lives <= 0)
			EmitSignal(SignalName.Died);
	}


	/// <summary>
	/// The direction of the next shot: the closest enemy if auto aim is on, the cursor otherwise
	/// </summary>
	public Vector2 GetAimDirection()
	{
		Vector2 target = GetGlobalMousePosition();

		if (GameSettings.AutoAim)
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
		Vector2 input = Input.GetVector(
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

		float timer = isArrow ? _arrowCooldownTimer : _fireballCooldownTimer;
		float cooldown = isArrow ? _arrowCooldown : _fireballCooldown;

		if (timer < cooldown)
			return false;

		if (isArrow)
			_arrowCooldownTimer = 0.0f;
		else
			_fireballCooldownTimer = 0.0f;

		return true;
	}
}
