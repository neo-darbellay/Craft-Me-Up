using Godot;
using System.Collections.Generic;

/// <summary>
/// A projectile shot by the player or an enemy. Create it with Projectile.Fire(...).
/// </summary>
public partial class Projectile : CharacterBody2D
{
	public enum Type
	{
		Arrow_Small,
		Arrow_Big,
		Arrow_Jockey,
		Fireball_Small,
		Fireball_Big,
		WitherSkull,
		DragonFireball
	}

	private const string ScenePath = "res://assets/Projectile.tscn";

	// Per-type speeds in Stats are multipliers of this base speed.
	[ExportGroup("Movement")]
	[Export(PropertyHint.Range, "0,2000,1,suffix:px/s")]
	public float ReferenceSpeed = 200f;

	// Enemy projectiles are slowed down by half (like in the C# version)
	private const float EnemySpeedFactor = 0.5f;

	// Seconds before a projectile that hit nothing disappears
	// (the C# version's map is closed by barriers, this one's isn't yet)
	private const float MaxLifetime = 6f;

	// Used if the shooter's size can't be read
	private const float DefaultShooterSize = 16f;

	// The direction the arrow texture points to: the top-right corner (-45 degrees).
	// The other textures have no direction, so they are simply turned along with the shot (0 degrees).
	private const float ArrowFacingAngle = -Mathf.Pi / 4f;

	// Texture name, damage, speed (1 = the player's speed), size (1 = the shooter's size),
	// whether it collides with obstacles and the direction its texture points to.
	// Same values as the C# version.
	private readonly record struct Stats(
		string Texture,
		int Damage,
		float Speed,
		float Size,
		bool HitsObstacles,
		float FacingAngle = 0f);

	private static readonly Dictionary<Type, Stats> StatsByType = new()
	{
		{ Type.Arrow_Small,    new Stats("Arrow",          1, 2f,    1f,    true, ArrowFacingAngle) },
		{ Type.Arrow_Big,      new Stats("Arrow",          2, 3f,    1f,    true, ArrowFacingAngle) },
		{ Type.Arrow_Jockey,   new Stats("Arrow",          2, 1.8f,  0.5f,  true, ArrowFacingAngle) },
		{ Type.Fireball_Small, new Stats("Fireball",       2, 0.75f, 1f,    true) },
		{ Type.Fireball_Big,   new Stats("Fireball",       5, 1f,    1f,    true) },
		{ Type.WitherSkull,    new Stats("WitherSkull",    3, 1f,    0.25f, true) },
		// The dragon's fireball flies over obstacles
		{ Type.DragonFireball, new Stats("DragonFireball", 5, 1f,    0.25f, false) },
	};

	private static PackedScene _scene;

	private Type _type;
	private CharacterBody2D _shooter;
	private Vector2 _direction;

	private Stats _stats;
	private Vector2 _velocity;
	private float _lifetime = MaxLifetime;
	private bool _destroyed;

	public int Damage => _stats.Damage;

	/// <summary>Current velocity in px/s (used by the menu bot to dodge)</summary>
	public Vector2 TravelVelocity => _velocity;

	public bool FromPlayer => _shooter is PlayerCharacter;

	/// <summary>The icon of a projectile type (used by the off-screen indicators)</summary>
	public static Texture2D LoadIcon(Type type)
		=> GD.Load<Texture2D>($"res://sprites/Projectile_{StatsByType[type].Texture}.png");


	/// <summary>
	/// Shoots a projectile from the shooter's position
	/// </summary>
	/// <param name="type">The projectile's type</param>
	/// <param name="shooter">Who shot it (it can't hit them)</param>
	/// <param name="direction">The direction to shoot in (doesn't need to be normalized)</param>
	public static Projectile Fire(Type type, CharacterBody2D shooter, Vector2 direction)
	{
		_scene ??= GD.Load<PackedScene>(ScenePath);

		Projectile projectile = _scene.Instantiate<Projectile>();

		projectile._type = type;
		projectile._shooter = shooter;
		projectile._direction = direction.LengthSquared() < 0.0001f ? Vector2.Down : direction.Normalized();

		shooter.GetTree().CurrentScene.AddChild(projectile);
		projectile.GlobalPosition = shooter.GlobalPosition;

		return projectile;
	}


	public override void _Ready()
	{
		AddToGroup("projectiles");

		_stats = StatsByType[_type];

		float speed = _stats.Speed * ReferenceSpeed;
		if (_shooter is Enemy)
			speed *= EnemySpeedFactor;

		_velocity = _direction * speed;

		// Turn the texture so it follows where the projectile goes
		Rotation = _direction.Angle() - _stats.FacingAngle;

		// The projectile's size depends on the shooter's size, whatever the texture's resolution
		float size = GetShooterSize() * _stats.Size;

		var sprite = GetNode<Sprite2D>("Sprite2D");
		var texture = GD.Load<Texture2D>($"res://sprites/Projectile_{_stats.Texture}.png");

		sprite.Texture = texture;
		sprite.Scale = Vector2.One * size / Mathf.Max(texture.GetWidth(), texture.GetHeight());

		GetNode<CollisionShape2D>("CollisionShape2D").Shape = new CircleShape2D { Radius = size / 2f };

		// Layer 3 = projectiles, mask 1 = world/player, 2 = enemies, 4 = obstacles
		CollisionLayer = 4;

		CollisionMask =
			(_shooter is PlayerCharacter ? 1u | 2u : 1u)
			| (_stats.HitsObstacles ? 8u : 0u);

		if (IsInstanceValid(_shooter))
			AddCollisionExceptionWith(_shooter);
	}


	private float GetShooterSize()
	{
		if (!IsInstanceValid(_shooter))
			return DefaultShooterSize;

		var shape = _shooter.GetNodeOrNull<CollisionShape2D>("CollisionShape2D")?.Shape as RectangleShape2D;

		return shape?.Size.X ?? DefaultShooterSize;
	}


	public override void _PhysicsProcess(double delta)
	{
		if (_destroyed)
			return;

		_lifetime -= (float)delta;
		if (_lifetime <= 0f)
		{
			Destroy();
			return;
		}

		// MoveAndCollide stops at the first thing hit, even at high speed
		KinematicCollision2D collision = MoveAndCollide(_velocity * (float)delta);

		if (collision != null)
			OnHit(collision);
	}


	private void OnHit(KinematicCollision2D collision)
	{
		switch (collision.GetCollider())
		{
			case Enemy enemy:
				enemy.TakeDamage(_stats.Damage);
				Destroy();
				break;

			case PlayerCharacter player:
				player.TakeDamage(_stats.Damage);
				Destroy();
				break;

			case ObstacleLayer layer:
				// Projectiles that fly over obstacles ignore this layer from now on
				if (!_stats.HitsObstacles)
				{
					AddCollisionExceptionWith(layer);
					return;
				}

				// Push the point slightly into the tile so it lands in the right cell
				layer.DamageAtWorld(collision.GetPosition() - collision.GetNormal(), _stats.Damage);
				Destroy();
				break;

			default:
				Destroy();
				break;
		}
	}


	private void Destroy()
	{
		_destroyed = true;
		QueueFree();
	}
}